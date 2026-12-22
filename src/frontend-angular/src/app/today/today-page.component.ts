import { BreakpointObserver } from '@angular/cdk/layout'
import { Component, computed, inject, OnInit, signal, viewChild } from '@angular/core'
import { MatBottomSheet } from '@angular/material/bottom-sheet'
import { MatDialog } from '@angular/material/dialog'
import { MatSnackBar } from '@angular/material/snack-bar'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { DayService } from '@/app/core/navigation/day.service'
import { parisToday } from '@/app/core/paris-day'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { UsagesService } from '@/app/core/usages/usages.service'
import { HANDSET_QUERY } from '@/app/shared/ui/breakpoints'
import { QuickCaptureComponent, type QuickCaptureResult } from './quick-capture.component'
import { TodayAgendaComponent } from './today-agenda.component'
import { goalAmount, hrvText, nightLine, sleepText, stepsText, type TodayGoal, type TodayNight } from './today-rules'

interface TodayWellness extends TodayNight { date: string }
interface TodaySession { id: string, sportLabel: string, startedAt: string, endedAt: string, durationMinutes: number, distanceKm: number | null, source: string, garminName: string | null }
interface TodayWeek { monday: string, sunday: string, goals: TodayGoal[] }
interface TodayGarmin { state: string, stateLabel: string, waitsForCode: boolean, lastSuccessAt: string | null }

/**
 * The day at a glance (ADR 0019, ADR 0021): what is left to tick today first, then last night, energy,
 * today's sessions and steps, the week's goals.
 * A shell page that reads the Tasks, Sport and Health endpoints; it becomes the planner's home (ADR 0009).
 */
