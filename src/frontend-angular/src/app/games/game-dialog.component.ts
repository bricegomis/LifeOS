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
import { ConfirmService } from '@/app/shared/ui/confirm'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { parseLabels } from '@/app/shared/ui/library-rules'
import { GameBoxComponent } from './game-box.component'
import { GamesApiService } from './games-api.service'
import type { BoardGameCreateRequest, BoardGameDto } from './games.models'
import { parseWhole } from './games-rules'

/** `game` is null for a new one; a new extension comes with its base game, a new game with the tab's state. */
export interface GameDialogData { game: BoardGameDto | null, baseGame?: { id: string, name: string } | null, state?: BoardGameCreateRequest['state'] }
/** `game` is null when the game was deleted. */
export interface GameDialogResult { game: BoardGameDto | null, message: string }

/**
 * Creates or edits a board game or an extension (ADR 0029): box, name, the base game of an extension, players, duration,
 * minimum age, year, authors, publisher, categories, description, notes; a new game also says how it enters the library (à la maison,
 * envie, pas envie). Empty fields are filled by BoardGameGeek when it finds the game. Deleted from here; a base game goes
 * with its extensions, named in a confirmation.
 */
@Component({
  selector: 'app-game-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, GameBoxComponent, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule,
    MatInputModule, MatSelectModule],
  template: `
    <app-editor-frame [heading]="heading" formId="game-form" [saveLabel]="game ? 'Enregistrer' : 'Ajouter'" [busy]="busy()" [dirty]="dirty()"
      [error]="error()" [dangerLabel]="game ? 'Supprimer' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="game-form" class="lo-form" (ngSubmit)="save()">
        <div class="lo-field-group">
          <span class="lo-field-label">Boîte</span>
          <div class="photo-row">
            <div class="photo">
              @if (preview(); as source) {
                <img [src]="source" alt="Nouvelle photo de la boîte" />
              } @else if (game && game.hasImage && !removeBox()) {
                <app-game-box [gameId]="game.id" [hasImage]="true" [name]="game.name" [alt]="'Boîte : ' + game.name" />
              } @else {
                <app-game-box gameId="" [name]="draft.name || 'Sans photo'" alt="Pas de photo" />
              }
              <label class="photo-edit" [attr.title]="hasBox() ? 'Changer la photo' : 'Ajouter une photo'">
                <mat-icon svgIcon="photo_camera" /><span class="sr-only">{{ hasBox() ? 'Changer la photo' : 'Ajouter une photo' }}</span>
                <input class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" (change)="pick($event)" />
              </label>
            </div>
            <div class="photo-side">
              <span class="lo-help">Facultative : BoardGameGeek ou Claude la trouvent souvent pour toi.</span>
              @if (hasBox()) {
                <button mat-button type="button" class="photo-delete" (click)="dropBox()"><mat-icon svgIcon="delete" />Retirer la photo</button>
              }
            </div>
          </div>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Nom</mat-label>
          <input matInput name="name" required maxlength="200" [(ngModel)]="draft.name" placeholder="Ex. Les Aventuriers du Rail : Europe" />
        </mat-form-field>
        @if (!game) {
          <div class="lo-field-group">
            <span class="lo-field-label" id="game-state">État</span>
            <mat-button-toggle-group name="state" aria-labelledby="game-state" [(ngModel)]="draft.state" hideSingleSelectionIndicator class="toggles">
              <mat-button-toggle value="home"><mat-icon svgIcon="home" />À la maison</mat-button-toggle>
              <mat-button-toggle value="wanted"><mat-icon svgIcon="bookmark" />Envie</mat-button-toggle>
              <mat-button-toggle value="notwanted"><mat-icon svgIcon="do_not_disturb_on" />Pas envie</mat-button-toggle>
            </mat-button-toggle-group>
          </div>
        }
        @if (canBeExtension) {
          <mat-form-field appearance="outline">
            <mat-label>Extension de</mat-label>
            <mat-select name="baseGameId" [(ngModel)]="draft.baseGameId">
              <mat-option [value]="''">Aucun : c’est un jeu de base</mat-option>
              @for (b of baseGames(); track b.id) { <mat-option [value]="b.id">{{ b.name }}</mat-option> }
            </mat-select>
          </mat-form-field>
        }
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
            <mat-label>Dès (ans)</mat-label>
            <input matInput name="minAge" inputmode="numeric" maxlength="2" [(ngModel)]="draft.minAge" />
          </mat-form-field>
        </div>
        <div class="lo-form-row">
          <mat-form-field appearance="outline" class="short">
            <mat-label>Durée min (min)</mat-label>
            <input matInput name="minMinutes" inputmode="numeric" maxlength="4" [(ngModel)]="draft.minMinutes" />
          </mat-form-field>
          <mat-form-field appearance="outline" class="short">
            <mat-label>Durée max (min)</mat-label>
            <input matInput name="maxMinutes" inputmode="numeric" maxlength="4" [(ngModel)]="draft.maxMinutes" />
            <mat-hint>Vide si la durée est fixe.</mat-hint>
          </mat-form-field>
          <mat-form-field appearance="outline" class="short">
            <mat-label>Année</mat-label>
            <input matInput name="year" inputmode="numeric" maxlength="4" [(ngModel)]="draft.year" />
          </mat-form-field>
        </div>
        <div class="lo-form-row">
          <mat-form-field appearance="outline" class="wide">
            <mat-label>Auteurs</mat-label>
            <input matInput name="authors" maxlength="300" [(ngModel)]="draft.authors" />
          </mat-form-field>
          <mat-form-field appearance="outline" class="wide">
            <mat-label>Éditeur</mat-label>
            <input matInput name="publisher" maxlength="300" [(ngModel)]="draft.publisher" />
          </mat-form-field>
        </div>
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Catégories</mat-label>
          <input matInput name="categories" maxlength="400" placeholder="Ex. Coopératif, Ambiance" [(ngModel)]="draft.categories" />
          <mat-hint>Séparées par des virgules.{{ knownCategories().length ? ' Déjà utilisées : ' + knownCategories().join(', ') + '.' : '' }}</mat-hint>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Description</mat-label>
          <textarea matInput name="description" rows="4" maxlength="4000" [(ngModel)]="draft.description" placeholder="Thème, but du jeu, déroulement d’une partie…"></textarea>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Notes</mat-label>
          <textarea matInput name="notes" rows="3" maxlength="4000" [(ngModel)]="draft.notes" placeholder="Règles maison, pièces manquantes…"></textarea>
        </mat-form-field>
        @if (!game) { <p class="lo-help">Les champs vides sont remplis par BoardGameGeek s’il trouve le jeu.</p> }
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .toggles { align-self: flex-start; max-width: 100%; }
    .toggles mat-button-toggle { white-space: nowrap; }
    .toggles mat-icon { width: 20px; height: 20px; margin-right: 6px; vertical-align: -4px; }
    .photo-row { display: flex; align-items: flex-end; gap: 16px; }
    .photo { position: relative; width: 96px; flex: 0 0 auto; }
    .photo img { display: block; width: 96px; aspect-ratio: 1 / 1; border-radius: 8px; object-fit: cover; }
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
export class GameDialogComponent {
  private readonly api = inject(GamesApiService)
  private readonly confirm = inject(ConfirmService)
  private readonly ref = inject<MatDialogRef<GameDialogComponent, GameDialogResult>>(MatDialogRef)
  private readonly data = inject<GameDialogData>(MAT_DIALOG_DATA)
  readonly game = this.data.game
  /** A base game with extensions stays a base game. */
  readonly canBeExtension = !this.game?.extensions.length
  readonly heading = this.game ? (this.game.baseGameId ? 'Modifier l’extension' : 'Modifier le jeu')
    : this.data.baseGame ? `Extension de ${this.data.baseGame.name}` : 'Ajouter un jeu'
  readonly busy = signal(false)
  readonly error = signal('')
  readonly preview = signal<string | null>(null)
  readonly removeBox = signal(false)
  readonly knownCategories = signal<string[]>([])
  readonly baseGames = signal<{ id: string, name: string }[]>(this.data.baseGame ? [this.data.baseGame]
    : this.game?.baseGameId ? [{ id: this.game.baseGameId, name: this.game.baseGameName ?? '' }] : [])
  readonly draft = {
    name: this.game?.name ?? '',
    state: this.data.state ?? 'home' as BoardGameCreateRequest['state'],
    baseGameId: this.game?.baseGameId ?? this.data.baseGame?.id ?? '',
    minPlayers: text(this.game?.minPlayers), maxPlayers: text(this.game?.maxPlayers),
    minMinutes: text(this.game?.minMinutes), maxMinutes: text(this.game?.maxMinutes === this.game?.minMinutes ? null : this.game?.maxMinutes),
    minAge: text(this.game?.minAge), year: text(this.game?.year),
    authors: this.game?.authors ?? '', publisher: this.game?.publisher ?? '',
    categories: this.game?.categories.join(', ') ?? '', description: this.game?.description ?? '', notes: this.game?.notes ?? '',
  }
  private file: File | null = null
  private readonly initial = formSnapshot(this.draft)

  constructor() {
    inject(DestroyRef).onDestroy(() => this.releasePreview())
    firstValueFrom(this.api.categories()).then(list => this.knownCategories.set(list), () => { /* no hint */ })
    if (this.canBeExtension) {
      firstValueFrom(this.api.games()).then(list => this.baseGames.set(list
        .filter(g => !g.baseGameId && g.id !== this.game?.id)
        .map(g => ({ id: g.id, name: g.name }))
        .sort((a, b) => a.name.localeCompare(b.name, 'fr', { sensitivity: 'base' }))), () => { /* keeps the current base game */ })
    }
  }

  hasBox(): boolean { return !!this.preview() || (!!this.game?.hasImage && !this.removeBox()) }
  dirty(): boolean { return hasChanges(this.initial, this.draft) || !!this.file || this.removeBox() }

  pick(event: Event): void {
    const input = event.target as HTMLInputElement
    const file = input.files?.[0]
    input.value = ''
    if (!file) return
    this.releasePreview()
    this.file = file
    this.removeBox.set(false)
    this.preview.set(URL.createObjectURL(file))
  }

  dropBox(): void {
    this.releasePreview()
    this.file = null
    this.removeBox.set(!!this.game?.hasImage)
  }

  async save(): Promise<void> {
    if (this.busy()) return
    const d = this.draft
    const name = d.name.trim()
    if (!name) { this.error.set('Le nom est obligatoire.'); return }
    const numbers = {
      minPlayers: parseWhole(d.minPlayers), maxPlayers: parseWhole(d.maxPlayers), minMinutes: parseWhole(d.minMinutes),
      maxMinutes: parseWhole(d.maxMinutes), minAge: parseWhole(d.minAge), year: parseWhole(d.year),
    }
    if (Object.values(numbers).some(n => Number.isNaN(n))) { this.error.set('Joueurs, durée, âge et année sont des nombres entiers.'); return }
    if (numbers.minPlayers !== null && numbers.maxPlayers !== null && numbers.minPlayers > numbers.maxPlayers) {
      this.error.set('Le nombre de joueurs minimum ne dépasse pas le maximum.'); return
    }
    if (numbers.minMinutes !== null && numbers.maxMinutes !== null && numbers.minMinutes > numbers.maxMinutes) {
      this.error.set('La durée minimum ne dépasse pas la durée maximum.'); return
    }
    const request = {
      name, ...numbers, maxMinutes: numbers.maxMinutes ?? numbers.minMinutes,
      authors: d.authors.trim() || null, publisher: d.publisher.trim() || null, categories: parseLabels(d.categories),
      description: d.description.trim() || null, notes: d.notes.trim() || null, baseGameId: d.baseGameId || null,
    }
    this.busy.set(true); this.error.set('')
    try {
      let game = await firstValueFrom(this.game ? this.api.update(this.game.id, request) : this.api.create({ ...request, state: d.state }))
      if (this.file) game = await firstValueFrom(this.api.uploadBox(game.id, this.file))
      else if (this.removeBox() && game.hasImage) {
        await firstValueFrom(this.api.removeBox(game.id))
        game = { ...game, hasImage: false }
      }
      this.ref.close({ game, message: this.game ? 'Fiche enregistrée' : `« ${game.name} » ajouté` })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }

  async remove(): Promise<void> {
    if (!this.game || this.busy()) return
    const extensions = this.game.extensions.map(e => `« ${e.name} »`)
    if (extensions.length && !await this.confirm.ask({
      message: `Supprimer « ${this.game.name} » supprime aussi ${extensions.length > 1 ? 'ses extensions' : 'son extension'} ${extensions.join(', ')}.`,
      confirmLabel: 'Tout supprimer', danger: true,
    })) return
    this.busy.set(true); this.error.set('')
    try {
      await firstValueFrom(this.api.delete(this.game.id))
      this.ref.close({ game: null, message: `« ${this.game.name} » supprimé` })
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
