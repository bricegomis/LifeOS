import { Component, inject, input } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { CheckRowComponent } from '@/app/shared/ui/check-row.component'
import { DayCardComponent } from './day-card.component'
import type { TodayItem } from './today-items'
import { TodayStore } from './today.store'

/** « À rattraper » (the sport sessions to validate, ADR 0036, then what is late) or « À faire »: todos and household routines, ticked here. */
@Component({
  selector: 'app-tasks-card',
  standalone: true,
  imports: [CheckRowComponent, DayCardComponent, MatButtonModule],
  template: `
    <app-day-card [heading]="late() ? 'À rattraper' : 'À faire'" [link]="late() ? undefined : '/tasks'" [warm]="late()">
      <div class="rows">
        @if (late()) {
          @for (item of store.cards().validate; track item.key) {
            <div class="ask" role="group" [attr.aria-label]="item.title + ' ' + item.day">
              <span class="text"><span>{{ item.title }} {{ item.day }}, c’est fait ?</span><span class="sub">{{ item.sub }}</span></span>
              <span class="answers">
                <button mat-stroked-button type="button" [disabled]="store.pending().has(item.key)" (click)="store.notDone(item)">Non</button>
                <button mat-flat-button type="button" class="tonal" [disabled]="store.pending().has(item.key)" (click)="store.check(item)">Oui</button>
              </span>
            </div>
          }
        }
        @for (item of items(); track item.key) {
          <app-check-row [title]="item.title" [sub]="item.sub" [late]="late()" [link]="item.link" [tone]="null" [panel]="store.panelOf(item)"
            [busy]="store.pending().has(item.key)" [holdable]="true" [holdLabel]="item.kind === 'todo' ? 'Reporter' : 'Sauter cette fois'"
            holdIcon="more_horiz" (hold)="store.more(item)" (check)="store.check(item)" />
        } @empty {
          @if (!late()) { <p class="empty">Plus rien à faire ici.</p> }
        }
      </div>
    </app-day-card>
  `,
  styles: [`
    .rows { padding: 4px 0; }
    .rows app-check-row { min-height: 60px; border-top: 0; }
    .ask { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; min-height: 60px; padding: 8px 12px 8px 16px; }
    .text { display: flex; min-width: 0; flex: 1 1 150px; flex-direction: column; gap: 1px; font: var(--mat-sys-body-large); }
    .sub { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-medium); }
    .answers { display: flex; gap: 8px; }
    .tonal { --mat-button-filled-container-color: var(--mat-sys-secondary-container); --mat-button-filled-label-text-color: var(--mat-sys-on-secondary-container); }
    .empty { margin: 0; padding: 16px; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-large); }
  `],
})
export class TasksCardComponent {
  readonly store = inject(TodayStore)
  readonly late = input(false)
  readonly items = (): TodayItem[] => this.late() ? this.store.cards().late : this.store.cards().todo
}
