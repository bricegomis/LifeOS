import { Component, input } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'
import type { GoalLine } from './session-rules'

/**
 * The sport of the shown week in the Semainier (ADR 0036): each goal done / planned / proposed over its target, the sessions to
 * validate, and on the computer the legend of the blocks.
 */
@Component({
  selector: 'app-week-sport-strip',
  standalone: true,
  imports: [MatIconModule],
  template: `
    @if (goals().length || toValidate()) {
      @if (phone()) {
        <div class="line" aria-label="Objectifs de la semaine">
          @for (g of goals(); track g.label) { <span [class.is-missing]="g.missing"><b>{{ g.value }}</b> {{ g.label }}</span> }
          @if (toValidate()) { <span class="is-missing"><b>{{ toValidate() }}</b> à valider</span> }
        </div>
      } @else {
        <section class="goals" aria-label="Objectifs de la semaine">
          @for (g of goals(); track g.label) {
            <div class="goal">
              <span class="label">{{ g.label }}</span>
              <span class="value">{{ g.value }}</span>
              <span class="bar" aria-hidden="true"><span class="done" [style.width.%]="g.donePct"></span><span class="plan" [style.width.%]="g.planPct"></span></span>
              <span class="sub" [class.is-missing]="g.missing">{{ g.sub }}</span>
            </div>
          }
          <div class="goal">
            <span class="label">À valider</span>
            <span class="value">{{ toValidate() }}</span>
            <span class="sub">{{ toValidate() ? 'aucune séance faite ne correspond' : 'rien à valider' }}</span>
          </div>
        </section>
      }
    }
    @if (!phone()) {
      <ul class="legend" aria-label="Légende">
        @for (l of legend; track l.cls) { <li><span class="swatch" [class]="l.cls" aria-hidden="true"></span>{{ l.label }}</li> }
        @if (tasks()) { <li><span class="swatch is-task" aria-hidden="true"></span>Tâche</li> }
        <li><mat-icon svgIcon="warning" class="warn" />chevauche autre chose</li>
        <li><span class="swatch is-sore" aria-hidden="true"></span>jour de gêne</li>
        <li class="hint">Clique sur un horaire vide pour ajouter, ou tire sur la durée voulue.</li>
      </ul>
    }
  `,
  styles: [`
    .goals { display: grid; grid-template-columns: repeat(auto-fill, minmax(190px, 1fr)); gap: 8px; margin-bottom: 12px; }
    .goal { display: flex; flex-direction: column; gap: 4px; padding: 10px 12px; border-radius: 12px; background: var(--mat-sys-surface-container-low);
      border: 1px solid var(--mat-sys-outline-variant); }
    .label { font: var(--mat-sys-label-medium); color: var(--mat-sys-on-surface-variant); }
    .value { font: var(--mat-sys-title-medium); }
    .sub { font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .is-missing { color: var(--mat-sys-tertiary); }
    .bar { display: flex; height: 6px; border-radius: 3px; overflow: hidden; background: var(--mat-sys-surface-container-highest); }
    .bar .done { background: var(--mat-sys-primary); }
    .bar .plan { background: color-mix(in srgb, var(--mat-sys-primary) 35%, transparent); }
    .line { display: flex; flex-wrap: wrap; gap: 4px 12px; margin-bottom: 8px; font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .line b { color: var(--mat-sys-on-surface); }
    .legend { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 16px; margin: 0 0 8px; padding: 0; list-style: none;
      font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .legend li { display: inline-flex; align-items: center; gap: 6px; }
    .hint { margin-left: auto; }
    .warn { width: 16px; height: 16px; color: var(--mat-sys-error); }
    /* The same colours as the blocks of the calendar. */
    .swatch { display: inline-block; width: 16px; height: 12px; box-sizing: border-box; border-radius: 3px; }
    .is-meal { background: var(--mat-sys-secondary-container); border-left: 3px solid var(--mat-sys-secondary); }
    .is-task { background: var(--mat-sys-surface-container-lowest); border: 1px solid var(--mat-sys-outline); }
    .is-planned { background: var(--mat-sys-surface-container-lowest); border: 1px solid var(--mat-sys-primary); border-left-width: 3px; }
    .is-done { background: var(--mat-sys-primary); }
    .is-tovalidate { background: var(--mat-sys-surface-container-lowest); border: 2px solid var(--mat-sys-tertiary); }
    .is-pending { background: var(--mat-sys-tertiary-container); border: 1px dashed var(--mat-sys-tertiary); }
    .is-notdone { background: var(--mat-sys-surface-container-high); border: 1px solid var(--mat-sys-outline-variant); }
    .is-sore { background: color-mix(in srgb, var(--mat-sys-error) 18%, transparent); }
  `],
})
export class WeekSportStripComponent {
  readonly goals = input.required<GoalLine[]>()
  readonly toValidate = input.required<number>()
  readonly phone = input.required<boolean>()
  readonly tasks = input(false)
  readonly legend = [
    { cls: 'is-planned', label: 'Prévue' }, { cls: 'is-done', label: 'Faite (Garmin, passage ou à la main)' }, { cls: 'is-tovalidate', label: 'À valider' },
    { cls: 'is-notdone', label: 'Pas faite' }, { cls: 'is-pending', label: 'Proposée par Claude' }, { cls: 'is-meal', label: 'Repas' },
  ]
}
