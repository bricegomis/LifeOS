import { Component, computed, input, output } from '@angular/core'
import { CheckRowComponent } from '@/app/shared/ui/check-row.component'
import { HealthImageComponent } from './health-image.component'
import { doseLabel, euro, momentLabel, statusLabel } from './supplement-rules'
import type { SupplementDto } from './health.models'

/**
 * A supplement as a row (ADR 0018, ADR 0023). On the today page, the check ticks it as taken today; in the
 * list, the monthly cost shows on the right.
 */
@Component({
  selector: 'app-supplement-card',
  standalone: true,
  imports: [CheckRowComponent, HealthImageComponent],
  host: { class: 'lo-row-host' },
  template: `
    @let s = supplement();
    <app-check-row [hasLead]="s.hasImage" [title]="s.name" [sub]="meta()" [done]="tick() && s.takenToday" [checkable]="tick()" [indent]="false" [busy]="busy()"
      [link]="['/health/supplement', s.id]" [panel]="'supplement/' + s.id" tone="health" [checkLabel]="'Marquer « ' + s.name + ' » comme pris aujourd’hui'" (check)="taken.emit(s)">
      @if (s.hasImage) { <app-health-image rowLead [path]="'/health/supplements/' + s.id + '/image'" [name]="s.name" [version]="s.updatedAt" [size]="36" /> }
      @if (s.isStopped || !s.status.active || s.streak > 1) {
        <span rowTags class="lo-tags">
          @if (s.isStopped) { <span class="lo-tag">Arrêté</span> }
          @else if (!s.status.active) { <span class="lo-tag">{{ status() }}</span> }
          @if (s.streak > 1 && !s.isStopped) { <span class="lo-tag is-ok">Série {{ s.streak }} j</span> }
        </span>
      }
      @if (!tick()) {
        <span rowAction class="cost"><strong>{{ s.monthlyCost === null ? '—' : euro(s.monthlyCost) }}</strong><span class="lo-muted">par mois</span></span>
      }
    </app-check-row>
  `,
  styles: [`
    .lo-tags { margin-top: 2px; }
    .cost { display: flex; flex-direction: column; align-items: flex-end; padding-right: 8px; }
  `],
})
export class SupplementCardComponent {
  readonly supplement = input.required<SupplementDto>()
  /** Today page: a round button to tick it. */
  readonly tick = input(false)
  readonly busy = input(false)
  readonly taken = output<SupplementDto>()
  readonly euro = euro
  readonly status = computed(() => statusLabel(this.supplement()))
  readonly meta = computed(() => {
    const s = this.supplement()
    return `${doseLabel(s)} · ${momentLabel(s.moment)}${this.tick() ? '' : ' · ' + this.status()}`
  })
}
