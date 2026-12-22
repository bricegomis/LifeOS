import { Component, DestroyRef, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { BookCoverComponent } from './book-cover.component'
import { ReadingApiService } from './reading-api.service'
import type { BookSeriesDetailDto, BookSeriesDto } from './reading.models'

/** `series` is null for a new one. */
export interface SeriesDialogData { series: BookSeriesDto | null }
/** `detail` is null when the series was deleted. */
export interface SeriesDialogResult { detail: BookSeriesDetailDto | null, message: string }

/**
 * Creates, edits or deletes a series (ADR 0022): its cover (without one, its first tome's shows), name and number of
 * tomes; deleting keeps its books, without series nor tome.
 */
@Component({
  selector: 'app-series-dialog',
  standalone: true,
  imports: [BookCoverComponent, EditorFrameComponent, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="series ? 'Modifier la série' : 'Ajouter une série'" formId="series-form" [saveLabel]="series ? 'Enregistrer' : 'Ajouter'"
      [busy]="busy()" [dirty]="dirty()" [error]="error()" [dangerLabel]="series ? 'Supprimer la série' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="series-form" class="lo-form" (ngSubmit)="save()">
        <div class="lo-field-group">
          <span class="lo-field-label">Jaquette</span>
          <div class="photo-row">
            <div class="photo">
              @if (preview(); as source) {
                <img [src]="source" alt="Nouvelle jaquette" />
              } @else if (series && series.hasImage && !removeCover()) {
                <app-book-cover [seriesId]="series.id" [hasImage]="true" [title]="series.name" [version]="series.updatedAt" [alt]="'Jaquette : ' + series.name" />
              } @else if (series?.coverBookId) {
                <app-book-cover [bookId]="series!.coverBookId!" [hasImage]="true" [title]="series!.name" alt="Couverture du premier tome" />
              } @else {
                <app-book-cover [title]="draft.name || 'Sans jaquette'" alt="Pas de jaquette" />
              }
              <label class="photo-edit" [attr.title]="hasCover() ? 'Changer la jaquette' : 'Ajouter une jaquette'">
                <mat-icon svgIcon="photo_camera" /><span class="sr-only">{{ hasCover() ? 'Changer la jaquette' : 'Ajouter une jaquette' }}</span>
                <input class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" (change)="pick($event)" />
              </label>
            </div>
            <div class="photo-side">
              <span class="lo-help">Facultative. Sans elle, la couverture du premier tome. Claude peut aussi la trouver pour toi.</span>
              @if (hasCover()) {
                <button mat-button type="button" class="photo-delete" (click)="dropCover()"><mat-icon svgIcon="delete" />Retirer la jaquette</button>
              }
            </div>
          </div>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Nom</mat-label>
          <input matInput name="name" required maxlength="200" placeholder="Ex. Dune" [(ngModel)]="draft.name" />
        </mat-form-field>
        <mat-form-field appearance="outline" subscriptSizing="dynamic" class="total">
          <mat-label>Nombre de tomes</mat-label>
          <input matInput type="number" name="total" min="1" max="999" [(ngModel)]="draft.total" />
          <mat-hint>Facultatif. Connu, il montre les tomes manquants.</mat-hint>
        </mat-form-field>
        @if (series) { <p class="lo-help">Supprimer la série garde ses livres dans la bibliothèque, sans série.</p> }
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .total { max-width: 240px; }
    .photo-row { display: flex; align-items: flex-end; gap: 16px; }
    .photo { position: relative; width: 96px; flex: 0 0 auto; }
    .photo img { display: block; width: 96px; aspect-ratio: 2 / 3; border-radius: 8px; object-fit: cover; }
    .photo-edit {
      position: absolute; right: -8px; bottom: -8px; display: inline-flex; width: 40px; height: 40px; align-items: center; justify-content: center;
      border-radius: 12px; background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); box-shadow: var(--mat-sys-level2); cursor: pointer;
    }
    .photo-edit:focus-within { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .photo-side { display: flex; min-width: 0; flex-direction: column; align-items: flex-start; gap: 4px; }
    .photo-delete { color: var(--mat-sys-error); }
  `],
})
export class SeriesDialogComponent {
  private readonly api = inject(ReadingApiService)
  private readonly ref = inject<MatDialogRef<SeriesDialogComponent, SeriesDialogResult>>(MatDialogRef)
  readonly series = inject<SeriesDialogData>(MAT_DIALOG_DATA).series
  readonly busy = signal(false)
  readonly error = signal('')
  readonly preview = signal<string | null>(null)
  readonly removeCover = signal(false)
  private file: File | null = null
  readonly draft = { name: this.series?.name ?? '', total: (this.series?.totalTomes ?? '') as number | '' }
  private readonly initial = formSnapshot(this.draft)

  constructor() { inject(DestroyRef).onDestroy(() => this.releasePreview()) }

  /** Its own cover, chosen or kept (the first tome's does not count). */
  hasCover(): boolean { return !!this.preview() || (!!this.series?.hasImage && !this.removeCover()) }
  dirty(): boolean { return hasChanges(this.initial, this.draft) || !!this.file || this.removeCover() }

  pick(event: Event): void {
    const input = event.target as HTMLInputElement
    const file = input.files?.[0]
    input.value = ''
    if (!file) return
    this.releasePreview()
    this.file = file
    this.removeCover.set(false)
    this.preview.set(URL.createObjectURL(file))
  }

  dropCover(): void {
    this.releasePreview()
    this.file = null
    this.removeCover.set(!!this.series?.hasImage)
  }

  async save(): Promise<void> {
    if (this.busy()) return
    const name = this.draft.name.trim()
    if (!name) { this.error.set('Le nom est obligatoire.'); return }
    const total = this.draft.total === '' || this.draft.total === null ? null : Number(this.draft.total)
    if (total !== null && (!Number.isInteger(total) || total < 1 || total > 999)) { this.error.set('Nombre de tomes : de 1 à 999.'); return }
    this.busy.set(true); this.error.set('')
    try {
      const request = { name, totalTomes: total }
      let detail = await firstValueFrom(this.series ? this.api.updateSeries(this.series.id, request) : this.api.createSeries(request))
      if (this.file) detail = await firstValueFrom(this.api.uploadSeriesCover(detail.series.id, this.file))
      else if (this.removeCover() && detail.series.hasImage) {
        await firstValueFrom(this.api.removeSeriesCover(detail.series.id))
        detail = await firstValueFrom(this.api.series(detail.series.id))
      }
      this.ref.close({ detail, message: this.series ? 'Série enregistrée' : 'Série ajoutée' })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }

  async remove(): Promise<void> {
    if (!this.series || this.busy()) return
    this.busy.set(true); this.error.set('')
    try {
      await firstValueFrom(this.api.deleteSeries(this.series.id))
      this.ref.close({ detail: null, message: `Série « ${this.series.name} » supprimée ; ses livres restent` })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }

  private releasePreview(): void {
    const url = this.preview()
    if (url) URL.revokeObjectURL(url)
    this.preview.set(null)
  }
}
