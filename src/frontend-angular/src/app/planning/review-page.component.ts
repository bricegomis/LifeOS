import { Component, computed, inject, input, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSnackBar } from '@angular/material/snack-bar'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { DayService } from '@/app/core/navigation/day.service'
import { parisToday } from '@/app/core/paris-day'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { addDays, mondayOf, weekTitle } from './planner-rules'
import { PlanningApiService } from './planning-api.service'
import { PlanningTabsComponent } from './planning-tabs.component'
import type { ReviewDto } from './planning.models'
import { noteHint, reviewCards } from './review-rules'

const written = new Intl.DateTimeFormat('fr-FR', { timeZone: 'Europe/Paris', weekday: 'long', day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' })

/**
 * The week's review (ADR 0048): the figures of the week from the planner, Sport, Health and Tasks next to the week before,
 * Claude's comment and the account's own note. `?week=` opens on the week of that day.
 */
@Component({
  selector: 'app-review-page',
  standalone: true,
  imports: [MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, PlanningTabsComponent, SkeletonComponent],
  template: `
    <div class="lo-page is-wide">
      <app-planning-tabs />
      <header class="nav">
        <button mat-icon-button type="button" (click)="shift(-1)" aria-label="Semaine précédente"><mat-icon svgIcon="chevron_left" /></button>
        <div class="week"><h1>{{ title() }}</h1><span class="lo-muted">{{ current() ? 'En cours' : 'Semaine terminée' }}</span></div>
        <button mat-icon-button type="button" [disabled]="current()" (click)="shift(1)" aria-label="Semaine suivante"><mat-icon svgIcon="chevron_right" /></button>
      </header>

      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }

      @if (review(); as r) {
        <div class="layout">
          <section class="comment" aria-labelledby="comment-title">
            <h2 id="comment-title"><mat-icon svgIcon="star_shine" />Le mot de Claude</h2>
            @if (r.comment) {
              <p class="text">{{ r.comment }}</p>
              <span class="lo-muted">Écrit {{ writtenOn() }}</span>
            } @else {
              <p class="text">{{ r.current ? 'Claude écrira son commentaire dimanche matin.' : 'Pas de commentaire pour cette semaine.' }}</p>
            }
          </section>

          <div class="cards">
            @for (c of cards(); track c.id) {
              <section class="lo-panel card" [attr.aria-label]="c.title">
                <h2><mat-icon [svgIcon]="c.icon" />{{ c.title }}</h2>
                <p class="figure"><strong>{{ c.big }}</strong> <span class="lo-muted">{{ c.unit }}</span></p>
                @if (c.lines.length) {
                  <dl>@for (l of c.lines; track l.label) { <div><dt>{{ l.label }}</dt><dd>{{ l.value }}</dd></div> }</dl>
                }
                @if (c.note) { <span class="lo-muted">{{ c.note }}</span> }
              </section>
            }
          </div>

          <form class="lo-panel note" (submit)="save($event)">
            <h2>Mon ressenti</h2>
            <mat-form-field appearance="outline" subscriptSizing="dynamic">
              <mat-label>Ce qui a bien marché, ce qui a coincé</mat-label>
              <textarea matInput rows="4" maxlength="2000" [value]="draft()" (input)="draft.set($any($event.target).value)"></textarea>
            </mat-form-field>
            <div class="note-actions">
              <span class="lo-muted">{{ hint() }}</span>
              <button mat-flat-button type="submit" [disabled]="saving() || draft().trim() === r.note">Enregistrer</button>
            </div>
          </form>
        </div>
      } @else if (!error()) {
        <app-skeleton variant="page" />
      }
    </div>
  `,
  styles: `
    .nav { display: flex; align-items: center; gap: 4px; }
    .week { display: flex; min-width: 14ch; flex-direction: column; align-items: center; }
    .layout { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 380px); grid-template-areas: 'cards comment' 'cards note'; grid-template-rows: auto 1fr; align-items: start; gap: 16px; }
    .cards { grid-area: cards; display: grid; grid-template-columns: repeat(auto-fit, minmax(260px, 1fr)); align-items: start; gap: 16px; }
    .comment { grid-area: comment; display: flex; flex-direction: column; gap: 10px; padding: 20px; border-radius: 12px; background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); }
    .comment .lo-muted { color: inherit; font: var(--mat-sys-body-small); }
    .note { grid-area: note; }
    h2 { display: flex; align-items: center; gap: 8px; margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
    .text { margin: 0; white-space: pre-line; font: var(--mat-sys-body-large); }
    .figure { margin: 0; }
    .figure strong { font: var(--mat-sys-headline-medium); font-weight: 700; }
    dl { margin: 0; }
    dl div { display: flex; justify-content: space-between; gap: 12px; padding: 8px 0; border-top: 1px solid var(--mat-sys-outline-variant); }
    dt { margin: 0; }
    dd { margin: 0; text-align: right; font-weight: 600; }
    .note-actions { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px; }
    .note-actions span { flex: 1 1 180px; font: var(--mat-sys-body-small); }
    @media (max-width: 900px) {
      .layout { grid-template-columns: minmax(0, 1fr); grid-template-areas: 'comment' 'cards' 'note'; grid-template-rows: none; }
    }
  `,
})
export class ReviewPageComponent implements OnInit {
  private readonly api = inject(PlanningApiService)
  private readonly snackBar = inject(MatSnackBar)

  /** A day of the week to open on. */
  readonly week = input<string>()

  protected readonly monday = signal(mondayOf(parisToday()))
  protected readonly review = signal<ReviewDto | null>(null)
  protected readonly error = signal('')
  protected readonly draft = signal('')
  protected readonly saving = signal(false)

  protected readonly current = computed(() => this.monday() >= mondayOf(parisToday()))
  protected readonly title = computed(() => weekTitle(this.monday()))
  protected readonly cards = computed(() => (this.review() ? reviewCards(this.review()!) : []))
  protected readonly hint = computed(() => noteHint(this.current()))
  protected readonly writtenOn = computed(() => (this.review()?.commentedAt ? written.format(new Date(this.review()!.commentedAt!)) : ''))

  constructor() {
    inject(DayService).onReload(() => void this.load(true))
  }

  ngOnInit(): void {
    const day = this.week()
    if (day && /^\d{4}-\d{2}-\d{2}$/.test(day) && day <= parisToday()) this.monday.set(mondayOf(day))
    void this.load()
  }

  protected shift(weeks: number): void {
    this.monday.set(addDays(this.monday(), 7 * weeks))
    this.review.set(null)
    void this.load()
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault()
    const monday = this.monday()
    this.saving.set(true)
    try {
      const saved = await firstValueFrom(this.api.saveReviewNote(monday, this.draft()))
      if (monday === this.monday()) this.show(saved)
      this.snackBar.open('Ressenti enregistré', undefined, { duration: 3000 })
    } catch (error) {
      this.snackBar.open(apiErrorMessage(error), undefined, { duration: 5000 })
    } finally {
      this.saving.set(false)
    }
  }

  /** `keepDraft` for a silent reload: what is being typed stays. */
  private async load(keepDraft = false): Promise<void> {
    const monday = this.monday()
    this.error.set('')
    try {
      const review = await firstValueFrom(this.api.review(monday))
      if (monday !== this.monday()) return
      const typing = keepDraft && this.draft().trim() !== (this.review()?.note ?? '')
      if (typing) this.review.set(review)
      else this.show(review)
    } catch (error) {
      if (monday === this.monday()) this.error.set(apiErrorMessage(error))
    }
  }

  private show(review: ReviewDto): void {
    this.review.set(review)
    this.draft.set(review.note)
  }
}