@Component({
  selector: 'app-today-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink, TodayAgendaComponent],
  template: `
    <div class="lo-page is-wide">
      <header class="lo-page-head"><div class="lo-page-title"><h1 class="lo-bar-title">Aujourd’hui</h1>
        @if (health() && nightLine()) { <p class="lo-intro"><a class="night" routerLink="/health/sleep">{{ nightLine() }}</a></p> }</div>
        @if (canNote()) { <button mat-stroked-button type="button" class="lo-desktop-only" (click)="capture()"><mat-icon svgIcon="add" />Noter…</button> }</header>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if ((sport() || health()) && garminWarning(); as warning) {
        <p class="lo-notice warn" role="status"><mat-icon svgIcon="mark_email_unread" /><span>{{ warning }}</span>
          <a mat-flat-button routerLink="/sports/garmin">{{ garmin()?.waitsForCode ? 'Saisir le code' : 'Voir' }}</a></p>
      }
      <div class="columns">
      <app-today-agenda #agenda class="todo-column" />
      <div class="well-column">
      @if (health()) {
      <section class="lo-section lo-desktop-only" aria-labelledby="today-night">
        <div class="lo-section-head"><h2 id="today-night">Cette nuit</h2><a mat-button routerLink="/health/sleep"><mat-icon svgIcon="bedtime" />Sommeil</a></div>
        <div class="lo-stats">
          <div class="lo-stat"><div class="lo-stat-label">Sommeil</div><div class="lo-stat-value">{{ sleep().value }}</div><div class="lo-help">{{ sleep().sub }}</div></div>
          <div class="lo-stat"><div class="lo-stat-label">Body Battery au réveil</div><div class="lo-stat-value">{{ night()?.bodyBatteryWake ?? '—' }}</div></div>
          <div class="lo-stat"><div class="lo-stat-label">HRV</div><div class="lo-stat-value">{{ hrv().value }}</div><div class="lo-help">{{ hrv().sub }}</div></div>
          <div class="lo-stat"><div class="lo-stat-label">FC au repos</div><div class="lo-stat-value">{{ night()?.restingHeartRate ? night()!.restingHeartRate + ' bpm' : '—' }}</div></div>
        </div>
      </section>

      }
      @if (sport()) {
      <section class="lo-section" aria-labelledby="today-sessions">
        <div class="lo-section-head"><h2 id="today-sessions">Séances du jour</h2><a mat-button routerLink="/sports/sessions"><mat-icon svgIcon="history" />Séances</a></div>
        @if (sessions().length) {
          <div class="lo-list">
            @for (session of sessions(); track session.id) {
              <a class="lo-row lo-row-main" [routerLink]="['/sports/session', session.id]">
                <span class="lo-row-text"><span class="lo-row-title">{{ session.sportLabel }}{{ session.garminName && session.garminName !== session.sportLabel ? ' · ' + session.garminName : '' }}</span>
                  <span class="lo-row-sub">{{ time(session.startedAt) }} – {{ time(session.endedAt) }} · {{ session.durationMinutes }} min{{ session.distanceKm ? ' · ' + km(session.distanceKm) + ' km' : '' }}</span></span>
                @if (session.source === 'garmin') { <mat-icon svgIcon="watch" aria-label="Garmin" /> }
              </a>
            }
          </div>
        } @else {
          <p class="lo-empty">Aucune séance faite aujourd’hui. Celles de la montre arrivent à la prochaine synchro Garmin.</p>
        }
      </section>
      }

      @if (sport() && week(); as w) {
        <section class="lo-section" aria-labelledby="today-goals">
          <div class="lo-section-head"><h2 id="today-goals">Objectifs de la semaine</h2><a mat-button routerLink="/sports/goals"><mat-icon svgIcon="flag" />Objectifs</a></div>
          @if (w.goals.length) {
            <div class="lo-list goals">
              @for (progress of w.goals; track progress.goal.id) {
                <div class="goal">
                  <div class="goal-head"><strong>{{ progress.goal.label }}</strong><span [class.done]="progress.reached">{{ amount(progress) }}</span></div>
                  <div class="bar"><span [style.width.%]="percent(progress)"></span></div>
                </div>
              }
            </div>
          } @else { <p class="lo-empty">Aucun objectif cette semaine.</p> }
        </section>
      }

      @if (health()) {
      <section class="lo-section" aria-labelledby="today-day">
        <h2 id="today-day">Journée</h2>
        <div class="lo-stats">
          <div class="lo-stat"><div class="lo-stat-label">Pas</div><div class="lo-stat-value">{{ steps() }}</div></div>
          <div class="lo-stat"><div class="lo-stat-label">Stress moyen</div><div class="lo-stat-value">{{ day()?.stressAverage ?? '—' }}</div></div>
        </div>
        @if (garmin(); as g) { <p class="lo-help">Synchro Garmin : {{ g.stateLabel.toLowerCase() }}{{ g.lastSuccessAt ? ', dernière réussie à ' + time(g.lastSuccessAt) : '' }}.</p> }
      </section>
      }
      </div>
      </div>
      @if (canNote()) {
      <button type="button" class="capture-bar lo-phone-only" (click)="capture()">
        <span class="plus"><mat-icon svgIcon="add" /></span>{{ !health() ? 'Noter un todo…' : !tasksOn() ? 'Noter un symptôme…' : 'Noter un todo, un symptôme…' }}</button>
      }
    </div>
  `,
  styles: [`
    .night { color: inherit; }
    /* Phone: the quick capture stays at the bottom of the page, above the tab bar (ADR 0023). */
    .capture-bar {
      position: sticky; bottom: 8px; z-index: 2; display: flex; align-items: center; gap: 10px; width: 100%; padding: 10px 14px;
      border: 0; border-radius: 28px; background: var(--mat-sys-surface-container-high); color: var(--mat-sys-on-surface-variant);
      font: var(--mat-sys-body-large); text-align: left; box-shadow: var(--mat-sys-level2);
    }
    .capture-bar .plus { display: grid; width: 32px; height: 32px; place-items: center; border-radius: 16px; background: var(--mat-sys-primary); color: var(--mat-sys-on-primary); }
    .columns { display: flex; flex-wrap: wrap; align-items: flex-start; gap: 24px; }
    .todo-column, .well-column { display: flex; min-width: 0; flex: 1 1 340px; flex-direction: column; gap: 16px; }
    .lo-notice.warn { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; }
    .lo-notice.warn span { flex: 1 1 200px; }
    .lo-row-main { gap: 12px; color: inherit; text-decoration: none; }
    .goals { display: flex; flex-direction: column; padding: 4px 16px; }
    .goal { display: flex; flex-direction: column; gap: 6px; padding: 12px 0; }
    .goal + .goal { border-top: 1px solid var(--mat-sys-outline-variant); }
    .goal-head { display: flex; justify-content: space-between; gap: 8px; }
    .goal-head .done { color: var(--mat-sys-primary); font-weight: 700; }
    .bar { height: 8px; overflow: hidden; border-radius: 4px; background: var(--mat-sys-secondary-container); }
    .bar span { display: block; height: 100%; background: var(--mat-sys-primary); }
  `],
})
export class TodayPageComponent implements OnInit {
  private readonly api = inject(LifeosApiService)
  private readonly usages = inject(UsagesService)
  /** What the account uses (ADR 0044). */
  readonly health = computed(() => !this.usages.off().has('health'))
  readonly sport = computed(() => !this.usages.off().has('sport'))
  readonly tasksOn = computed(() => !this.usages.off().has('tasks'))
  readonly canNote = computed(() => this.health() || this.tasksOn())
  private readonly sheet = inject(MatBottomSheet)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly breakpoints = inject(BreakpointObserver)
  private readonly agenda = viewChild<TodayAgendaComponent>('agenda')
  readonly wellness = signal<TodayWellness[]>([])
  readonly sessions = signal<TodaySession[]>([])
  readonly week = signal<TodayWeek | null>(null)
  readonly garmin = signal<TodayGarmin | null>(null)
  readonly error = signal('')
  private readonly today = inject(DayService).today
  readonly night = computed(() => this.wellness().find(day => day.date === this.today()) ?? null)
  readonly day = computed(() => this.night() ?? this.wellness().at(-1) ?? null)
  readonly sleep = computed(() => sleepText(this.night()))
  readonly hrv = computed(() => hrvText(this.night()))
  readonly steps = computed(() => stepsText(this.night()?.steps ?? null))
  readonly nightLine = computed(() => nightLine(this.night()))
  readonly garminWarning = computed(() => {
    const g = this.garmin()
    if (!g || g.state === 'ok' || g.state === 'never') return ''
    return g.waitsForCode ? 'Garmin attend un code pour reprendre la synchro.' : `Garmin : ${g.stateLabel.toLowerCase()}.`
  })

