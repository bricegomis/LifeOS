import { Component, inject, OnInit, signal } from '@angular/core'
import { ActivatedRoute } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { SportStandingActivityComponent } from './sport-standing-activity.component'
import { SportStandingChallengesComponent } from './sport-standing-challenges.component'
import { SportStandingRunningComponent } from './sport-standing-running.component'
import { SportsApiService } from './sports-api.service'
import type { SportStandingDto } from './sports.models'

type View = 'running' | 'activity' | 'challenges'

/** « Où j'en suis » (ADR 0044): running without stopping, distances and stops; every sport by week; the challenges' weekly levels. */
@Component({
  selector: 'app-sport-standing-page',
  standalone: true,
  imports: [SkeletonComponent, SportStandingRunningComponent, SportStandingActivityComponent, SportStandingChallengesComponent],
  template: `
    <div class="lo-page is-narrow">
      <header class="lo-page-head"><h1 class="lo-bar-title">Où j’en suis</h1></header>
      <div class="lo-chips" role="group" aria-label="Vue">
        @for (item of views; track item.id) {
          <button type="button" class="lo-filter-chip" [class.is-on]="view() === item.id" [attr.aria-pressed]="view() === item.id" (click)="view.set(item.id)">{{ item.label }}</button>
        }
      </div>
      @if (view() === 'challenges') { <app-sport-standing-challenges /> } @else {
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (loading()) { <app-skeleton variant="page" /> } @else {
        @if (standing(); as s) {
          @if (view() === 'running') { <app-sport-standing-running [standing]="s" (changed)="load()" /> }
          @else { <app-sport-standing-activity [standing]="s" /> }
        }
      }
      }
    </div>
  `,
})
export class SportStandingPageComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  readonly views: { id: View, label: string }[] = [{ id: 'running', label: 'Course' }, { id: 'activity', label: 'Tous les sports' },
    { id: 'challenges', label: 'Défis de la semaine' }]
  readonly view = signal<View>(inject(ActivatedRoute).snapshot.queryParamMap.get('vue') === 'defis' ? 'challenges' : 'running')
  readonly standing = signal<SportStandingDto | null>(null)
  readonly loading = signal(true)
  readonly error = signal('')

  async ngOnInit(): Promise<void> { await this.load() }

  async load(): Promise<void> {
    try { this.standing.set(await firstValueFrom(this.api.standing())); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loading.set(false) }
  }
}
