import { Component, DestroyRef, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSelectModule } from '@angular/material/select'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { parseLabels } from '@/app/shared/ui/library-rules'
import { ScreenApiService } from './screen-api.service'
import type { Production, ScreenKind, ScreenTitleCreateRequest, ScreenTitleDto } from './screen.models'
import { KINDS, parseWhole, PRODUCTIONS } from './screen-rules'
import { TitlePosterComponent } from './title-poster.component'

/** `title` is null for a new one. */
export interface TitleDialogData { title: ScreenTitleDto | null }
/** `title` is null when the title was deleted. */
export interface TitleDialogResult { title: ScreenTitleDto | null, message: string }

/**
 * Creates or edits a film or a series (ADR 0025): poster, type (fixed once created), title, year, duration of a film or
 * production status of a series, genres, notes; a new title also says how it enters the library (à voir, déjà vu,
 * pas pour moi). Deleted from here (second click).
 */
@Component({
  selector: 'app-title-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule,
    MatSelectModule, TitlePosterComponent],
  template: `
    <app-editor-frame [heading]="title ? 'Modifier ' + (draft.kind === 'film' ? 'le film' : 'la série') : 'Ajouter un titre'"
      formId="title-form" [saveLabel]="title ? 'Enregistrer' : 'Ajouter'" [busy]="busy()" [dirty]="dirty()" [error]="error()"
      [dangerLabel]="title ? 'Supprimer' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="title-form" class="lo-form" (ngSubmit)="save()">
        @if (!title) {
          <div class="lo-field-group">
            <span class="lo-field-label" id="title-kind">Type</span>
            <mat-button-toggle-group name="kind" aria-labelledby="title-kind" [(ngModel)]="draft.kind" hideSingleSelectionIndicator class="toggles">
              @for (k of kinds; track k.value) { <mat-button-toggle [value]="k.value"><mat-icon [svgIcon]="k.icon" />{{ k.label }}</mat-button-toggle> }
            </mat-button-toggle-group>
          </div>
        }
        <div class="lo-field-group">
          <span class="lo-field-label">Affiche</span>
          <div class="photo-row">
            <div class="photo">
              @if (preview(); as source) {
                <img [src]="source" alt="Nouvelle affiche" />
              } @else if (title && title.hasImage && !removePoster()) {
                <app-title-poster [titleId]="title.id" [hasImage]="true" [title]="title.title" [alt]="'Affiche : ' + title.title" />
              } @else {
                <app-title-poster titleId="" [title]="draft.title || 'Sans affiche'" alt="Pas d’affiche" />
              }
              <label class="photo-edit" [attr.title]="hasPoster() ? 'Changer l’affiche' : 'Ajouter une affiche'">
                <mat-icon svgIcon="photo_camera" /><span class="sr-only">{{ hasPoster() ? 'Changer l’affiche' : 'Ajouter une affiche' }}</span>
                <input class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" (change)="pick($event)" />
              </label>
            </div>
            <div class="photo-side">
              <span class="lo-help">Facultative. Claude peut aussi la trouver pour toi.</span>
              @if (hasPoster()) {
                <button mat-button type="button" class="photo-delete" (click)="dropPoster()"><mat-icon svgIcon="delete" />Retirer l’affiche</button>
              }
            </div>
          </div>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Titre</mat-label>
          <input matInput name="title" required maxlength="200" [(ngModel)]="draft.title" />
        </mat-form-field>
        <div class="lo-form-row">
          <mat-form-field appearance="outline" class="short">
            <mat-label>Année</mat-label>
            <input matInput name="year" inputmode="numeric" maxlength="4" placeholder="Ex. 2024" [(ngModel)]="draft.year" />
          </mat-form-field>
          @if (draft.kind === 'film') {
            <mat-form-field appearance="outline" class="short">
              <mat-label>Durée (min)</mat-label>
              <input matInput name="duration" inputmode="numeric" maxlength="4" placeholder="Ex. 124" [(ngModel)]="draft.duration" />
            </mat-form-field>
          } @else {
            <mat-form-field appearance="outline" class="production">
              <mat-label>Production</mat-label>
              <mat-select name="production" [(ngModel)]="draft.production">
                @for (p of productions; track p.value) {
                  <mat-option [value]="p.value">{{ p.label }}</mat-option>
                }
              </mat-select>
              <mat-hint>{{ productionHelp() }}</mat-hint>
            </mat-form-field>
          }
        </div>
        @if (!title) {
          <div class="lo-field-group">
            <span class="lo-field-label" id="title-state">État</span>
            <mat-button-toggle-group name="state" aria-labelledby="title-state" [(ngModel)]="draft.state" hideSingleSelectionIndicator class="toggles">
              <mat-button-toggle value="towatch">À voir</mat-button-toggle>
              <mat-button-toggle value="watched">Déjà vu</mat-button-toggle>
              <mat-button-toggle value="notwanted">Pas pour moi</mat-button-toggle>
            </mat-button-toggle-group>
            <span class="lo-help">{{ draft.kind === 'series' ? 'Saisons et épisodes s’ajoutent ensuite sur la fiche, ou Claude les remplit.'
              : 'Date, note et avis d’un film déjà vu se règlent ensuite sur sa fiche.' }}</span>
          </div>
        }
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Genres</mat-label>
          <input matInput name="genres" maxlength="400" placeholder="Ex. SF, Thriller" [(ngModel)]="draft.genres" />
          <mat-hint>Séparés par des virgules.{{ knownGenres().length ? ' Déjà utilisés : ' + knownGenres().join(', ') + '.' : '' }}</mat-hint>
        </mat-form-field>
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Résumé</mat-label>
          <textarea matInput name="summary" rows="4" maxlength="4000" [(ngModel)]="draft.summary"></textarea>
          <mat-hint>{{ summaryHint() }}</mat-hint>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Remarques</mat-label>
          <textarea matInput name="notes" rows="3" maxlength="4000" [(ngModel)]="draft.notes"></textarea>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .toggles { align-self: flex-start; max-width: 100%; }
    .toggles mat-button-toggle { white-space: nowrap; }
    .toggles mat-icon { width: 20px; height: 20px; margin-right: 6px; vertical-align: -4px; }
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
    .short { flex: 0 1 160px; min-width: 120px; }
    .production { flex: 1 1 220px; }
  `],
})
export class TitleDialogComponent {
  private readonly api = inject(ScreenApiService)
  private readonly ref = inject<MatDialogRef<TitleDialogComponent, TitleDialogResult>>(MatDialogRef)
  private readonly data = inject<TitleDialogData>(MAT_DIALOG_DATA)
  readonly title = this.data.title
  readonly kinds = (Object.keys(KINDS) as ScreenKind[]).map(value => ({ value, ...KINDS[value] }))
  readonly productions = (Object.keys(PRODUCTIONS) as Production[]).map(value => ({ value, ...PRODUCTIONS[value] }))
  readonly busy = signal(false)
  readonly error = signal('')
  readonly preview = signal<string | null>(null)
  readonly removePoster = signal(false)
  readonly knownGenres = signal<string[]>([])
  readonly draft = {
    kind: (this.title?.kind ?? 'film') as ScreenKind,
    title: this.title?.title ?? '',
    year: this.title?.year != null ? String(this.title.year) : '',
    duration: this.title?.durationMinutes != null ? String(this.title.durationMinutes) : '',
    production: (this.title?.production ?? 'running') as Production,
    state: 'towatch' as ScreenTitleCreateRequest['state'],
    genres: this.title?.genres.join(', ') ?? '',
    notes: this.title?.notes ?? '',
    summary: this.title?.summary ?? '',
  }
  private file: File | null = null
  private readonly initial = formSnapshot(this.draft)

