import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { ScreenApiService } from './screen-api.service'
import type { ScreenTitleDto } from './screen.models'
import { parseTmdbId } from './screen-rules'

export interface RatingsDialogData { title: ScreenTitleDto }
export interface RatingsDialogResult { title: ScreenTitleDto, message: string }

/**
 * Public ratings of a title (ADR 0027): asks the rating sites again, or fixes a wrong match with the address (or the id)
 * of the right page on TMDB.
 */
@Component({
  selector: 'app-ratings-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-editor-frame heading="Notes du public" formId="ratings-form" saveLabel="Mettre à jour" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="ratings-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-help">LifeOS cherche « {{ data.title.title }} » sur TMDB avec son année et son type, puis demande à OMDb les notes IMDb,
          Rotten Tomatoes et Metacritic. Les notes se mettent à jour toutes seules chaque mois.</p>
        <mat-form-field appearance="outline">
          <mat-label>Bonne page TMDB (si ce n’est pas le bon titre)</mat-label>
          <input matInput name="tmdb" [(ngModel)]="draft.tmdb" placeholder="https://www.themoviedb.org/movie/976893" autocomplete="off" />
          <mat-hint>Laisse vide pour simplement redemander les notes.</mat-hint>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
})
export class RatingsDialogComponent {
  private readonly api = inject(ScreenApiService)
  private readonly ref = inject<MatDialogRef<RatingsDialogComponent, RatingsDialogResult>>(MatDialogRef)
  readonly data = inject<RatingsDialogData>(MAT_DIALOG_DATA)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly draft = { tmdb: '' }
  private readonly initial = formSnapshot(this.draft)

  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  async save(): Promise<void> {
    if (this.busy()) return
    const text = this.draft.tmdb.trim()
    const tmdbId = text ? parseTmdbId(text) : null
    if (text && tmdbId === null) { this.error.set('Colle l’adresse d’une page themoviedb.org/movie/… ou /tv/…, ou son numéro.'); return }
    this.busy.set(true); this.error.set('')
    try {
      const title = await firstValueFrom(this.api.refreshRatings(this.data.title.id, tmdbId))
      this.ref.close({ title, message: tmdbId ? 'Correspondance corrigée, notes mises à jour' : 'Notes mises à jour' })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }
}
