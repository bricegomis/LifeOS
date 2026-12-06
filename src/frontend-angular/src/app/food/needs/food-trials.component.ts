import { Component, computed, effect, inject, input, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { formatDate } from '../shared/format'
import { NeedsApiService } from './needs-api.service'
import type { FoodTrialDto } from './needs.models'
import { trialsByProfile, verdictOf } from './needs-rules'

/** The reintroduction trials made with one food (ADR 0030), every profile and need, on the food page; nothing when there is none. */
@Component({
  selector: 'app-food-trials',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink],
  template: `
    @if (trials().length) {
      <section class="lo-panel" aria-labelledby="trials-title">
        <div class="lo-panel-head">
          <div class="lo-page-title"><h2 id="trials-title">Essais de réintroduction</h2>
            @for (line of summary(); track line) { <p class="lo-muted">{{ line }}</p> }</div>
          <a mat-button routerLink="/needs"><mat-icon svgIcon="checklist" />Voir les besoins</a>
        </div>
        <ul class="trials" aria-label="Essais avec cet aliment">
          @for (t of trials(); track t.id) {
            <li>
              <mat-icon [svgIcon]="verdict(t.verdict).icon" [class]="'v-' + t.verdict" />
              <span class="entry">
                <span><strong>{{ verdict(t.verdict).label }}</strong>{{ [t.what, t.portion].filter(x => x).length ? ' · ' + [t.what, t.portion].filter(x => x).join(' · ') : '' }}</span>
                <span class="lo-muted">{{ t.profileName }} · {{ t.ruleSubject }}{{ t.note ? ' — ' + t.note : '' }}</span>
              </span>
              <span class="lo-muted when">{{ date(t.date) }}</span>
            </li>
          }
        </ul>
      </section>
    }
  `,
  styles: [`
    .trials { display: flex; margin: 0; padding: 0; flex-direction: column; list-style: none; }
    .trials li { display: flex; align-items: center; gap: 10px; padding: 8px 0; }
    .trials li + li { border-top: 1px solid var(--mat-sys-outline-variant); }
    .entry { display: flex; flex: 1 1 auto; min-width: 0; flex-direction: column; font: var(--mat-sys-body-medium); }
    .when { flex: 0 0 auto; font: var(--mat-sys-body-small); }
    .v-good { color: var(--mat-sys-primary); }
    .v-mild { color: var(--mat-sys-tertiary); }
    .v-bad { color: var(--mat-sys-error); }
  `],
})
export class FoodTrialsComponent {
  private readonly api = inject(NeedsApiService)
  readonly foodId = input.required<string>()
  readonly trials = signal<FoodTrialDto[]>([])
  readonly summary = computed(() => trialsByProfile(this.trials()))
  readonly date = formatDate
  readonly verdict = verdictOf

  constructor() {
    effect(() => {
      const id = this.foodId()
      // A food without trials, or a failing read, simply shows no section: the trials are secondary on this page.
      firstValueFrom(this.api.trialsOfFood(id)).then(trials => this.trials.set(trials), () => this.trials.set([]))
    })
  }
}
