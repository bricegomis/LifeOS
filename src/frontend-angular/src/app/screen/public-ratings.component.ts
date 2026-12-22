import { Component, computed, inject, model } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { firstValueFrom } from 'rxjs'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { RatingsDialogComponent, type RatingsDialogData, type RatingsDialogResult } from './ratings-dialog.component'
import type { ScreenTitleDto } from './screen.models'
import { publicRatingBadges, publicRatingsStatus } from './screen-rules'

/** What the rating sites say of a title (ADR 0027): one badge per site, and the window to refresh them or correct the match. */
@Component({
  selector: 'app-public-ratings',
  standalone: true,
  imports: [MatButtonModule, MatIconModule],
  template: `
    <div class="public" aria-label="Notes du public">
      <span class="public-head">
        <span class="lo-muted">Notes du public</span>
        <button mat-icon-button type="button" class="public-edit" (click)="openRatings()"
          aria-label="Mettre à jour les notes du public ou corriger le titre trouvé" title="Mettre à jour ou corriger">
          <mat-icon svgIcon="sync" /></button>
      </span>
      @if (badges().length) {
        <span class="badges">
          @for (b of badges(); track b.site) {
            @if (b.url) {
              <a class="badge" [href]="b.url" target="_blank" rel="noopener" [attr.aria-label]="b.label + ' (ouvre le site)'" [title]="b.label">
                <span class="badge-site">{{ b.site }}</span><span class="badge-value">{{ b.value }}</span></a>
            } @else {
              <span class="badge" [attr.aria-label]="b.label" [title]="b.label">
                <span class="badge-site">{{ b.site }}</span><span class="badge-value">{{ b.value }}</span></span>
            }
          }
        </span>
      } @else {
        <span class="lo-help">{{ ratingsStatus() }}</span>
      }
    </div>
  `,
  styles: [`
    :host { display: block; }
    .public { display: flex; flex-direction: column; gap: 4px; }
    .public-head { display: flex; align-items: center; justify-content: space-between; gap: 4px; font: var(--mat-sys-label-large); }
    .public-edit { color: var(--mat-sys-on-surface-variant); }
    .badges { display: flex; flex-wrap: wrap; gap: 6px; }
    .badge {
      display: inline-flex; flex-direction: column; min-width: 64px; padding: 6px 10px; border: 1px solid var(--mat-sys-outline-variant);
      border-radius: 12px; background: var(--mat-sys-surface-container); color: var(--mat-sys-on-surface); text-decoration: none;
    }
    a.badge:hover { background: var(--mat-sys-surface-container-high); }
    a.badge:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .badge-site { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-small); }
    .badge-value { font: var(--mat-sys-title-medium); font-weight: 700; }
  `],
})
export class PublicRatingsComponent {
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  readonly title = model.required<ScreenTitleDto>()
  readonly badges = computed(() => publicRatingBadges(this.title().publicRatings, this.title().kind))
  readonly ratingsStatus = computed(() => publicRatingsStatus(this.title().publicRatings))

  async openRatings(): Promise<void> {
    const result = await firstValueFrom(openEditor<RatingsDialogComponent, RatingsDialogData, RatingsDialogResult>(this.dialog, RatingsDialogComponent,
      { title: this.title() }).afterClosed())
    if (!result) return
    this.title.set(result.title)
    this.snack.open(result.message, undefined, { duration: 4000 })
  }
}
