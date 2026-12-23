import { Component, computed, effect, inject, input, OnInit, signal, untracked } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { RouterLink } from '@angular/router'
import { defer, firstValueFrom, type Observable } from 'rxjs'
import { DayService } from '@/app/core/navigation/day.service'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { UsagesService } from '@/app/core/usages/usages.service'
import {
  challengeAmount, challengeItems, daySummary, mealItems, quickSetAmount, doneItems, openSections, sessionItems, sportRoutineItems, supplementItems, taskItems,
  VALIDATE_DAYS, withMarks, type TodayChallenge, type TodayMeal, type TodaySession, type TodaySectionKey, type TodayItem, type TodaySportRoutine, type TodaySupplement, type TodayTasks,
} from './today-items'
import { CheckRowComponent, type CheckRowTone } from '@/app/shared/ui/check-row.component'
import { PostponeChoiceComponent, type PostponeChoiceData, type PostponeChoiceResult } from './postpone-choice.component'
import { postponedTodo } from '@/app/shared/quick-capture/quick-capture'
import { SetDialogComponent, type SetDialogData, type SetDialogResult } from '@/app/shared/ui/set-dialog.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { PanelEvents } from '@/app/shared/ui/panel-events'
import { offlineTick } from '@/app/core/offline/offline-rules'
import { isOffline, OfflineService } from '@/app/core/offline/offline.service'

interface RoutinePasses { passes: { id: string, kind: 'done' | 'skipped', day: string }[] }
const enc = encodeURIComponent

/**
 * What is left to tick today (ADR 0021): household todos and routines, sport routines and
 * challenges, supplements, the Semainier's meals (ADR 0035) and sport sessions, those left « à valider » first (ADR 0036). Read from the Tasks, Sport, Health and Planning endpoints; ticks call the same
 * endpoints as the module pages. Ticked items fold into « Fait aujourd'hui ».
 */
