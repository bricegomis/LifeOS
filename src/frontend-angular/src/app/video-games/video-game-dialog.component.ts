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
import { VideoGameCoverComponent } from './video-game-cover.component'
import { VideoGamesApiService } from './video-games-api.service'
import type { VideoGameCreateRequest, VideoGameDto } from './video-games.models'
import { MODES, parseWhole, PEGI_AGES, PLATFORMS } from './video-games-rules'

/** `game` is null for a new one; a new game takes the tab's state. */
export interface VideoGameDialogData { game: VideoGameDto | null, state?: VideoGameCreateRequest['state'] }
/** `game` is null when the game was deleted. */
export interface VideoGameDialogResult { game: VideoGameDto | null, message: string }

/**
 * Creates or edits a video game (ADR 0042): cover, title, platforms, modes, players, PEGI, year, developer, publisher, genres,
 * description, notes; a new game also says how it enters the library (à jouer, envie, pas envie). Deleted from here.
 */
@Component({
  selector: 'app-video-game-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule,
    MatSelectModule, VideoGameCoverComponent],
  template: `
    <app-editor-frame [heading]="game ? 'Modifier le jeu' : 'Ajouter un jeu'" formId="vg-form" [saveLabel]="game ? 'Enregistrer' : 'Ajouter'"
      [busy]="busy()" [dirty]="dirty()" [error]="error()" [dangerLabel]="game ? 'Supprimer' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="vg-form" class="lo-form" (ngSubmit)="save()">
        <div class="lo-field-group">
          <span class="lo-field-label">Jaquette</span>
          <div class="photo-row">
            <div class="photo">
              @if (preview(); as source) {
                <img [src]="source" alt="Nouvelle jaquette" />
              } @else if (game && game.hasImage && !removeCover()) {
                <app-video-game-cover [gameId]="game.id" [hasImage]="true" [name]="game.title" [alt]="'Jaquette : ' + game.title" />
              } @else {
                <app-video-game-cover gameId="" [name]="draft.title || 'Sans jaquette'" alt="Pas de jaquette" />
              }
              <label class="photo-edit" [attr.title]="hasCover() ? 'Changer la jaquette' : 'Ajouter une jaquette'">
                <mat-icon svgIcon="photo_camera" /><span class="sr-only">{{ hasCover() ? 'Changer la jaquette' : 'Ajouter une jaquette' }}</span>
                <input class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" (change)="pick($event)" />
              </label>
            </div>
            <div class="photo-side">
              <span class="lo-help">Facultative : Claude la trouve souvent pour toi.</span>
              @if (hasCover()) {
                <button mat-button type="button" class="photo-delete" (click)="dropCover()"><mat-icon svgIcon="delete" />Retirer la jaquette</button>
              }
            </div>
          </div>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Titre</mat-label>
          <input matInput name="title" required maxlength="200" [(ngModel)]="draft.title" placeholder="Ex. The Legend of Zelda : Breath of the Wild" />
        </mat-form-field>
        @if (!game) {
          <div class="lo-field-group">
            <span class="lo-field-label" id="vg-state">État</span>
            <mat-button-toggle-group name="state" aria-labelledby="vg-state" [(ngModel)]="draft.state" hideSingleSelectionIndicator class="toggles">
              <mat-button-toggle value="toplay"><mat-icon svgIcon="sports_esports" />À jouer</mat-button-toggle>
              <mat-button-toggle value="wanted"><mat-icon svgIcon="bookmark" />Envie</mat-button-toggle>
              <mat-button-toggle value="notwanted"><mat-icon svgIcon="do_not_disturb_on" />Pas envie</mat-button-toggle>
            </mat-button-toggle-group>
          </div>
        }
        <mat-form-field appearance="outline">
          <mat-label>Plateformes</mat-label>
          <mat-select name="platforms" multiple [(ngModel)]="draft.platforms">
            @for (p of platforms; track p.code) { <mat-option [value]="p.code">{{ p.label }}</mat-option> }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Modes de jeu</mat-label>
          <mat-select name="modes" multiple [(ngModel)]="draft.modes">
            @for (m of modes; track m.code) { <mat-option [value]="m.code">{{ m.label }}</mat-option> }
          </mat-select>
        </mat-form-field>
        <div class="lo-form-row">
          <mat-form-field appearance="outline" class="short">
            <mat-label>Joueurs min</mat-label>
            <input matInput name="minPlayers" inputmode="numeric" maxlength="2" [(ngModel)]="draft.minPlayers" />
          </mat-form-field>
          <mat-form-field appearance="outline" class="short">
            <mat-label>Joueurs max</mat-label>
            <input matInput name="maxPlayers" inputmode="numeric" maxlength="2" [(ngModel)]="draft.maxPlayers" />
          </mat-form-field>
          <mat-form-field appearance="outline" class="short">
            <mat-label>PEGI</mat-label>
            <mat-select name="pegi" [(ngModel)]="draft.pegi">
              <mat-option [value]="''">Inconnu</mat-option>
              @for (a of pegiAges; track a) { <mat-option [value]="'' + a">PEGI {{ a }}</mat-option> }
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline" class="short">
            <mat-label>Année</mat-label>
            <input matInput name="year" inputmode="numeric" maxlength="4" [(ngModel)]="draft.year" />
          </mat-form-field>
        </div>
        <div class="lo-form-row">
          <mat-form-field appearance="outline" class="wide">
            <mat-label>Développeur</mat-label>
            <input matInput name="developer" maxlength="300" [(ngModel)]="draft.developer" />
          </mat-form-field>
          <mat-form-field appearance="outline" class="wide">
            <mat-label>Éditeur</mat-label>
            <input matInput name="publisher" maxlength="300" [(ngModel)]="draft.publisher" />
          </mat-form-field>
        </div>
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Genres</mat-label>
          <input matInput name="genres" maxlength="400" placeholder="Ex. Aventure, Plateforme" [(ngModel)]="draft.genres" />
          <mat-hint>Séparés par des virgules.{{ knownGenres().length ? ' Déjà utilisés : ' + knownGenres().join(', ') + '.' : '' }}</mat-hint>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Description</mat-label>
          <textarea matInput name="description" rows="4" maxlength="4000" [(ngModel)]="draft.description" placeholder="Univers, principe du jeu…"></textarea>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Notes</mat-label>
          <textarea matInput name="notes" rows="3" maxlength="4000" [(ngModel)]="draft.notes" placeholder="Où j’en suis, astuces, DLC…"></textarea>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .toggles { align-self: flex-start; max-width: 100%; }
    .toggles mat-button-toggle { white-space: nowrap; }
    .toggles mat-icon { width: 20px; height: 20px; margin-right: 6px; vertical-align: -4px; }
    .photo-row { display: flex; align-items: flex-end; gap: 16px; }
    .photo { position: relative; width: 84px; flex: 0 0 auto; }
    .photo img { display: block; width: 84px; aspect-ratio: 3 / 4; border-radius: 8px; object-fit: cover; }
    .photo-edit {
      position: absolute; right: -8px; bottom: -8px; display: inline-flex; width: 40px; height: 40px; align-items: center; justify-content: center;
      border-radius: 12px; background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); box-shadow: var(--mat-sys-level2); cursor: pointer;
    }
    .photo-edit:focus-within { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .photo-side { display: flex; min-width: 0; flex-direction: column; align-items: flex-start; gap: 4px; }
    .photo-delete { color: var(--mat-sys-error); }
    .short { flex: 1 1 120px; min-width: 110px; }
    .wide { flex: 1 1 220px; }
  `],
})
export class VideoGameDialogComponent {
  private readonly api = inject(VideoGamesApiService)
  private readonly ref = inject<MatDialogRef<VideoGameDialogComponent, VideoGameDialogResult>>(MatDialogRef)
  private readonly data = inject<VideoGameDialogData>(MAT_DIALOG_DATA)
  readonly game = this.data.game
  readonly platforms = PLATFORMS
  readonly modes = MODES
  readonly pegiAges = PEGI_AGES
  readonly busy = signal(false)
  readonly error = signal('')
  readonly preview = signal<string | null>(null)
  readonly removeCover = signal(false)
  readonly knownGenres = signal<string[]>([])
  readonly draft = {
    title: this.game?.title ?? '',
    state: this.data.state ?? 'toplay' as VideoGameCreateRequest['state'],
    platforms: [...(this.game?.platforms ?? [])], modes: [...(this.game?.modes ?? [])],
    minPlayers: text(this.game?.minPlayers), maxPlayers: text(this.game?.maxPlayers), pegi: text(this.game?.pegi), year: text(this.game?.year),
    developer: this.game?.developer ?? '', publisher: this.game?.publisher ?? '',
    genres: this.game?.genres.join(', ') ?? '', description: this.game?.description ?? '', notes: this.game?.notes ?? '',
  }
  private file: File | null = null
  private readonly initial = formSnapshot(this.draft)

