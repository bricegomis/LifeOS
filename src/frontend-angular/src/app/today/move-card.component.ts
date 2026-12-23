import { Component, inject } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { RouterLink } from '@angular/router'
import { DayCardComponent } from './day-card.component'
import { ProgressRingComponent } from './progress-ring.component'
import type { TodayItem } from './today-items'
import { TodayStore } from './today.store'

/** « Bouger »: today's planned sessions (ADR 0036), the sport routines to start, then one ring per daily challenge. */
@Component({
  selector: 'app-move-card',
  standalone: true,
  imports: [DayCardComponent, MatButtonModule, ProgressRingComponent, RouterLink],
  template: `
    <app-day-card heading="Bouger" link="/sports">
      <div class="body">
        @for (item of store.cards().sessions; track item.key) {
          <div class="line">
            <a class="text" [routerLink]="item.link"><span>{{ item.title }}</span><span class="sub">{{ item.sub }}</span></a>
            <button mat-flat-button type="button" class="tonal" [disabled]="store.pending().has(item.key)" (click)="store.check(item)"
              [attr.aria-label]="'Marquer « ' + item.title + ' » faite'">Faite</button>
          </div>
        }
        @for (item of store.cards().sportRoutines; track item.key) {
          <div class="line">
            <a class="text" [routerLink]="item.link"><span>{{ item.title }}</span><span class="sub">{{ item.sub }}</span></a>
            <a mat-flat-button [routerLink]="item.link + '/run'"
              [attr.aria-label]="(item.inProgress ? 'Continuer' : 'Démarrer') + ' la routine « ' + item.title + ' »'">{{ item.inProgress ? 'Continuer' : 'Démarrer' }}</a>
          </div>
        }
        @if (store.cards().challenges; as challenges) {
          @if (challenges.length) {
            <div class="challenges">
              @for (item of challenges; track item.key) {
                <div class="challenge">
                  <button type="button" class="ring" [disabled]="store.pending().has(item.key)" (click)="store.addSet(item)" title="Autre quantité"
                    [attr.aria-label]="item.title + ' : ' + amount(item) + '. Autre quantité'">
                    <app-progress-ring [percent]="item.percent ?? 0"><span class="total"><strong>{{ item.total }}</strong>{{ item.unit === 'minutes' ? ' min' : '' }}</span><span class="goal">sur {{ item.target }}</span></app-progress-ring>
                  </button>
                  <span class="name">{{ item.title }}</span>
                  <button mat-flat-button type="button" class="tonal add" [disabled]="store.pending().has(item.key)" (click)="store.quickSet(item)"
                    [attr.aria-label]="'Ajouter ' + store.quickAmount(item) + ' au défi « ' + item.title + ' »'">+{{ store.quickAmount(item) }}</button>
                </div>
              }
            </div>
          }
        }
      </div>
    </app-day-card>
  `,
  styles: [`
    .body { display: flex; flex-direction: column; gap: 14px; padding: 14px 12px; }
    .line { display: flex; align-items: center; gap: 10px; padding-left: 4px; }
    .text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; gap: 1px; color: inherit; font: var(--mat-sys-body-large); }
    .sub { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-medium); }
    .line > :last-child { flex: 0 0 auto; }
    .tonal { --mat-button-filled-container-color: var(--mat-sys-secondary-container); --mat-button-filled-label-text-color: var(--mat-sys-on-secondary-container); }
    .challenges { display: grid; grid-template-columns: repeat(auto-fit, minmax(92px, 1fr)); gap: 14px 8px; }
    .challenge { display: flex; min-width: 0; flex-direction: column; align-items: center; gap: 8px; }
    .ring { padding: 0; border: 0; border-radius: 50%; background: transparent; color: inherit; }
    .ring:hover { background: color-mix(in srgb, var(--mat-sys-on-surface) 6%, transparent); }
    .ring app-progress-ring { width: 80px; height: 80px; }
    .ring strong { font-size: 20px; font-weight: 700; }
    .total { font-size: 12px; white-space: nowrap; }
    .goal { color: var(--mat-sys-on-surface-variant); font-size: 12px; }
    .name { max-width: 100%; font: var(--mat-sys-title-small); font-size: 15px; text-align: center; overflow-wrap: anywhere; }
    .add { width: 100%; max-width: 104px; margin-top: auto; }
  `],
})
export class MoveCardComponent {
  readonly store = inject(TodayStore)
  amount(item: TodayItem): string { return `${item.total} sur ${item.target}${item.unit === 'minutes' ? ' minutes' : ''}` }
}
