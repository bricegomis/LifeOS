import { Component, computed, inject, input, output, signal } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'
import { MatMenuModule } from '@angular/material/menu'
import { MatSnackBar } from '@angular/material/snack-bar'
import { RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { isHandset } from '@/app/shared/ui/breakpoints'
import { dayMonth, decimal, monthYear } from './sport-format'
import {
  distanceRows, drawnWeeks, fullDay, PACES, projection, recordLine, regularityLine, runningBars, shares, spikeLine, stepBars, stepGoals, STOP_REASONS, stopsLine,
  vo2Band, vo2Rank,
} from './standing-rules'
import { SportsApiService } from './sports-api.service'
import type { RunningStopDto, RunningStopReason, SportStandingDto } from './sports.models'

/** Running part of « Où j'en suis » (ADR 0044). */
@Component({
  selector: 'app-sport-standing-running',
  standalone: true,
  imports: [MatIconModule, MatMenuModule, RouterLink],
  template: `
    @if (!running().record) {
      <p class="lo-empty">Pas encore de course. La première séance de course, à la main ou par Garmin, ouvre cette page.</p>
    } @else {
      <section class="hero" aria-labelledby="standing-hero">
        <h2 id="standing-hero">Courir sans arrêt</h2>
        @if (running().current; as current) {
          <p class="big">{{ current.days }} jour{{ current.days > 1 ? 's' : '' }}</p>
          <p>Depuis le {{ fullDay(current.from) }}. Un arrêt, c’est {{ running().stopDays }} jours ou plus sans courir : une semaine légère ne casse rien.</p>
        } @else {
          <p class="big">En pause</p>
          <p>Dernière course le {{ fullDay(running().stops[0]!.lastRunOn) }}, il y a {{ running().stops[0]!.days }} jours. Les paliers gagnés restent gagnés ; le compteur repart à ta prochaine sortie.</p>
        }
        <ol class="steps">
          @for (step of steps(); track step.days) {
            <li><span class="step-track" aria-hidden="true"><span [style.width.%]="step.percent"></span></span><strong>{{ step.label }}</strong><span class="lo-small">{{ step.sub }}</span></li>
          }
        </ol>
        <p>@for (goal of goals(); track goal.lead) { {{ goal.lead }} : <strong>{{ goal.text }}</strong>. } {{ record() }}</p>
      </section>

      <section class="lo-panel long-run" aria-labelledby="standing-long">
        <div><h2 id="standing-long">Prochaine sortie longue</h2>
          <p class="long-value">{{ running().nextLongRunKm ? decimal(running().nextLongRunKm!) + ' km au plus' : 'Reprends court' }}</p></div>
        <p class="lo-muted">
          @if (running().longestRecent; as longest) { Ta plus longue des 30 derniers jours fait {{ decimal(longest.distanceKm!) }} km ({{ dayMonth(longest.date) }}). }
          @else { Aucune distance ces 30 derniers jours : le repère reviendra avec ta première sortie. }
          {{ standing().sources.longRun.note }}
          <a [href]="standing().sources.longRun.url" target="_blank" rel="noopener">Source : {{ standing().sources.longRun.title }}</a>
        </p>
      </section>

      <section class="lo-panel" aria-labelledby="standing-distances">
        <h2 id="standing-distances">Les distances</h2>
        <p class="lo-muted">{{ regularity() }}</p>
        <ul class="distances">
          @for (row of distances(); track row.code) {
            <li>
              <mat-icon [svgIcon]="row.state === 'done' ? 'check_circle' : row.state === 'next' ? 'flag' : 'radio_button_unchecked'" [class.is-mine]="row.state !== 'later'" aria-hidden="true" />
              <div class="distance-text"><strong>{{ row.name }}</strong><span class="lo-muted lo-small">{{ row.mine }}</span></div>
              <div class="distance-french">
                <span>{{ row.french === null ? 'Pas de chiffre fiable' : row.french + ' % des Français' }}</span>
                @if (row.french !== null) { <span class="french-track" aria-hidden="true"><span [style.width.%]="row.french"></span></span> }
              </div>
            </li>
          }
        </ul>
        <p class="lo-help">Barre bleue : part des Français qui disent avoir déjà couru la distance. Hommes, dans le même ordre : {{ men() }}. Femmes : {{ women() }}.
          {{ standing().sources.distances.note }}
          <a [href]="standing().sources.distances.url" target="_blank" rel="noopener">Source : {{ standing().sources.distances.title }}</a></p>
      </section>

      @if (projected(); as rows) {
        <section class="lo-panel" aria-labelledby="standing-half">
          <h2 id="standing-half">Vers le semi, sans te presser</h2>
          <div class="lo-chips" role="group" aria-label="Rythme de progression">
            @for (item of paces; track item.days) {
              <button type="button" class="lo-filter-chip" [class.is-on]="pace() === item.days" [attr.aria-pressed]="pace() === item.days" (click)="pace.set(item.days)">{{ item.label }}</button>
            }
          </div>
          <div class="lo-stats" aria-live="polite">
            @for (row of rows; track row.name) {
              <div class="lo-stat"><div class="lo-stat-label">{{ row.name }}</div><div class="lo-stat-value">{{ row.when ?? 'à ta portée' }}</div></div>
            }
          </div>
          <p class="lo-help">En allongeant ta plus longue sortie de 10 % à chaque fois, à partir de {{ decimal(running().longestRecent!.distanceKm!) }} km. Un arrêt décale la date, il n’efface pas les paliers gagnés.</p>
        </section>
      }

      <section class="lo-panel" aria-labelledby="standing-weeks">
        <div class="lo-panel-head"><h2 id="standing-weeks">{{ weeksTitle() }}</h2><span class="lo-muted" aria-live="polite">{{ picked() }}</span></div>
        <div class="weeks" role="img" [attr.aria-label]="weeksTitle() + ' : ' + regularity()">
          @for (bar of bars(); track bar.monday) {
            <span class="week" [class.is-empty]="bar.empty" [title]="bar.title" (pointerenter)="picked.set(bar.title)"><span [style.height.%]="bar.percent"></span></span>
          }
        </div>
        <div class="axis lo-small" aria-hidden="true">@for (tick of axis(); track $index) { <span>{{ tick }}</span> }</div>
        <div class="legend lo-small"><span><i class="km"></i>km par semaine (maximum {{ maxKm() }})</span><span><i class="none"></i>semaine sans course</span></div>
        @if (running().stops.length) {
          <ul class="stops">
            @for (stop of running().stops; track stop.lastRunOn) {
              <li>
                <div class="stop-text"><strong>{{ capitalized(monthYear(stop.lastRunOn)) }} · {{ stop.days }} jours{{ stop.resumedOn ? '' : ', en cours' }}</strong>
                  <span class="lo-muted lo-small">{{ spikeLine(stop.spike, stop.lastRunOn) }}</span></div>
                <button type="button" class="lo-filter-chip" [class.is-on]="!!stop.reason" [matMenuTriggerFor]="reasons" [disabled]="saving()"
                  [attr.aria-label]="'Raison de l’arrêt de ' + monthYear(stop.lastRunOn) + ' : ' + (stop.reasonLabel ?? 'à noter')">
                  {{ stop.reasonLabel ?? 'Noter la raison' }}<mat-icon svgIcon="keyboard_arrow_down" /></button>
                <mat-menu #reasons="matMenu" xPosition="before">
                  @for (reason of stopReasons; track reason.code) { <button mat-menu-item type="button" (click)="setReason(stop, reason.code)">{{ reason.label }}</button> }
                  @if (stop.reason) { <button mat-menu-item type="button" (click)="setReason(stop, null)">Effacer la raison</button> }
                </mat-menu>
              </li>
            }
          </ul>
          <p class="lo-help">{{ stopsNote() }}</p>
        }
      </section>

      @if (standing().vo2Max; as vo2) {
        <section class="lo-panel" aria-labelledby="standing-vo2">
          <div class="lo-panel-head"><h2 id="standing-vo2">VO2max : {{ decimal(vo2.value) }}{{ vo2.value === vo2.best ? ', ton record' : '' }}</h2>
            @if (vo2.firstOn !== vo2.date) { <span class="lo-muted">{{ decimal(vo2.first) }} en {{ monthYear(vo2.firstOn) }}</span> }</div>
          @if (vo2.position; as place) {
            <div class="scale" role="img" [attr.aria-label]="'Ta VO2max : ' + rank(place) + ', ' + band(place)">
              <span class="scale-me" [class.is-left]="place.percentile < 40" [style.left.%]="place.percentile">Toi, {{ rank(place) }}</span>
              <span class="scale-mark" [style.left.%]="place.percentile"></span>
              <span class="scale-bands"><i></i><i></i><i></i><i></i><i></i></span>
              <span class="scale-tick" style="left: 25%">{{ decimal(place.p25) }}</span><span class="scale-tick" style="left: 50%">{{ decimal(place.p50) }}</span>
              <span class="scale-tick" style="left: 75%">{{ decimal(place.p75) }}</span><span class="scale-tick" style="left: 90%">{{ decimal(place.p90) }}</span>
            </div>
            <p class="lo-help">{{ band(place) }}. {{ standing().sources.vo2Max.note }} Ta valeur est estimée par la montre, pas mesurée en labo.
              <a [href]="standing().sources.vo2Max.url" target="_blank" rel="noopener">Source : {{ standing().sources.vo2Max.title }}</a></p>
          } @else if (!vo2.profileComplete) {
            <p class="lo-muted">Ajoute ton sexe et ta date de naissance dans <a routerLink="/settings">Paramètres</a> pour te situer dans ta tranche d’âge.</p>
          }
        </section>
      }
    }
  `,
  styles: [`
    :host { display: flex; flex-direction: column; gap: 20px; }
    p { margin: 0; }
    ol, ul { margin: 0; padding: 0; list-style: none; }
    a { color: var(--mat-sys-primary); }
    .hero { display: flex; flex-direction: column; gap: 8px; padding: 20px 24px; border-radius: 12px; background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .hero h2 { margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
    .big { font: var(--mat-sys-display-small); font-weight: 700; }
    .steps { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 6px; margin: 8px 0; }
    .steps li { display: flex; flex-direction: column; gap: 4px; }
    .step-track { display: block; height: 10px; overflow: hidden; border-radius: 5px; background: var(--mat-sys-surface); }
    .step-track > span { display: block; height: 100%; border-radius: 5px; background: var(--mat-sys-primary); }
    .long-run { flex-direction: row; flex-wrap: wrap; align-items: center; gap: 12px 24px; }
    .long-run h2 { margin: 0; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-title-small); }
    .long-run > p { flex: 1 1 300px; min-width: 0; }
    .long-value { font: var(--mat-sys-headline-medium); font-weight: 700; }
    .distances li { display: flex; align-items: center; gap: 12px; padding: 12px 0; }
    .distances li + li, .stops li { border-top: 1px solid var(--mat-sys-outline-variant); }
    .distances mat-icon { flex: none; color: var(--mat-sys-outline); }
    .distances mat-icon.is-mine { color: var(--mat-sys-primary); }
    .distance-text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; }
    .distance-french { display: flex; flex: 0 0 min(240px, 34%); flex-direction: column; gap: 4px; font: var(--mat-sys-label-medium); }
    .french-track { display: block; height: 8px; overflow: hidden; border-radius: 4px; background: var(--mat-sys-surface-container-highest); }
    .french-track > span { display: block; height: 100%; border-radius: 4px; background: var(--lo-chart-1); }
    .weeks { display: flex; height: 140px; align-items: stretch; gap: 2px; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .week { display: flex; min-width: 0; flex: 1 1 0; align-items: flex-end; }
    .week.is-empty, .legend .none { background: var(--mat-sys-tertiary-container); }
    .week > span { width: 100%; border-radius: 2px 2px 0 0; background: var(--mat-sys-primary); }
    .week:hover > span { background: color-mix(in srgb, var(--mat-sys-primary) 70%, var(--mat-sys-on-surface)); }
    .axis { display: flex; justify-content: space-between; color: var(--mat-sys-on-surface-variant); }
    .legend { display: flex; flex-wrap: wrap; gap: 4px 16px; color: var(--mat-sys-on-surface-variant); }
    .legend span { display: inline-flex; align-items: center; gap: 6px; }
    .legend i { width: 12px; height: 12px; border-radius: 3px; }
    .legend .km { background: var(--mat-sys-primary); }
    .stops li { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 12px; padding: 10px 0; }
    .stop-text { display: flex; min-width: 0; flex: 1 1 220px; flex-direction: column; }
    .scale { position: relative; height: 74px; }
    .scale-bands { position: absolute; top: 32px; right: 0; left: 0; display: grid; grid-template-columns: 25fr 25fr 25fr 15fr 10fr; gap: 2px; height: 14px; overflow: hidden; border-radius: 7px; }
    .scale-bands i:nth-child(1) { background: color-mix(in srgb, var(--lo-chart-1) 15%, var(--mat-sys-surface)); }
    .scale-bands i:nth-child(2) { background: color-mix(in srgb, var(--lo-chart-1) 32%, var(--mat-sys-surface)); }
    .scale-bands i:nth-child(3) { background: color-mix(in srgb, var(--lo-chart-1) 54%, var(--mat-sys-surface)); }
    .scale-bands i:nth-child(4) { background: color-mix(in srgb, var(--lo-chart-1) 78%, var(--mat-sys-surface)); }
    .scale-bands i:nth-child(5) { background: var(--lo-chart-1); }
    .scale-me { position: absolute; top: 0; padding: 0 6px; transform: translateX(-100%); font: var(--mat-sys-title-small); font-weight: 700; white-space: nowrap; }
    .scale-me.is-left { transform: none; }
    .scale-mark { position: absolute; z-index: 1; top: 4px; width: 3px; height: 46px; margin-left: -1px; background: var(--mat-sys-on-surface); }
    .scale-tick { position: absolute; top: 52px; transform: translateX(-50%); color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-small); }
    @media (max-width: 760px) { .hero { padding: 16px; } }
  `],
})
export class SportStandingRunningComponent {
  private readonly api = inject(SportsApiService)
  private readonly snack = inject(MatSnackBar)
  readonly standing = input.required<SportStandingDto>()
  readonly changed = output<void>()
  readonly paces = PACES
  readonly stopReasons = STOP_REASONS
  readonly pace = signal(14)
  readonly picked = signal('')
  readonly saving = signal(false)
  /** The phone has room for one year of weeks. */
  private readonly weekCount = isHandset() ? 52 : 104

  readonly running = computed(() => this.standing().running)
  readonly steps = computed(() => stepBars(this.running()))
  readonly goals = computed(() => stepGoals(this.running(), this.standing().today))
  readonly record = computed(() => recordLine(this.running()))
  readonly regularity = computed(() => regularityLine(this.running()))
  readonly distances = computed(() => distanceRows(this.running()))
  readonly men = computed(() => shares(this.running().distances, 'men'))
  readonly women = computed(() => shares(this.running().distances, 'women'))
  readonly projected = computed(() => {
    const base = this.running().longestRecent?.distanceKm
    return base ? projection(base, this.pace(), this.standing().today) : null
  })
  private readonly weeks = computed(() => drawnWeeks(this.running(), this.weekCount))
  readonly bars = computed(() => runningBars(this.weeks()))
  readonly weeksTitle = computed(() => this.weeks().length >= 100 ? 'Deux ans de course' : this.weeks().length === 52 ? 'Un an de course' : 'La course, semaine par semaine')
  readonly maxKm = computed(() => Math.round(Math.max(0, ...this.weeks().map(week => week.km))))
  readonly axis = computed(() => {
    const weeks = this.weeks()
    const middle = weeks.length > 8 ? [weeks[Math.floor(weeks.length / 2)]!] : []
    return [weeks[0]!, ...middle, ...(weeks.length > 1 ? [weeks.at(-1)!] : [])].map(week => monthYear(week.monday))
  })
  readonly stopsNote = computed(() => stopsLine(this.running()))

  readonly decimal = decimal
  readonly dayMonth = dayMonth
  readonly monthYear = monthYear
  readonly fullDay = fullDay
  readonly spikeLine = spikeLine
  readonly rank = vo2Rank
  readonly band = vo2Band
  capitalized(text: string): string { return text.charAt(0).toLocaleUpperCase('fr') + text.slice(1) }

  async setReason(stop: RunningStopDto, reason: RunningStopReason | null): Promise<void> {
    if (this.saving() || reason === stop.reason) return
    this.saving.set(true)
    try {
      await firstValueFrom(this.api.setStopReason(stop.lastRunOn, reason))
      this.changed.emit()
    } catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
    finally { this.saving.set(false) }
  }
}