  constructor() {
    inject(DestroyRef).onDestroy(() => this.releasePreview())
    firstValueFrom(this.api.genres()).then(list => this.knownGenres.set(list), () => { /* no hint */ })
  }

  hasCover(): boolean { return !!this.preview() || (!!this.game?.hasImage && !this.removeCover()) }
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
    this.removeCover.set(!!this.game?.hasImage)
  }

  async save(): Promise<void> {
    if (this.busy()) return
    const d = this.draft
    const title = d.title.trim()
    if (!title) { this.error.set('Le titre est obligatoire.'); return }
    const numbers = { minPlayers: parseWhole(d.minPlayers), maxPlayers: parseWhole(d.maxPlayers), year: parseWhole(d.year), pegi: parseWhole(d.pegi) }
    if (Object.values(numbers).some(n => Number.isNaN(n))) { this.error.set('Joueurs et année sont des nombres entiers.'); return }
    if (numbers.minPlayers !== null && numbers.maxPlayers !== null && numbers.minPlayers > numbers.maxPlayers) {
      this.error.set('Le nombre de joueurs minimum ne dépasse pas le maximum.'); return
    }
    const request = {
      title, ...numbers, developer: d.developer.trim() || null, publisher: d.publisher.trim() || null,
      platforms: d.platforms, modes: d.modes, genres: parseLabels(d.genres),
      description: d.description.trim() || null, notes: d.notes.trim() || null,
    }
    this.busy.set(true); this.error.set('')
    try {
      let game = await firstValueFrom(this.game ? this.api.update(this.game.id, request) : this.api.create({ ...request, state: d.state }))
      if (this.file) game = await firstValueFrom(this.api.uploadCover(game.id, this.file))
      else if (this.removeCover() && game.hasImage) {
        await firstValueFrom(this.api.removeCover(game.id))
        game = { ...game, hasImage: false }
      }
      this.ref.close({ game, message: this.game ? 'Fiche enregistrée' : `« ${game.title} » ajouté` })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }

  async remove(): Promise<void> {
    if (!this.game || this.busy()) return
    this.busy.set(true); this.error.set('')
    try {
      await firstValueFrom(this.api.delete(this.game.id))
      this.ref.close({ game: null, message: `« ${this.game.title} » supprimé` })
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

function text(value: number | null | undefined): string {
  return value === null || value === undefined ? '' : String(value)
}
