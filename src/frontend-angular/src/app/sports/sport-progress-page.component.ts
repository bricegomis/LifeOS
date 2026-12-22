import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'
import { MatMenuModule } from '@angular/material/menu'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { RoutineProgressComponent } from './routine-progress.component'
import { biggestLabel, bucketForSport, compactValue, periodSports, PROGRESS_PERIODS, progressPeriod, sessionBuckets, sessionRange, weekBuckets,
  type ProgressBucket, type ProgressPeriod } from './progress-period'
import { calendarWeeks, challengeAmount, dayLevel, dayMonth, decimal, duration, integer, parisToday } from './sport-format'
import { SportsApiService } from './sports-api.service'
import type { ChallengeDayDto, ChallengeReportDto } from './sports.models'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'

type Metric = 'calories' | 'sessions' | 'distance' | 'duration'

const METRICS: { id: Metric, label: string, value: (bucket: ProgressBucket) => number, format: (value: number) => string }[] = [
  { id: 'calories', label: 'Calories', value: bucket => bucket.calories, format: integer },
  { id: 'sessions', label: 'Séances', value: bucket => bucket.sessionCount, format: value => String(value) },
  { id: 'distance', label: 'Distance', value: bucket => bucket.distanceKm, format: value => decimal(value) },
  { id: 'duration', label: 'Durée', value: bucket => bucket.durationMinutes, format: duration },
]

const UNITS: Record<Metric, string> = { calories: 'kcal', sessions: '', distance: 'km', duration: '' }
const CURRENT: Record<'day' | 'week' | 'month', string> = { day: "aujourd'hui", week: 'semaine en cours', month: 'mois en cours' }
const PER: Record<'day' | 'week' | 'month', string> = { day: 'par jour', week: 'par semaine', month: 'par mois' }
/** More bars than this get short values. */
const DENSE = 8
/** More bars than this show no value and one day label out of five: the tapped bar is detailed under the chart. */
const CROWDED = 12

const STATUS_LABELS: Record<string, string> = { reached: 'atteint', joker: 'joker', missed: 'manqué', in_progress: 'en cours', not_counted: 'hors défi', paused: 'en pause' }

