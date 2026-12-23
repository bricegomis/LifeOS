import { Component, computed, input } from '@angular/core'

const RADIUS = 34
const LENGTH = 2 * Math.PI * RADIUS

/** A progress drawn as a ring (the day, a challenge); what it says is written by its parent, inside or beside it. */
@Component({
  selector: 'app-progress-ring',
  standalone: true,
  template: `
    <svg viewBox="0 0 80 80" aria-hidden="true">
      <circle class="track" cx="40" cy="40" [attr.r]="radius" [attr.stroke-width]="stroke()" />
      @if (percent() > 0) {
        <circle class="value" cx="40" cy="40" [attr.r]="radius" [attr.stroke-width]="stroke()" [attr.stroke-dasharray]="dash()" transform="rotate(-90 40 40)" />
      }
    </svg>
    <span class="inside"><ng-content /></span>
  `,
  styles: [`
    :host { position: relative; display: block; flex: 0 0 auto; }
    svg { display: block; width: 100%; height: 100%; }
    circle { fill: none; }
    .track { stroke: var(--mat-sys-surface-container-highest); }
    .value { stroke: var(--mat-sys-primary); stroke-linecap: round; transition: stroke-dasharray .3s ease; }
    .inside { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; line-height: 1.1; }
    @media (prefers-reduced-motion: reduce) { .value { transition: none; } }
  `],
})
export class ProgressRingComponent {
  readonly percent = input.required<number>()
  readonly stroke = input(7)
  readonly radius = RADIUS
  readonly dash = computed(() => `${Math.min(100, this.percent()) / 100 * LENGTH} ${LENGTH}`)
}
