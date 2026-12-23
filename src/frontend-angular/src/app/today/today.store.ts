import { computed, DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core'
import { MatDialog } from '@angular/material/dialog'
import { MatSnackBar } from '@angular/material/snack-bar'
import { defer, firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { DayService } from '@/app/core/navigation/day.service'
import { offlineTick } from '@/app/core/offline/offline-rules'
import { isOffline, OfflineService } from '@/app/core/offline/offline.service'
import { parisClock } from '@/app/core/paris-day'
import { UsagesService } from '@/app/core/usages/usages.service'
import { postponedTodo, type PostponedTodo, postponeOptions } from '@/app/shared/quick-capture/quick-capture'
import { QuickCaptureService } from '@/app/shared/quick-capture/quick-capture.service'
import { PanelEvents } from '@/app/shared/ui/panel-events'
import { SetDialogComponent, type SetDialogData, type SetDialogResult } from '@/app/shared/ui/set-dialog.component'
import { RowChoiceComponent, type RowChoiceData } from './row-choice.component'
import {
  challengeAmount, challengeItems, dayCards, daySummary, doneItems, freeSessionItems, momentAt, quickSetAmount, sessionItems, sportRoutineItems, supplementItems,
  taskItems, VALIDATE_DAYS, withMarks, type TodayChallenge, type TodayDoneSession, type TodayItem, type TodaySession, type TodaySportRoutine, type TodaySupplement,
  type TodayTasks,
} from './today-items'

interface RoutinePasses { passes: { id: string, kind: 'done' | 'skipped', day: string }[] }
const enc = encodeURIComponent

/**
 * What there is to do today (ADR 0021): household todos and routines, sport routines and challenges, supplements, the Semainier's
 * sport sessions and those left to validate (ADR 0036). Read from the Tasks, Sport, Health and Planning endpoints; ticks call the
 * same endpoints as the module pages. Provided by the home page, whose cards all read it. Meals are not ticked: `app-next-meal`.
 */
@Injectable()
export class TodayStore {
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
  readonly sessions = signal<TodaySession[]>([])
  readonly doneSessions = signal<TodayDoneSession[]>([])
  readonly loaded = signal(false)
  /** Items waiting for the server: only their own button is disabled. */
  readonly pending = signal(new Set<string>())
  /** Ticks shown before the server answers (ADR 0021 « Cocher depuis l'accueil »). */
  private readonly marks = signal(new Map<string, boolean>())
  /** Supplements ticked since the page opened. */
  private readonly kept = signal(new Set<string>())
  private readonly now = signal(new Date())
  readonly time = computed(() => parisClock(this.now()))

  readonly items = computed<TodayItem[]>(() => withMarks([
    ...(this.tasks() ? taskItems(this.tasks()!) : []),
    ...sportRoutineItems(this.sportRoutines()),
    ...challengeItems(this.challenges()),
    ...supplementItems(this.supplements()),
    ...sessionItems(this.sessions(), this.day.today()),
    ...freeSessionItems(this.doneSessions(), this.sessions()),
  ], new Map([...this.offline.marks(), ...this.marks()])))
  readonly cards = computed(() => dayCards(this.items(), momentAt(this.time()), this.kept()))
  readonly done = computed(() => doneItems(this.items()))
  readonly summary = computed(() => daySummary(this.items()))

  constructor() {
    this.day.onReload(() => { this.now.set(new Date()); this.kept.set(new Set()); return this.load() })
    // The moment of the day moves on while the page stays open.
    const timer = setInterval(() => this.now.set(new Date()), 60_000)
    inject(DestroyRef).onDestroy(() => clearInterval(timer))
    // Something was added from « Noter ».
    const capture = inject(QuickCaptureService)
    let seen = capture.saved()
    effect(() => {
      const saved = capture.saved()
      if (saved === seen) return
      seen = saved
      untracked(() => void this.load())
    })
    void this.load()
  }

  /** Whether « Fait aujourd'hui » can take it back; a finished routine pass or a session of the watch is undone on its own page. */
  undoable(item: TodayItem): boolean { return item.kind !== 'sport-routine' && (item.kind !== 'session' || !!item.byHand) }

  uncheckLabel(item: TodayItem): string {
    return item.kind === 'challenge' ? `Retirer la dernière série de « ${item.title} »` : `Remettre « ${item.title} » à faire`
  }

  async check(item: TodayItem): Promise<void> {
    if (item.kind === 'supplement') this.keep([item])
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

  /** « Tout cocher » of a group of supplements, or « Tout décocher »: one message and one undo for all of them. */
  async takeAll(group: TodayItem[], taken: boolean): Promise<void> {
    const items = group.filter(item => item.done !== taken && !this.pending().has(item.key))
    if (!items.length) return
    this.keep(items)
    for (const item of items) { this.setPending(item.key, true); this.setMark(item.key, taken) }
    const today = this.day.today()
    let queued = 0, failure = ''
    await Promise.all(items.map(async item => {
      try { await this.call(this.api.post(`/health/supplements/${enc(item.id)}/intakes`, { day: null, taken })) }
      catch (error) {
        if (!isOffline(error)) { failure = apiErrorMessage(error); return }
        this.offline.enqueue({ ...offlineTick('supplement', item.id, taken, today)!, itemKey: item.key, done: taken, label: item.title })
        queued++
      }
    }))
    try { if (queued < items.length) await this.reload('supplement') } catch (error) { failure ||= apiErrorMessage(error) }
    for (const item of items) { this.setMark(item.key, null); this.setPending(item.key, false) }
    if (failure) { this.snack.open(failure, undefined, { duration: 6000 }); return }
    const count = `${items.length} complément${items.length > 1 ? 's' : ''}`
    if (queued) { this.snack.open(`Hors ligne : ${count} partiront au retour du réseau`, undefined, { duration: 4000 }); return }
    this.snack.open(`${count} ${taken ? 'pris' : 'à prendre'}`, 'Annuler', { duration: 6000 }).onAction()
      .subscribe(() => void this.takeAll(items.map(item => ({ ...item, done: taken })), !taken))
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

  /** The row's « ⋯ » or a long press (ADR 0023): postpone a todo, skip a household routine this time. */
  async more(item: TodayItem): Promise<void> {
    if (item.kind === 'todo') {
      const choice = await this.choose({
        heading: `Reporter « ${item.title} »`, options: postponeOptions(this.day.today()).map(({ label, date }) => ({ label, value: date })),
      })
      if (!choice) return
      const postponed = await this.tick(item, null, async () => {
        const todo = await this.call(this.api.get<PostponedTodo>(`/tasks/todos/${enc(item.id)}`))
        await this.call(this.api.put(`/tasks/todos/${enc(item.id)}`, postponedTodo(todo, choice.value)))
        return null
      }, false)
      if (postponed) this.snack.open(choice.value ? `« ${item.title} » reporté` : `« ${item.title} » sans échéance`, undefined, { duration: 4000 })
    } else if (item.kind === 'task-routine') {
      const choice = await this.choose({ heading: item.title, note: 'La série repart de zéro.', options: [{ label: 'Sauter cette fois', value: true }] })
      if (!choice) return
      await this.tick(item, null, async () => {
        const detail = await this.call(this.api.post<RoutinePasses>(`/tasks/routines/${enc(item.id)}/skip`, {}))
        const pass = detail.passes.find(p => p.kind === 'skipped')
        this.offerUndo(item, `« ${item.title} » sauté`, pass ? () => this.api.delete(`/tasks/routines/${enc(item.id)}/passes/${enc(pass.id)}`) : null, null)
        return null
      }, false)
    }
  }

  private choose<T>(data: RowChoiceData<T>): Promise<{ label: string, value: T } | undefined> {
    return firstValueFrom(this.dialog.open<RowChoiceComponent, RowChoiceData<T>, { label: string, value: T }>(RowChoiceComponent, {
      data, width: 'min(360px, calc(100vw - 32px))',
    }).afterClosed())
  }

  /** Todos, household routines and supplements open in the computer's side panel (ADR 0023). */
  panelOf(item: TodayItem): string | null {
    return item.kind === 'todo' ? `todo/${item.id}` : item.kind === 'task-routine' ? `routine/${item.id}` : item.kind === 'supplement' ? `supplement/${item.id}` : null
  }

  quickAmount(item: TodayItem): number { return quickSetAmount(item) }

  /** « +20 »: the last set of the day again, or the middle proposed amount. */
  async quickSet(item: TodayItem): Promise<void> { await this.postSet(item, quickSetAmount(item)) }

  /** A tap on a challenge's ring: another amount, or removing the day's last set. */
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
      if (undoable) this.offerUndo(item, `« ${item.title} » ${item.kind === 'session' ? 'faite' : item.kind === 'supplement' ? 'pris' : 'fait'}`, undo, mark === null ? null : !mark)
      return true
    } catch (error) {
      // Without network, a tick of a todo, a household routine, a supplement or a session waits on the device (ADR 0024).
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

  private keep(items: TodayItem[]): void { this.kept.update(set => new Set([...set, ...items.map(item => item.key)])) }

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
    else if (kind === 'session') {
      const [planned, done] = await Promise.all([this.call(this.sessionsToShow()), this.call(this.doneToday())])
      this.sessions.set(planned)
      this.doneSessions.set(done)
    }
  }

  /** Today's sessions and those of the last days, for the ones left « à valider ». */
  private sessionsToShow(): Observable<TodaySession[]> {
    const today = this.day.today()
    const from = new Date(`${today}T00:00:00Z`)
    from.setUTCDate(from.getUTCDate() - VALIDATE_DAYS)
    return this.api.get<TodaySession[]>('/planning/sessions', { from: from.toISOString().slice(0, 10), to: today })
  }

  private doneToday(): Observable<TodayDoneSession[]> {
    const today = this.day.today()
    return this.api.get<TodayDoneSession[]>('/sport/sessions', { from: today, to: today })
  }

  private async load(): Promise<void> {
    const errors: string[] = []
    const load = async <T>(request: Observable<T>, set: (value: T) => void) => {
      try { set(await firstValueFrom(request)) } catch (error) { errors.push(apiErrorMessage(error)) }
    }
    const off = this.usages.off()
    const sessions = !off.has('sport') && !off.has('planning')
    await Promise.all([
      off.has('tasks') ? null : load(this.api.get<TodayTasks>('/tasks/today'), value => this.tasks.set(value)),
      off.has('sport') ? null : load(this.api.get<TodaySportRoutine[]>('/sport/routines', { calendarWeeks: 1 }), value => this.sportRoutines.set(value)),
      off.has('sport') ? null : load(this.api.get<TodayChallenge[]>('/sport/challenges', { calendarWeeks: 1, includeStopped: false }), value => this.challenges.set(value)),
      off.has('health') ? null : load(this.api.get<{ supplements: TodaySupplement[] }>('/health/supplements', { includeStopped: false }), value => this.supplements.set(value.supplements)),
      off.has('sport') ? null : load(this.doneToday(), value => this.doneSessions.set(value)),
      sessions ? load(this.sessionsToShow(), value => this.sessions.set(value)) : null,
    ])
    this.loaded.set(true)
    if (errors.length) this.snack.open(errors[0]!, undefined, { duration: 6000 })
  }
}
