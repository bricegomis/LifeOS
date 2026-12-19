import { Component, computed, input } from '@angular/core'
import { slotBackground, type ShareSlot } from './income-share'

/** A poste's row gauge (ADR 0020): the full track is the planned income, the fill the amount, the tick the planned amount. */
@Component({
  selector: 'app-share-meter',
  standalone: true,
  template: `
    <span class="fill" [style.width.%]="fill()" [style.background]="background()"></span>
    @if (planned() !== null) { <span class="tick" [style.left.%]="tick()"></span> }
  `,
  styles: [`
    :host { position: relative; display: block; height: 10px; border-radius: 4px; background: var(--mat-sys-surface-container-highest); }
    .fill { position: absolute; top: 0; bottom: 0; left: 0; border-radius: 4px; }
    .tick { position: absolute; top: -3px; bottom: -3px; width: 2px; margin-left: -1px; background: var(--mat-sys-on-surface); }
  `],
  host: { 'aria-hidden': 'true' },
})
export class ShareMeterComponent {
  readonly value = input.required<number>()
  readonly income = input.required<number>()
  readonly planned = input<number | null>(null)
  readonly slot = input<ShareSlot | undefined>(undefined)
  readonly fill = computed(() => this.percent(this.value()))
  readonly tick = computed(() => this.percent(this.planned() ?? 0))
  readonly background = computed(() => slotBackground(this.slot()))

  private percent(value: number): number { return this.income() > 0 ? Math.max(0, Math.min(100, value / this.income() * 100)) : 0 }
}
