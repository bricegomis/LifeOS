import { Component, inject } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { DayCardComponent } from './day-card.component'
import type { SupplementGroup } from './today-items'
import { TodayStore } from './today.store'

/** « Compléments »: one pill each, ticked by a tap, with « Tout cocher » for what is due now and for each later moment. */
@Component({
  selector: 'app-supplements-card',
  standalone: true,
  imports: [DayCardComponent, MatButtonModule, MatIconModule],
  template: `
    <app-day-card heading="Compléments" link="/health/supplements">
      <div class="body">
        @for (group of store.cards().supplements; track group.label) {
          <div class="group" role="group" [attr.aria-label]="group.label">
            <div class="head"><span>{{ group.label }}</span>
              @if (group.items.length > 1) {
                <button mat-button type="button" [disabled]="busy(group)" (click)="store.takeAll(group.items, !all(group))">{{ all(group) ? 'Tout décocher' : 'Tout cocher' }}</button>
              }
            </div>
            <div class="pills">
              @for (item of group.items; track item.key) {
                <button type="button" class="pill" [class.is-on]="item.done" [attr.aria-pressed]="item.done" [disabled]="store.pending().has(item.key)"
                  (click)="item.done ? store.uncheck(item) : store.check(item)">
                  <mat-icon [svgIcon]="item.done ? 'check_circle' : 'radio_button_unchecked'" />{{ item.title }}<span class="dose">{{ item.sub }}</span></button>
              }
            </div>
          </div>
        }
      </div>
    </app-day-card>
  `,
  styles: [`
    .body { display: flex; flex-direction: column; gap: 10px; padding: 8px 14px 16px; }
    .group { display: flex; flex-direction: column; gap: 4px; }
    .head { display: flex; min-height: 44px; align-items: center; justify-content: space-between; color: var(--mat-sys-on-surface-variant); }
    .pills { display: flex; flex-wrap: wrap; gap: 8px; }
    .pill {
      display: inline-flex; max-width: 100%; min-height: 44px; align-items: center; gap: 6px; padding: 4px 14px 4px 10px; border: 1px solid var(--mat-sys-outline-variant);
      border-radius: 22px; background: transparent; color: var(--mat-sys-on-surface); text-align: left;
    }
    .pill:hover { background: color-mix(in srgb, var(--mat-sys-on-surface) 6%, transparent); }
    .pill.is-on { border-color: var(--mat-sys-secondary-container); background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .pill mat-icon { width: 20px; height: 20px; flex: 0 0 auto; color: var(--mat-sys-primary); }
    .dose { flex: 0 0 auto; color: var(--mat-sys-on-surface-variant); font-size: 14px; }
    .is-on .dose { color: inherit; }
  `],
})
export class SupplementsCardComponent {
  readonly store = inject(TodayStore)
  all(group: SupplementGroup): boolean { return group.items.every(item => item.done) }
  busy(group: SupplementGroup): boolean { return group.items.some(item => this.store.pending().has(item.key)) }
}
