import { Component, input, output } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { ratingLabel, type ProfileRating, type RatedItem } from './library-rules'
import { RatingStarsComponent } from './rating-stars.component'

/**
 * « Notes du foyer » on the sheet of a library item (ADR 0041): the mean, then a line per profile with ten stars (the same
 * star again removes the rating) and its comment; 0 and the comment are set in `app-rating-dialog`.
 */
@Component({
  selector: 'app-profile-ratings',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RatingStarsComponent],
  template: `
    <section class="lo-section" aria-labelledby="profile-ratings">
      <div class="lo-section-head">
        <h2 id="profile-ratings">Notes du foyer</h2>
        @if (item().mean !== null) {
          <span class="mean">Moyenne <strong>{{ ratingLabel(item().mean) }}</strong>/10
            @if (item().lovedByAll) { <span class="lo-tag is-ok loved"><mat-icon svgIcon="favorite" />Aimé de tous</span> }</span>
        }
      </div>
      @if (closed(); as why) {
        <p class="lo-help">{{ why }}</p>
      } @else {
        <div class="lo-list">
          @for (r of item().ratings; track r.memberProfileId) {
            <div class="rate-row">
              <span class="rate-who">
                <span class="rate-name">{{ r.profileName }}</span>
                @if (r.comment) {
                  <button mat-button type="button" class="rate-comment" (click)="comment.emit(r)"
                    [attr.aria-label]="'Commentaire de ' + r.profileName + ' : ' + r.comment + '. Modifier'">
                    <span class="comment-text">« {{ r.comment }} »</span></button>
                } @else {
                  <button mat-button type="button" class="rate-comment" (click)="comment.emit(r)"
                    [attr.aria-label]="'Commentaire et note de ' + r.profileName">
                    <mat-icon svgIcon="rate_review" />{{ r.rating === 0 ? 'Noté 0 · commenter' : 'Commenter, noter 0' }}</button>
                }
              </span>
              <app-rating-stars [value]="r.rating" [disabled]="pending() === r.memberProfileId" (rate)="rate.emit({ rating: r, value: $event })" />
            </div>
          }
        </div>
      }
    </section>
  `,
  styles: [`
    :host { display: block; }
    .mean { display: inline-flex; flex-wrap: wrap; align-items: center; gap: 8px; color: var(--mat-sys-on-surface-variant); }
    .mean strong { color: var(--mat-sys-on-surface); font: var(--mat-sys-title-medium); font-weight: 700; }
    .loved { display: inline-flex; align-items: center; }
    .loved mat-icon { width: 16px; height: 16px; margin-right: 4px; }
    .rate-row { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 12px; padding: 8px 12px 8px 16px; }
    .rate-row + .rate-row { border-top: 1px solid var(--mat-sys-outline-variant); }
    .rate-who { display: flex; min-width: 0; flex: 1 1 140px; flex-direction: column; align-items: flex-start; }
    .rate-name { font: var(--mat-sys-title-small); }
    .rate-comment { max-width: 100%; height: auto; min-height: 32px; margin-left: -12px; color: var(--mat-sys-on-surface-variant); text-align: left; }
    .comment-text { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; font-style: italic; white-space: normal; }
    @media (max-width: 760px) { .rate-row { padding-left: 12px; } }
  `],
})
export class ProfileRatingsComponent {
  readonly item = input.required<RatedItem>()
  /** Why nobody can rate the item now (a suggestion to accept first); empty = open. */
  readonly closed = input('')
  /** The profile whose rating is being saved. */
  readonly pending = input<string | null>(null)
  /** A star was picked, or removed (null). */
  readonly rate = output<{ rating: ProfileRating, value: number | null }>()
  /** The comment or the 0 is asked for. */
  readonly comment = output<ProfileRating>()
  readonly ratingLabel = ratingLabel
}
