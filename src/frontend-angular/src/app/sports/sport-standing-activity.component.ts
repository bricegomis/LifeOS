import { Component, computed, input, signal } from '@angular/core'
import { dayMonth, duration, integer } from './sport-format'
import { activityBars } from './standing-rules'
import type { SportStandingDto } from './sports.models'

/** Every sport together, in « Où j'en suis » (ADR 0044): hours per week and per discipline. */
@Component({
  selector: 'app-sport-standing-activity',
  standalone: true,
  template: `
    <section class="lo-panel" aria-labelledby="standing-activity">
      <h2 id="standing-activity">Sport par semaine</h2>
      <p class="big">{{ duration(summary().averageMinutes) }}</p>
      <p class="lo-muted">En moyenne sur tes 12 dernières semaines entières.
        @if (summary().weeksCounted) { En {{ activity().year }}, {{ summary().weeksReached }} semaine{{ summary().weeksReached > 1 ? 's' : '' }} sur {{ summary().weeksCounted }} à {{ duration(activity().weeklyMinutes) }} ou plus. }</p>
      <div class="lo-chips" role="group" aria-label="Marche">
        <button type="button" class="lo-filter-chip" [class.is-on]="walking()" [attr.aria-pressed]="walking()" (click)="walking.set(true)">Tout compris</button>
        <button type="button" class="lo-filter-chip" [class.is-on]="!walking()" [attr.aria-pressed]="!walking()" (click)="walking.set(false)">Sans la marche</button>
      </div>
      <div class="weeks" role="img" [attr.aria-label]="'Durée de sport par semaine sur six mois, ' + duration(summary().averageMinutes) + ' en moyenne'">
        @for (bar of chart().bars; track bar.monday) {
          <span class="week" [title]="bar.title" (pointerenter)="picked.set(bar.title)"><span [class.is-reached]="bar.reached" [style.height.%]="bar.percent"></span></span>
        }
        <span class="line" [style.bottom.%]="chart().line" aria-hidden="true"></span>
      </div>
      <div class="axis lo-small"><span>{{ dayMonth(activity().weeks[0]!.monday) }}</span><span aria-live="polite">{{ picked() }}</span><span>{{ dayMonth(activity().weeks.at(-1)!.monday) }}</span></div>
      <p class="lo-help">Trait pointillé : {{ duration(activity().weeklyMinutes) }}, le minimum conseillé par l’OMS pour une activité modérée (2 h 30 à 5 h).
        <a [href]="standing().sources.weeklyMinutes.url" target="_blank" rel="noopener">Source : {{ standing().sources.weeklyMinutes.title }}</a><br>
        En France, {{ activity().french.menPercent }} % des hommes et {{ activity().french.womenPercent }} % des femmes déclaraient atteindre les recommandations en {{ activity().french.year }}, toute activité physique comprise, pas seulement le sport.
        <a [href]="standing().sources.activity.url" target="_blank" rel="noopener">Source : {{ standing().sources.activity.title }}</a></p>
    </section>

    <section class="lo-panel" aria-labelledby="standing-sports">
      <h2 id="standing-sports">En {{ activity().year }}, par discipline</h2>
      @if (!sports().length) { <p class="lo-muted">Aucune séance cette année pour l’instant.</p> }
      <ul>
        @for (row of sports(); track row.sport) {
          <li><span class="sport-name">{{ row.label }}</span><span class="sport-bar" aria-hidden="true"><span [style.width.%]="row.percent"></span></span>
            <span class="sport-value"><strong>{{ row.hours }}</strong>@if (row.km) { <span class="lo-muted lo-small">{{ row.km }}</span> }</span></li>
        }
      </ul>
    </section>
  `,
  styles: [`
    :host { display: flex; flex-direction: column; gap: 20px; }
    p { margin: 0; }
    a { color: var(--mat-sys-primary); }
    .big { font: var(--mat-sys-display-small); font-weight: 700; }
    .weeks { position: relative; display: flex; height: 160px; align-items: stretch; gap: 4px; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .week { display: flex; min-width: 0; flex: 1 1 0; align-items: flex-end; }
    .week > span { width: 100%; border-radius: 4px 4px 0 0; background: color-mix(in srgb, var(--mat-sys-primary) 45%, var(--mat-sys-surface)); }
    .week > span.is-reached { background: var(--mat-sys-primary); }
    .line { position: absolute; right: 0; left: 0; border-top: 2px dashed var(--mat-sys-on-surface); pointer-events: none; }
    .axis { display: flex; justify-content: space-between; gap: 8px; color: var(--mat-sys-on-surface-variant); }
    ul { display: flex; flex-direction: column; gap: 4px; margin: 0; padding: 0; list-style: none; }
    li { display: flex; min-height: 36px; align-items: center; gap: 12px; }
    .sport-name { flex: 0 0 104px; }
    .sport-bar { min-width: 0; flex: 1 1 auto; }
    .sport-bar > span { display: block; height: 12px; min-width: 2px; border-radius: 0 4px 4px 0; background: var(--mat-sys-primary); }
    .sport-value { display: flex; flex: 0 0 76px; flex-direction: column; align-items: flex-end; white-space: nowrap; }
  `],
})
export class SportStandingActivityComponent {
  readonly standing = input.required<SportStandingDto>()
  readonly walking = signal(true)
  readonly picked = signal('')
  readonly activity = computed(() => this.standing().activity)
  readonly summary = computed(() => this.walking() ? this.activity().all : this.activity().withoutWalking)
  readonly chart = computed(() => activityBars(this.activity(), this.walking()))
  readonly sports = computed(() => {
    const rows = this.activity().sports.filter(row => this.walking() || row.sport !== 'walking')
    const max = Math.max(1, ...rows.map(row => row.minutes))
    return rows.map(row => ({
      sport: row.sport, label: row.sportLabel, percent: row.minutes * 100 / max,
      hours: row.minutes < 60 ? duration(row.minutes) : `${Math.round(row.minutes / 60)} h`,
      km: row.distanceKm ? `${integer(row.distanceKm)} km` : '',
    }))
  })
  readonly duration = duration
  readonly dayMonth = dayMonth
}
