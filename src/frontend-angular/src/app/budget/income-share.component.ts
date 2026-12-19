import { afterNextRender, Component, DestroyRef, ElementRef, inject, input, signal } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'
import { euro } from './budget-rules'
import { blockShowsShare, incomeShare, OTHER_POSTES, slotBackground, slotInk, UNCLASSIFIED, type ShareBar, type ShareBlock } from './income-share'

/**
 * The postes on the income (ADR 0020): one bar per figure (planned, real) on a common scale, a black mark where the
 * planned income ends and a red bracket for what goes past it, then the legend of the parts.
 */
@Component({
  selector: 'app-income-share',
  standalone: true,
  imports: [MatIconModule],
  template: `
    @for (b of bars(); track b.label) {
      <div class="figure">
        <div class="head"><strong>{{ b.label }}</strong><span class="lo-muted">{{ amount(b.total) }} · {{ share(b.total) }} du revenu</span></div>
        <div class="plot" role="img" [attr.aria-label]="aria(b)">
          <span class="mark-label" [class.is-start]="b.incomePercent < 30" [style.left.%]="b.incomePercent" aria-hidden="true">Revenu prévu {{ amount(income()) }}</span>
          <div class="blocks">
            @for (k of b.blocks; track k.name) {
              <span class="block" [style.width]="'calc(' + k.widthPercent + '% - 2px)'" [style.background]="background(k)" [style.color]="ink(k)"
                [attr.title]="title(k)">{{ blockShowsShare(k, b, width()) ? share(k.value) : '' }}</span>
            }
          </div>
          <span class="mark" [style.left.%]="b.incomePercent" aria-hidden="true"></span>
          @if (b.over >= 0.5) {
            <span class="bracket" [style.left.%]="b.incomePercent" [style.width]="'calc(' + b.overPercent + '% - 2px)'" aria-hidden="true"></span>
            <span class="past"><mat-icon svgIcon="warning" />Dépasse le revenu de {{ amount(b.over) }}</span>
          } @else {
            <span class="left">Reste {{ amount(-b.over) }} sur le revenu</span>
          }
        </div>
      </div>
    }
    <ul class="legend">
      @for (k of legend(); track k.name) {
        <li><span class="swatch" [style.background]="background(k)" aria-hidden="true"></span>{{ k.members.length ? k.name + ' : ' + k.members.join(', ') : k.name }}</li>
      }
    </ul>
  `,
  styles: [`
    :host { display: flex; flex-direction: column; gap: 12px; }
    .figure { display: flex; flex-direction: column; gap: 2px; }
    .head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 4px 12px; font: var(--mat-sys-body-medium); }
    .plot { position: relative; height: 88px; }
    .blocks { position: absolute; top: 24px; right: 0; left: 0; display: flex; }
    .block {
      display: flex; overflow: hidden; height: 28px; flex: 0 0 auto; box-sizing: border-box; align-items: center; margin-right: 2px;
      padding-left: 6px; border-radius: 4px; font: var(--mat-sys-label-medium); font-weight: 600; white-space: nowrap;
    }
    .mark { position: absolute; top: 18px; width: 2px; height: 42px; margin-left: -1px; background: var(--mat-sys-on-surface); }
    .mark-label {
      position: absolute; top: 0; padding-right: 6px; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-medium);
      white-space: nowrap; transform: translateX(-100%);
    }
    .mark-label.is-start { padding: 0 0 0 6px; transform: none; }
    .bracket { position: absolute; top: 56px; height: 8px; box-sizing: border-box; border: 2px solid var(--mat-sys-error); border-top: 0; }
    .past, .left { position: absolute; top: 64px; right: 0; display: inline-flex; align-items: center; gap: 4px; font: var(--mat-sys-label-large); white-space: nowrap; }
    .past { color: var(--mat-sys-error); }
    .past mat-icon { width: 18px; height: 18px; }
    .left { color: var(--mat-sys-on-surface-variant); }
    .legend { display: flex; flex-wrap: wrap; gap: 6px 16px; margin: 0; padding: 0; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-large); list-style: none; }
    .legend li { display: inline-flex; align-items: center; gap: 6px; }
    .swatch { width: 12px; height: 12px; flex: 0 0 12px; border-radius: 3px; }
  `],
})
export class IncomeShareComponent {
  readonly bars = input.required<ShareBar[]>()
  readonly income = input.required<number>()
  readonly width = signal(600)
  readonly blockShowsShare = blockShowsShare

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement
    const destroyRef = inject(DestroyRef)
    afterNextRender(() => {
      this.width.set(host.clientWidth)
      const observer = new ResizeObserver(() => this.width.set(host.clientWidth))
      observer.observe(host)
      destroyRef.onDestroy(() => observer.disconnect())
    })
  }

  /** Every part once, in the bars' order: the real bar may add « Non classées ». */
  legend(): ShareBlock[] {
    const seen = new Map<string, ShareBlock>()
    for (const b of this.bars()) for (const k of b.blocks) if (!seen.has(k.name)) seen.set(k.name, k)
    const order = (k: ShareBlock) => k.name === UNCLASSIFIED ? 2 : k.name === OTHER_POSTES ? 1 : 0
    return [...seen.values()].sort((a, b) => order(a) - order(b))
  }

  amount(value: number): string { return euro(Math.round(value)) }
  share(value: number): string { return incomeShare(value, this.income()) }
  background(k: ShareBlock): string { return slotBackground(k.slot) }
  ink(k: ShareBlock): string { return slotInk(k.slot) }
  title(k: ShareBlock): string {
    return `${k.name} : ${this.amount(k.value)} · ${this.share(k.value)} du revenu${k.members.length ? ' (' + k.members.join(', ') + ')' : ''}`
  }
  aria(b: ShareBar): string {
    const parts = b.blocks.map(k => `${k.name} ${this.amount(k.value)}, ${this.share(k.value)}`).join(' ; ')
    const end = b.over >= 0.5 ? `dépasse le revenu de ${this.amount(b.over)}` : `reste ${this.amount(-b.over)}`
    return `${b.label} : ${this.amount(b.total)}, ${this.share(b.total)} du revenu prévu, ${end}. ${parts}.`
  }
}