/** Volume per day, week or month over a chosen period, for one discipline or all of them, and, per challenge, its calendar, streak, totals and milestones. */
@Component({
  selector: 'app-sport-progress-page',
  standalone: true,
  imports: [SkeletonComponent, RoutineProgressComponent, MatIconModule, MatMenuModule],
  template: `
    <div class="lo-page">
      <header class="lo-page-head"><h1 class="lo-bar-title">Progression</h1></header>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (loading()) { <app-skeleton variant="page" /> } @else {
        <div class="lo-grid-2">
          <section class="lo-panel" aria-labelledby="progress-weeks">
            <div class="lo-section-head">
              <h2 id="progress-weeks">Volume {{ per() }}</h2>
              @if (sports().length > 1 || sport()) {
                <button type="button" class="lo-filter-chip sport-chip" [class.is-on]="!!sport()" [matMenuTriggerFor]="sportMenu"
                  [attr.aria-label]="'Discipline : ' + sportName()">
                  {{ sportName() }}<mat-icon svgIcon="keyboard_arrow_down" />
                </button>
                <mat-menu #sportMenu="matMenu" xPosition="before">
                  <button mat-menu-item type="button" (click)="chooseSport('')" [attr.aria-checked]="!sport()" role="menuitemradio">
                    <mat-icon svgIcon="check" [class.is-hidden]="!!sport()" />Tous les sports</button>
                  @for (item of sports(); track item.code) {
                    <button mat-menu-item type="button" (click)="chooseSport(item.code)" [attr.aria-checked]="sport() === item.code" role="menuitemradio">
                      <mat-icon svgIcon="check" [class.is-hidden]="sport() !== item.code" />{{ item.label }}</button>
                  }
                </mat-menu>
              }
            </div>
            <div class="lo-chips" role="group" aria-label="Période">
              @for (item of periods; track item.id) {
                <button type="button" class="lo-filter-chip" [class.is-on]="period() === item.id" [attr.aria-pressed]="period() === item.id" (click)="choosePeriod(item.id)">{{ item.label }}</button>
              }
            </div>
            <div class="lo-chips" role="group" aria-label="Mesure affichée">
              @for (item of metrics; track item.id) {
                <button type="button" class="lo-filter-chip" [class.is-on]="metric() === item.id" [attr.aria-pressed]="metric() === item.id" (click)="metric.set(item.id)">{{ item.label }}</button>
              }
            </div>
            @if (periodLoading()) { <app-skeleton /> } @else {
            <div class="chart" [class.is-dense]="bars().length > dense" [class.is-crowded]="bars().length > crowded" role="group" [attr.aria-label]="chartLabel()">
              @for (bar of bars(); track bar.from) {
                <button type="button" class="chart-col" [class.is-picked]="bar.from === picked()?.from" [title]="bar.title" [attr.aria-label]="bar.title"
                  [attr.aria-pressed]="bar.from === picked()?.from" (click)="pickedFrom.set(bar.from)">
                  @if (bars().length <= crowded) { <strong>{{ bar.value }}</strong> }
                  <span class="chart-bar" [class.is-current]="bar.current" [style.height.px]="bar.height"></span>
                  <span class="lo-muted">{{ bar.showLabel ? bar.label : '' }}</span>
                  @if (goalsShown()) { <span class="goals" [class.is-done]="bar.allGoals">{{ bar.goals }}</span> }
                </button>
              }
            </div>
            @if (picked(); as bar) { <p class="chart-detail" aria-live="polite"><strong>{{ bar.title }}</strong> · {{ bar.sessions }}</p> }
            }
            <p class="lo-muted lo-small">Touche une barre pour son détail. {{ goalsShown() ? 'Sous chaque barre : objectifs atteints. ' : '' }}Barre hachurée : {{ current() }}. * : calories partielles.</p>
            @for (record of records(); track record.label) {
              <div class="record-row"><span>{{ record.label }}</span><strong>{{ record.value }}</strong></div>
            }
          </section>

          <section class="lo-panel" aria-labelledby="progress-challenges">
            <h2 id="progress-challenges">Défis du jour</h2>
            @if (!challenges().length) { <p class="lo-muted">Aucun défi pour l'instant.</p> } @else {
              <div class="lo-chips" role="group" aria-label="Défi affiché">
                @for (report of challenges(); track report.challenge.id) {
                  <button type="button" class="lo-filter-chip" [class.is-on]="selected()?.challenge?.id === report.challenge.id" [attr.aria-pressed]="selected()?.challenge?.id === report.challenge.id"
                    (click)="selectedId.set(report.challenge.id)">{{ report.challenge.name }}{{ report.challenge.isActive ? '' : ' (arrêté)' }}</button>
                }
              </div>
              @if (selected(); as report) {
                <div class="lo-stats">
                  <div class="lo-stat"><div class="lo-stat-label">Série</div><div class="lo-stat-value">{{ report.streak }} j</div></div>
                  <div class="lo-stat"><div class="lo-stat-label">Record</div><div class="lo-stat-value">{{ report.record }} j</div></div>
                  <div class="lo-stat"><div class="lo-stat-label">Jokers restants</div><div class="lo-stat-value">{{ report.jokersLeftThisWeek }} / {{ report.jokersPerWeek }}</div></div>
                </div>
                <div class="calendar">
                  <div class="calendar-days" aria-hidden="true"><span>L</span><span>M</span><span>M</span><span>J</span><span>V</span><span>S</span><span>D</span></div>
                  <div class="calendar-weeks" role="img" [attr.aria-label]="'Calendrier des 12 dernières semaines pour ' + report.challenge.name">
                    @for (week of calendar(); track $index) {
                      <div class="calendar-week">
                        @for (day of week; track $index) {
                          @if (day) {
                            <span class="cell" [class]="'cell cell-' + level(day)" [class.is-today]="day.date === report.today" [title]="cellTitle(day)"></span>
                          } @else { <span class="cell cell-none"></span> }
                        }
                      </div>
                    }
                  </div>
                </div>
                <div class="legend">
                  <span><i class="cell cell-zero"></i>0</span><span><i class="cell cell-low"></i>&lt; 50 %</span>
                  <span><i class="cell cell-high"></i>&lt; 100 %</span><span><i class="cell cell-full"></i>Atteint</span><span><i class="cell cell-joker"></i>Joker</span>
                </div>
                <div class="lo-stats">
                  <div class="lo-stat"><div class="lo-stat-label">Depuis le {{ dayMonth(report.challenge.startedOn) }}</div><div class="lo-stat-value">{{ amount(report, report.total) }}</div></div>
                  <div class="lo-stat"><div class="lo-stat-label">Cette année</div><div class="lo-stat-value">{{ amount(report, report.totalThisYear) }}</div></div>
                </div>
                @if (report.nextMilestone; as next) {
                  <div class="goal-row">
                    <div class="goal-row-head"><span class="lo-muted">Prochain palier</span>
                      <strong>{{ amount(report, next) }} (encore {{ amount(report, next - report.total) }})</strong></div>
                    <div class="progress"><span class="is-done" [style.width.%]="milestonePercent(report)"></span></div>
                  </div>
                }
                <div class="lo-tags">
                  @for (milestone of report.milestones; track milestone) {
                    <span class="lo-tag" [class.is-ok]="report.total >= milestone">
                      {{ report.total >= milestone ? '✓ ' : '' }}{{ amount(report, milestone) }}</span>
                  }
                </div>
              }
            }
          </section>
        </div>
        <app-routine-progress />
      }
    </div>
  `,
  styleUrl: './sports.css',
})
export class SportProgressPageComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  readonly loading = signal(true)
  readonly error = signal('')
  readonly buckets = signal<ProgressBucket[]>([])
  readonly period = signal<ProgressPeriod>('8w')
  readonly periodLoading = signal(false)
  readonly periods = PROGRESS_PERIODS
  readonly dense = DENSE
  readonly crowded = CROWDED
  /** Discipline shown, '' for all of them. */
  readonly sport = signal('')
  readonly pickedFrom = signal('')
  readonly challenges = signal<ChallengeReportDto[]>([])
  readonly metric = signal<Metric>('calories')
  readonly selectedId = signal('')
  readonly metrics = METRICS
  readonly dayMonth = dayMonth

  readonly selected = computed(() => this.challenges().find(report => report.challenge.id === this.selectedId()) ?? this.challenges()[0] ?? null)
  readonly calendar = computed(() => calendarWeeks(this.selected()?.calendar ?? []))
  readonly weekly = computed(() => progressPeriod(this.period()).unit === 'week')
  readonly per = computed(() => PER[progressPeriod(this.period()).unit])
  readonly current = computed(() => CURRENT[progressPeriod(this.period()).unit])
  /** Disciplines of the period, plus the chosen one when the period has none of it. */
  readonly sports = computed(() => {
    const sports = periodSports(this.buckets())
    const chosen = this.sport()
    return !chosen || sports.some(item => item.code === chosen) ? sports : [...sports, { code: chosen, label: this.sportLabel(), count: 0 }]
  })
  private readonly sportLabel = signal('')
  readonly shown = computed(() => this.buckets().map(bucket => bucketForSport(bucket, this.sport())))
  readonly sportName = computed(() => this.sports().find(item => item.code === this.sport())?.label ?? 'Tous sports')
  /** Weekly goals count every discipline: hidden while one is chosen. */
  readonly goalsShown = computed(() => this.weekly() && !this.sport())
  readonly bars = computed(() => {
    const metric = METRICS.find(item => item.id === this.metric())!
    const buckets = this.shown()
    const dense = buckets.length > DENSE
    const crowded = buckets.length > CROWDED
    const max = Math.max(1, ...buckets.map(metric.value))
    return buckets.map((bucket, index) => {
      const goalsReached = bucket.goals.filter(goal => goal.reached).length
      const value = metric.value(bucket)
      const partial = metric.id === 'calories' && !bucket.caloriesComplete ? '*' : ''
      return {
        from: bucket.from,
        label: bucket.label,
        title: `${bucket.title} : ${metric.format(value)}${partial}${metric.id === 'sessions' ? '' : ' ' + UNITS[metric.id]}`.trimEnd(),
        sessions: bucket.sessionCount === 0 ? 'aucune séance' : bucket.sessionCount === 1 ? '1 séance' : `${bucket.sessionCount} séances`,
        showLabel: !crowded || (buckets.length - 1 - index) % 5 === 0,
        value: (dense ? compactValue(metric.id, value) : metric.format(value)) + partial,
        height: Math.max(4, Math.round(value * 120 / max)),
        current: bucket.current,
        goals: bucket.goals.length ? `${goalsReached}/${bucket.goals.length}` : '',
        allGoals: bucket.goals.length > 0 && goalsReached === bucket.goals.length,
      }
    })
  })
  readonly chartLabel = computed(() => `${METRICS.find(item => item.id === this.metric())!.label} ${this.per()}` +
    (this.sport() ? `, ${this.sports().find(item => item.code === this.sport())?.label ?? ''}` : ''))
  /** The tapped bar, else the current one. */
  readonly picked = computed(() => this.bars().find(bar => bar.from === this.pickedFrom()) ?? this.bars().at(-1) ?? null)
  readonly records = computed(() => {
    const buckets = this.shown()
    const sessions = buckets.flatMap(bucket => bucket.sessions)
    const longest = sessions.filter(session => session.distanceKm !== null).sort((a, b) => b.distanceKm! - a.distanceKm!)[0]
    const biggest = [...buckets].sort((a, b) => b.calories - a.calories)[0]
    const records = [{ label: `Séances sur ${progressPeriod(this.period()).label}`, value: String(sessions.length) }]
    if (longest) records.push({ label: 'Plus longue sortie', value: `${decimal(longest.distanceKm!)} km · ${dayMonth(longest.date)}` })
    if (biggest?.calories) records.push({ label: biggestLabel(this.period()), value: `${integer(biggest.calories)} kcal · ${biggest.title}` })
    return records
  })

  async ngOnInit(): Promise<void> {
    try {
      const [buckets, challenges] = await Promise.all([this.read(this.period()), firstValueFrom(this.api.challenges(12, true))])
      this.buckets.set(buckets); this.challenges.set(challenges)
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loading.set(false) }
  }

  chooseSport(code: string): void {
    this.sport.set(code)
    this.sportLabel.set(this.sports().find(item => item.code === code)?.label ?? '')
  }

  async choosePeriod(id: ProgressPeriod): Promise<void> {
    if (id === this.period()) return
    this.period.set(id)
    this.periodLoading.set(true)
    this.error.set('')
    try {
      const buckets = await this.read(id)
      if (this.period() === id) this.buckets.set(buckets)
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { if (this.period() === id) this.periodLoading.set(false) }
  }

  /** Weeks come with their goals from the API; days and months are summed here from the sessions. */
  private async read(id: ProgressPeriod): Promise<ProgressBucket[]> {
    const period = progressPeriod(id)
    if (period.unit === 'week') return weekBuckets(await firstValueFrom(this.api.weeks(period.count)))
    const today = parisToday()
    const range = sessionRange(id, today)
    return sessionBuckets(id, today, await firstValueFrom(this.api.sessions(range.from, range.to)))
  }

  level(day: ChallengeDayDto): string { return dayLevel(day.status, day.percent) }
  cellTitle(day: ChallengeDayDto): string { return `${dayMonth(day.date)} : ${day.total} / ${day.target} (${STATUS_LABELS[day.status]})` }
  amount(report: ChallengeReportDto, value: number): string {
    const amount = challengeAmount(report.challenge.unit, value)
    return report.challenge.unit === 'reps' ? `${amount} ${report.challenge.name.toLocaleLowerCase('fr')}` : amount
  }
  milestonePercent(report: ChallengeReportDto): number {
    const next = report.nextMilestone
    if (!next) return 100
    const previous = [...report.milestones].reverse().find(milestone => milestone <= report.total) ?? 0
    return Math.round((report.total - previous) * 100 / (next - previous))
  }
}