@Component({
  selector: 'app-today-agenda',
  standalone: true,
  imports: [CheckRowComponent, SkeletonComponent, MatButtonModule, MatIconModule, RouterLink],
  template: `
    <div class="agenda">
      <div class="day">
        <p class="lo-muted">{{ dateLabel() }} · {{ summary().text }}</p>
        <div class="bar" role="progressbar" aria-label="Avancement de la journée" aria-valuemin="0"
          [attr.aria-valuemax]="items().length" [attr.aria-valuenow]="summary().done"><span [style.width.%]="summary().percent"></span></div>
      </div>
      @if (!loaded()) { <app-skeleton [rows]="5" /> }
      @if (loaded() && items().length && !summary().open) {
        <p class="lo-notice all-done"><mat-icon svgIcon="task_alt" />Tout est fait pour aujourd’hui.</p>
      }
      @for (section of sections(); track section.key) {
        <section class="lo-section" [attr.aria-labelledby]="'agenda-' + section.key">
          <div class="head" [class.is-late]="section.key === 'late'">
            <mat-icon [svgIcon]="section.icon" /><h2 [id]="'agenda-' + section.key">{{ section.label }}</h2><span class="count">{{ section.count }}</span>
          </div>
          <div class="lo-list">
            @for (group of section.groups; track $index) {
              @if (group.label) { <div class="moment">{{ group.label }}</div> }
              @for (item of group.items; track item.key) {
                <app-check-row [title]="item.title" [sub]="item.sub" [late]="item.section === 'late'" [link]="item.link" [tone]="tone(item)" [panel]="panelOf(item)"
                  [checkable]="item.kind !== 'sport-routine' && item.kind !== 'challenge' && item.section !== 'validate'" [busy]="pending().has(item.key)"
                  [checkLabel]="item.kind === 'session' ? 'Marquer « ' + item.title + ' » faite' : ''"
                  [percent]="item.percent ?? null" [holdable]="item.kind === 'todo' || item.kind === 'task-routine'"
                  [holdLabel]="item.kind === 'todo' ? 'Reporter' : 'Sauter cette fois'" [holdIcon]="item.kind === 'todo' ? 'event_repeat' : 'redo'" (hold)="hold(item)" (check)="check(item)">
                  @if (item.kind === 'sport-routine') {
                    <a rowAction mat-flat-button class="tonal" [routerLink]="item.link" [attr.aria-label]="(item.inProgress ? 'Continuer' : 'Démarrer') + ' la routine « ' + item.title + ' »'">
                      <mat-icon svgIcon="play_arrow" />{{ item.inProgress ? 'Continuer' : 'Démarrer' }}</a>
                  }
                  @if (item.section === 'validate') {
                    <span rowAction class="set-actions">
                      <button mat-button type="button" [disabled]="pending().has(item.key)" (click)="notDone(item)"
                        [attr.aria-label]="'« ' + item.title + ' » pas faite'">Pas faite</button>
                      <button mat-flat-button type="button" class="tonal" [disabled]="pending().has(item.key)" (click)="check(item)"
                        [attr.aria-label]="'« ' + item.title + ' » faite'"><mat-icon svgIcon="check" />Faite</button>
                    </span>
                  }
                  @if (item.kind === 'challenge') {
                    <span rowAction class="set-actions">
                      <button mat-flat-button type="button" class="tonal" [disabled]="pending().has(item.key)" (click)="quickSet(item)"
                        [attr.aria-label]="'Ajouter ' + quickAmount(item) + ' au défi « ' + item.title + ' »'">+{{ quickAmount(item) }}</button>
                      <button mat-icon-button type="button" [disabled]="pending().has(item.key)" (click)="addSet(item)"
                        [attr.aria-label]="'Autre série pour « ' + item.title + ' »'" title="Autre valeur"><mat-icon svgIcon="more_horiz" /></button>
                    </span>
                  }
                </app-check-row>
              }
            }
          </div>
        </section>
      }
      @if (done().length) {
        <section class="done-section" aria-labelledby="agenda-done">
          <button mat-button type="button" class="done-toggle" [attr.aria-expanded]="doneOpen()" (click)="doneOpen.set(!doneOpen())">
            <mat-icon svgIcon="chevron_right" [class.open]="doneOpen()" /><span id="agenda-done">Fait aujourd’hui ({{ done().length }})</span></button>
          @if (doneOpen()) {
            <div class="lo-list">
              @for (item of done(); track item.key) {
                <app-check-row [title]="item.title" [sub]="item.sub" [link]="item.link" [tone]="tone(item)" [done]="true"
                  [checkable]="item.kind !== 'sport-routine' && (item.kind !== 'session' || !!item.byHand)" [busy]="pending().has(item.key)"
                  [uncheckLabel]="uncheckLabel(item)" (check)="uncheck(item)" />
              }
            </div>
          }
        </section>
      }
    </div>
  `,
  styles: [`
    .agenda { display: flex; flex-direction: column; gap: 16px; }
    .day { display: flex; flex-direction: column; gap: 8px; }
    .bar { display: block; height: 8px; overflow: hidden; border-radius: 4px; background: var(--mat-sys-secondary-container); }
    .bar span { display: block; height: 100%; background: var(--mat-sys-primary); }
    .all-done { display: flex; align-items: center; gap: 8px; }
    .head { display: flex; align-items: center; gap: 8px; }
    .head h2 { margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
    .head .count { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-large); }
    .head.is-late { color: var(--mat-sys-error); }
    .set-actions { display: flex; align-items: center; }
    .moment + app-check-row { border-top: 0; }
    .moment { padding: 10px 16px 2px; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-medium); text-transform: uppercase; letter-spacing: .04em; }
    .tonal { flex: 0 0 auto; --mat-button-filled-container-color: var(--mat-sys-secondary-container); --mat-button-filled-label-text-color: var(--mat-sys-on-secondary-container); }
    .done-section { display: flex; flex-direction: column; gap: 8px; }
    .done-toggle { align-self: flex-start; }
    .done-toggle mat-icon { transition: transform .15s; } .done-toggle mat-icon.open { transform: rotate(90deg); }
  `],
})
export class TodayAgendaComponent implements OnInit {
  /** Reloads when the computer's side panel closes after changing an item (ADR 0023). */
  private readonly panelEvents = inject(PanelEvents)
  private readonly offline = inject(OfflineService)
  /** Reloads once the ticks made offline have been sent. */
  private readonly reloadAfterReplay = effect(() => { if (this.offline.replayed()) untracked(() => void this.load()) })
  private readonly reloadAfterPanel = effect(() => { if (this.panelEvents.changed()) untracked(() => void this.load()) })
  private readonly day = inject(DayService)
  private readonly api = inject(LifeosApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  /** A switched-off usage (ADR 0044) is neither read nor shown. */
  private readonly usages = inject(UsagesService)

  readonly tasks = signal<TodayTasks | null>(null)
  readonly sportRoutines = signal<TodaySportRoutine[]>([])
  readonly challenges = signal<TodayChallenge[]>([])
  readonly supplements = signal<TodaySupplement[]>([])
  readonly meals = signal<TodayMeal[]>([])
  readonly sessions = signal<TodaySession[]>([])
  readonly loaded = signal(false)
  /** Items waiting for the server: only their own button is disabled. */
  readonly pending = signal(new Set<string>())
  /** Ticks shown before the server answers (ADR 0021 « Cocher depuis l'accueil »). */
  private readonly marks = signal(new Map<string, boolean>())
  readonly doneOpen = signal(false)

  readonly items = computed<TodayItem[]>(() => withMarks([
    ...(this.tasks() ? taskItems(this.tasks()!) : []),
    ...sportRoutineItems(this.sportRoutines()),
    ...challengeItems(this.challenges()),
    ...supplementItems(this.supplements()),
    ...mealItems(this.meals(), this.day.today()),
    ...sessionItems(this.sessions(), this.day.today()),
  ], new Map([...this.offline.marks(), ...this.marks()])))
  /** « Maintenant » (ADR 0024) shows only some moments; all of them by default. */
  readonly only = input<TodaySectionKey[] | null>(null)
  readonly sections = computed(() => openSections(this.items()).filter(section => !this.only() || this.only()!.includes(section.key)))
  readonly done = computed(() => doneItems(this.items()))
  readonly summary = computed(() => daySummary(this.items()))
  readonly dateLabel = signal(this.formatDate(new Date()))

  constructor() { this.day.onReload(() => this.load()) }

  async ngOnInit(): Promise<void> { await this.load() }

  /** Reloads the day after something was added from the quick capture. */
  refresh(): Promise<void> { return this.load() }

  uncheckLabel(item: TodayItem): string {
    return item.kind === 'challenge' ? `Retirer la dernière série de « ${item.title} »` : `Remettre « ${item.title} » à faire`
  }

  async check(item: TodayItem): Promise<void> {
    await this.tick(item, true, async () => {
      if (item.kind === 'todo') {
        await this.call(this.api.post(`/tasks/todos/${enc(item.id)}/complete`, { doneOn: null }))
        return () => this.api.post(`/tasks/todos/${enc(item.id)}/reopen`, {})
      }
      if (item.kind === 'task-routine') {
        const detail = await this.call(this.api.post<RoutinePasses>(`/tasks/routines/${enc(item.id)}/done`, { day: null, note: null }))
        const pass = detail.passes.find(p => p.kind === 'done')
        return pass ? () => this.api.delete(`/tasks/routines/${enc(item.id)}/passes/${enc(pass.id)}`) : null
      }
      if (item.kind === 'meal') {
        await this.call(this.api.post(`/planning/meals/${enc(item.id)}/eaten`, { eaten: true }))
        return () => this.api.post(`/planning/meals/${enc(item.id)}/eaten`, { eaten: false })
      }
      if (item.kind === 'session') {
        const session = await this.call(this.api.post<TodaySession>(`/planning/sessions/${enc(item.id)}/done`, {}))
        const created = session.doneSession?.source === 'manual' ? session.doneSession.id : undefined
        return () => defer(() => this.forgetDone(item.id, created))
      }
      await this.call(this.api.post(`/health/supplements/${enc(item.id)}/intakes`, { day: null, taken: true }))
      return () => this.api.post(`/health/supplements/${enc(item.id)}/intakes`, { day: null, taken: false })
    })
  }

  async uncheck(item: TodayItem): Promise<void> {
    const ok = await this.tick(item, item.kind === 'challenge' ? null : false, async () => {
      if (item.kind === 'todo') await this.call(this.api.post(`/tasks/todos/${enc(item.id)}/reopen`, {}))
      else if (item.kind === 'supplement') await this.call(this.api.post(`/health/supplements/${enc(item.id)}/intakes`, { day: null, taken: false }))
      else if (item.kind === 'meal') await this.call(this.api.post(`/planning/meals/${enc(item.id)}/eaten`, { eaten: false }))
      else if (item.kind === 'session') await this.forgetDone(item.id, item.createdSessionId)
      else if (item.kind === 'task-routine') {
        const today = this.day.today()
        const detail = await this.call(this.api.get<RoutinePasses>(`/tasks/routines/${enc(item.id)}`))
        const pass = detail.passes.find(p => p.kind === 'done' && p.day === today)
        if (pass) await this.call(this.api.delete(`/tasks/routines/${enc(item.id)}/passes/${enc(pass.id)}`))
      } else if (item.kind === 'challenge') {
        const entry = this.lastEntry(this.challenges().find(c => c.challenge.id === item.id))
        if (entry) await this.call(this.api.delete(`/sport/challenges/${enc(item.id)}/entries/${enc(entry.id)}`))
      }
      return null
    }, false)
    if (ok) this.snack.open(item.kind === 'challenge' ? `Dernière série de « ${item.title} » retirée` : `« ${item.title} » remis à faire`, undefined, { duration: 4000 })
  }

  /** « Pas faite » of a session left « à valider » (ADR 0036); undone at once from the message. */
  async notDone(item: TodayItem): Promise<void> {
    await this.tick(item, true, async () => {
      await this.call(this.api.post(`/planning/sessions/${enc(item.id)}/not-done`, { reason: null }))
      this.offerUndo(item, `« ${item.title} » : pas faite`, () => this.api.delete(`/planning/sessions/${enc(item.id)}/outcome`), false)
      return null
    }, false, 'session-not-done')
  }

  /** Forgets « Faite » of a session, and the done session it created in Sport, so Garmin and the routine decide again. */
  private async forgetDone(id: string, createdSessionId: string | undefined): Promise<void> {
    if (createdSessionId) await this.call(this.api.delete(`/sport/sessions/${enc(createdSessionId)}`))
    await this.call(this.api.delete(`/planning/sessions/${enc(id)}/outcome`))
  }

  tone(item: TodayItem): CheckRowTone {
    return item.kind === 'todo' ? 'tasks' : item.kind === 'task-routine' ? 'home' : item.kind === 'supplement' ? 'health' : item.kind === 'meal' ? 'food' : 'sport'
  }

  /** The row's button or a long press (ADR 0023): postpone a todo, skip a household routine this time. */
  async hold(item: TodayItem): Promise<void> {
    if (item.kind === 'todo') {
      const today = this.day.today()
      const ref = this.dialog.open<PostponeChoiceComponent, PostponeChoiceData, PostponeChoiceResult>(PostponeChoiceComponent, {
        data: { title: item.title, today }, width: 'min(360px, calc(100vw - 32px))',
      })
      const choice = await firstValueFrom(ref.afterClosed())
      if (!choice) return
      const postponed = await this.tick(item, null, async () => {
        const todo = await this.call(this.api.get<Parameters<typeof postponedTodo>[0]>(`/tasks/todos/${enc(item.id)}`))
        await this.call(this.api.put(`/tasks/todos/${enc(item.id)}`, postponedTodo(todo, choice.dueOn)))
        return null
      }, false)
      if (postponed) this.snack.open(choice.dueOn ? `« ${item.title} » reporté` : `« ${item.title} » sans échéance`, undefined, { duration: 4000 })
    } else if (item.kind === 'task-routine') {
      await this.tick(item, null, async () => {
        const detail = await this.call(this.api.post<RoutinePasses>(`/tasks/routines/${enc(item.id)}/skip`, {}))
        const pass = detail.passes.find(p => p.kind === 'skipped')
        this.offerUndo(item, `« ${item.title} » sauté, série remise à zéro`, pass ? () => this.api.delete(`/tasks/routines/${enc(item.id)}/passes/${enc(pass.id)}`) : null, null)
        return null
      }, false)
    }
  }

  /** Todos, household routines and supplements open in the computer's side panel (ADR 0023). */
  panelOf(item: TodayItem): string | null {
    return item.kind === 'todo' ? `todo/${item.id}` : item.kind === 'task-routine' ? `routine/${item.id}` : item.kind === 'supplement' ? `supplement/${item.id}` : null
  }

  quickAmount(item: TodayItem): number { return quickSetAmount(item) }

  /** « +20 »: the last set of the day again, or the middle proposed amount. */
  async quickSet(item: TodayItem): Promise<void> { await this.postSet(item, quickSetAmount(item)) }

  /** « ⋯ » of a challenge: another amount, or removing the day's last set. */
  async addSet(item: TodayItem): Promise<void> {
    const unit = item.unit ?? 'reps'
    const data: SetDialogData = {
      title: item.title, lines: [item.sub], fieldLabel: unit === 'reps' ? 'Répétitions' : 'Minutes',
      steps: (item.steps ?? []).map(value => ({ value, label: challengeAmount(unit, value) })), canUndo: item.lastQuantity !== undefined,
    }
    const ref = this.dialog.open<SetDialogComponent, SetDialogData, SetDialogResult>(SetDialogComponent, {
      data, width: 'min(420px, calc(100vw - 32px))', autoFocus: 'first-tabbable',
    })
    const result = await firstValueFrom(ref.afterClosed())
    if (!result) return
    if ('add' in result) await this.postSet(item, result.add)
    else await this.uncheck(item)
  }

  private async postSet(item: TodayItem, quantity: number): Promise<void> {
    const unit = item.unit ?? 'reps'
    this.setPending(item.key, true)
    try {
      // The answer is the challenge's fresh report: it replaces the line without reloading the page.
      const report = await this.call(this.api.post<TodayChallenge>(`/sport/challenges/${enc(item.id)}/entries`, { quantity }))
      this.challenges.update(list => list.map(c => c.challenge.id === item.id ? { ...c, ...report } : c))
      const entry = this.lastEntry(report)
      const message = report.reachedToday && !item.done
        ? `Défi « ${item.title} » atteint pour aujourd’hui`
        : `+${challengeAmount(unit, quantity)} au défi « ${item.title} »`
      this.offerUndo(item, message, entry ? () => this.api.delete(`/sport/challenges/${enc(item.id)}/entries/${enc(entry.id)}`) : null, null)
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.setPending(item.key, false)
    }
  }

  /**
   * Ticks an item at once (`mark`, or no visible change for a challenge), calls the module, then
   * reloads only that module. A failed request drops the mark and says why.
   */
  private async tick(item: TodayItem, mark: boolean | null, work: () => Promise<(() => Observable<unknown>) | null>, undoable = true,
    offlineKind: string = item.kind): Promise<boolean> {
    if (this.pending().has(item.key)) return false
    this.setPending(item.key, true)
    if (mark !== null) this.setMark(item.key, mark)
    try {
      const undo = await work()
      await this.reload(item.kind)
      if (undoable) this.offerUndo(item, `« ${item.title} » ${item.kind === 'session' ? 'faite' : 'fait'}`, undo, mark === null ? null : !mark)
      return true
    } catch (error) {
      // Without network, a tick of a todo, a household routine, a supplement, a meal or a session waits on the device (ADR 0024).
      const queued = mark !== null && isOffline(error) ? offlineTick(offlineKind, item.id, mark, this.day.today()) : null
      if (queued) {
        this.offline.enqueue({ ...queued, itemKey: item.key, done: mark!, label: item.title })
        this.snack.open(`Hors ligne : « ${item.title} » partira au retour du réseau`, undefined, { duration: 4000 })
        return true
      }
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
      return false
    } finally {
      this.setMark(item.key, null)
      this.setPending(item.key, false)
    }
  }

  private lastEntry(report: TodayChallenge | undefined): TodayChallenge['todayEntries'][number] | null {
    return report?.todayEntries.reduce<TodayChallenge['todayEntries'][number] | null>((last, entry) => !last || entry.loggedAt >= last.loggedAt ? entry : last, null) ?? null
  }

  private offerUndo(item: TodayItem, message: string, undo: (() => Observable<unknown>) | null, undoMark: boolean | null): void {
    const ref = this.snack.open(message, undo ? 'Annuler' : undefined, { duration: 6000 })
    if (!undo) return
    ref.onAction().subscribe(() => {
      void this.tick(item, undoMark, async () => { await this.call(undo()); return null }, false)
    })
  }

  private setPending(key: string, on: boolean): void {
    this.pending.update(set => { const next = new Set(set); if (on) next.add(key); else next.delete(key); return next })
  }

  private setMark(key: string, done: boolean | null): void {
    this.marks.update(map => { const next = new Map(map); if (done === null) next.delete(key); else next.set(key, done); return next })
  }

  private call<T>(request: Observable<T>): Promise<T> { return firstValueFrom(request) }

  /** Reloads the module of a ticked item only; errors go to the caller. */
  private async reload(kind: TodayItem['kind']): Promise<void> {
    if (kind === 'todo' || kind === 'task-routine') this.tasks.set(await this.call(this.api.get<TodayTasks>('/tasks/today')))
    else if (kind === 'supplement') this.supplements.set((await this.call(this.api.get<{ supplements: TodaySupplement[] }>('/health/supplements', { includeStopped: false }))).supplements)
    else if (kind === 'challenge') this.challenges.set(await this.call(this.api.get<TodayChallenge[]>('/sport/challenges', { calendarWeeks: 1, includeStopped: false })))
    else if (kind === 'meal') this.meals.set(await this.call(this.mealsOfToday()))
    else if (kind === 'session') this.sessions.set(await this.call(this.sessionsToShow()))
  }

  /** Today's sessions and those of the last days, for the ones left « à valider ». */
  private sessionsToShow(): Observable<TodaySession[]> {
    const today = this.day.today()
    const from = new Date(`${today}T00:00:00Z`)
    from.setUTCDate(from.getUTCDate() - VALIDATE_DAYS)
    return this.api.get<TodaySession[]>('/planning/sessions', { from: from.toISOString().slice(0, 10), to: today })
  }

  private mealsOfToday(): Observable<TodayMeal[]> {
    const today = this.day.today()
    return this.api.get<TodayMeal[]>('/planning/meals', { from: today, to: today })
  }

  private async load(): Promise<void> {
    const errors: string[] = []
    const load = async <T>(request: Observable<T>, set: (value: T) => void) => {
      try { set(await firstValueFrom(request)) } catch (error) { errors.push(apiErrorMessage(error)) }
    }
    const off = this.usages.off()
    const meals = !off.has('food') && !off.has('planning')
    const sessions = !off.has('sport') && !off.has('planning')
    await Promise.all([
      off.has('tasks') ? null : load(this.api.get<TodayTasks>('/tasks/today'), value => this.tasks.set(value)),
      off.has('sport') ? null : load(this.api.get<TodaySportRoutine[]>('/sport/routines', { calendarWeeks: 1 }), value => this.sportRoutines.set(value)),
      off.has('sport') ? null : load(this.api.get<TodayChallenge[]>('/sport/challenges', { calendarWeeks: 1, includeStopped: false }), value => this.challenges.set(value)),
      off.has('health') ? null : load(this.api.get<{ supplements: TodaySupplement[] }>('/health/supplements', { includeStopped: false }), value => this.supplements.set(value.supplements)),
      meals ? load(this.mealsOfToday(), value => this.meals.set(value)) : null,
      sessions ? load(this.sessionsToShow(), value => this.sessions.set(value)) : null,
    ])
    this.dateLabel.set(this.formatDate(this.tasks() ? new Date(`${this.tasks()!.today}T12:00:00Z`) : new Date()))
    this.loaded.set(true)
    if (errors.length) this.snack.open(errors[0]!, undefined, { duration: 6000 })
  }

  private formatDate(date: Date): string {
    const text = new Intl.DateTimeFormat('fr-FR', { timeZone: 'Europe/Paris', weekday: 'long', day: 'numeric', month: 'long' }).format(date)
    return text.charAt(0).toUpperCase() + text.slice(1)
  }
}