  constructor() {
    inject(DestroyRef).onDestroy(() => this.releasePreview())
    firstValueFrom(this.api.genres()).then(list => this.knownGenres.set(list), () => { /* no hint */ })
  }

  summaryHint(): string {
    return this.title?.summaryFromTmdb && this.draft.summary === (this.title.summary ?? '')
      ? 'Repris de TMDB. Si tu le modifies, TMDB ne le remplacera plus.'
      : 'Vide : LifeOS reprend le synopsis français de TMDB quand il existe.'
  }

  productionHelp(): string { return PRODUCTIONS[this.draft.production].help }
  hasPoster(): boolean { return !!this.preview() || (!!this.title?.hasImage && !this.removePoster()) }
  dirty(): boolean { return hasChanges(this.initial, this.draft) || !!this.file || this.removePoster() }

  pick(event: Event): void {
    const input = event.target as HTMLInputElement
    const file = input.files?.[0]
    input.value = ''
    if (!file) return
    this.releasePreview()
    this.file = file
    this.removePoster.set(false)
    this.preview.set(URL.createObjectURL(file))
  }

  dropPoster(): void {
    this.releasePreview()
    this.file = null
    this.removePoster.set(!!this.title?.hasImage)
  }

  async save(): Promise<void> {
    if (this.busy()) return
    const d = this.draft
    const name = d.title.trim()
    if (!name) { this.error.set('Le titre est obligatoire.'); return }
    const year = parseWhole(d.year)
    if (d.year.trim() && (year === null || year < 1870 || year > 2100)) { this.error.set('L’année est un nombre entre 1870 et 2100.'); return }
    const film = d.kind === 'film'
    const duration = film ? parseWhole(d.duration) : null
    if (film && d.duration.trim() && duration === null) { this.error.set('La durée est un nombre de minutes, par exemple 124.'); return }
    const request = {
      title: name, year, durationMinutes: duration, production: film ? null : d.production, genres: parseLabels(d.genres),
      notes: d.notes.trim() || null,
      // Sent only when changed, so TMDB's summary stays TMDB's.
      summary: d.summary.trim() === (this.title?.summary ?? '') ? null : d.summary.trim(),
    }
    this.busy.set(true); this.error.set('')
    try {
      let title = await firstValueFrom(this.title
        ? this.api.update(this.title.id, request)
        : this.api.create({ ...request, kind: d.kind, state: d.state }))
      if (this.file) title = await firstValueFrom(this.api.uploadPoster(title.id, this.file))
      else if (this.removePoster() && title.hasImage) {
        await firstValueFrom(this.api.removePoster(title.id))
        title = { ...title, hasImage: false }
      }
      this.ref.close({ title, message: this.title ? 'Fiche enregistrée' : `« ${title.title} » ajouté` })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }

  async remove(): Promise<void> {
    if (!this.title || this.busy()) return
    this.busy.set(true); this.error.set('')
    try {
      await firstValueFrom(this.api.delete(this.title.id))
      this.ref.close({ title: null, message: `« ${this.title.title} » supprimé` })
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