  time(instant: string): string {
    return new Intl.DateTimeFormat('fr-FR', { timeZone: 'Europe/Paris', hour: 'numeric', minute: '2-digit' }).format(new Date(instant)).replace(':', ' h ')
  }
  km(value: number): string { return value.toFixed(2).replace('.', ',') }
  readonly amount = goalAmount
  percent(progress: TodayGoal): number { return Math.min(100, Math.round(progress.achieved * 100 / progress.target)) }

  /** Quick capture (ADR 0023): a bottom sheet on the phone, a small window on the computer. */
  capture(): void {
    const data = { today: this.today() }
    if (this.breakpoints.isMatched(HANDSET_QUERY)) {
      const ref = this.sheet.open<QuickCaptureComponent, unknown, QuickCaptureResult>(QuickCaptureComponent, { ariaLabel: 'Noter', autoFocus: 'input' })
      ref.instance.data = data
      ref.instance.close = result => ref.dismiss(result)
      ref.afterDismissed().subscribe(result => void this.captured(result))
    } else {
      const ref = this.dialog.open<QuickCaptureComponent, unknown, QuickCaptureResult>(QuickCaptureComponent, {
        width: 'min(480px, calc(100vw - 32px))', autoFocus: 'input', ariaLabel: 'Noter',
      })
      ref.componentInstance.data = data
      ref.componentInstance.close = result => ref.close(result)
      ref.afterClosed().subscribe(result => void this.captured(result))
    }
  }

  private async captured(result: QuickCaptureResult | undefined): Promise<void> {
    if (!result) return
    if ('saved' in result) {
      this.snack.open(result.saved, undefined, { duration: 4000 })
      await this.agenda()?.refresh()
    } else if (result.details === 'todo') {
      await this.router.navigate(['/tasks'], { queryParams: { new: result.title, due: result.dueOn ?? '' } })
    } else {
      await this.router.navigate(['/health/symptoms'])
    }
  }

  constructor() { inject(DayService).onReload(() => this.load()) }

  async ngOnInit(): Promise<void> { await this.load() }

  private async load(): Promise<void> {
    const today = this.today()
    const yesterday = parisToday(new Date(Date.now() - 86_400_000))
    this.error.set('')
    const load = async <T>(call: () => Promise<T>, set: (value: T) => void) => {
      try { set(await call()) } catch (error) { this.error.set(apiErrorMessage(error)) }
    }
    await Promise.all([
      this.health() ? load(() => firstValueFrom(this.api.get<TodayWellness[]>('/health/wellness', { from: yesterday, to: today })), value => this.wellness.set(value)) : null,
      this.sport() ? load(() => firstValueFrom(this.api.get<TodaySession[]>('/sport/sessions', { from: today, to: today })), value => this.sessions.set(value)) : null,
      this.sport() ? load(() => firstValueFrom(this.api.get<TodayWeek[]>('/sport/weeks', { count: 1 })), value => this.week.set(value.at(-1) ?? null)) : null,
      this.sport() || this.health() ? load(() => firstValueFrom(this.api.get<TodayGarmin>('/account/garmin')), value => this.garmin.set(value)) : null,
    ])
  }
}
