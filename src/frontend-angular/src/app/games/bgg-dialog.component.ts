import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { GamesApiService } from './games-api.service'
import type { BoardGameDto } from './games.models'
import { parseBggId } from './games-rules'

export interface BggDialogData { game: BoardGameDto }
export interface BggDialogResult { game: BoardGameDto, message: string }

/** The BoardGameGeek rating of a game (ADR 0029): asks BGG again, or fixes a wrong match with the right page (or its number). */
@Component({
  selector: 'app-bgg-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-editor-frame heading="Note BoardGameGeek" formId="bgg-form" saveLabel="Mettre à jour" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="bgg-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-help">LifeOS cherche « {{ data.game.name }} » sur BoardGameGeek ({{ data.game.baseGameId ? 'parmi les extensions' : 'parmi les jeux' }}),
          garde la note moyenne de ses joueurs et remplit les infos vides de la fiche. La note se met à jour toute seule chaque mois.</p>
        <mat-form-field appearance="outline">
          <mat-label>Bonne page BoardGameGeek (si ce n’est pas le bon jeu)</mat-label>
          <input matInput name="bgg" [(ngModel)]="draft.bgg" placeholder="https://boardgamegeek.com/boardgame/230802/azul" autocomplete="off" />
          <mat-hint>Laisse vide pour simplement redemander la note.</mat-hint>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
})
export class BggDialogComponent {
  private readonly api = inject(GamesApiService)
  private readonly ref = inject<MatDialogRef<BggDialogComponent, BggDialogResult>>(MatDialogRef)
  readonly data = inject<BggDialogData>(MAT_DIALOG_DATA)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly draft = { bgg: '' }
  private readonly initial = formSnapshot(this.draft)

  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  async save(): Promise<void> {
    if (this.busy()) return
    const text = this.draft.bgg.trim()
    if (text && parseBggId(text) === null) { this.error.set('Colle l’adresse d’une page boardgamegeek.com/boardgame/…, ou son numéro.'); return }
    this.busy.set(true); this.error.set('')
    try {
      const game = await firstValueFrom(this.api.refreshBgg(this.data.game.id, text || null))
      this.ref.close({ game, message: text ? 'Correspondance corrigée, note mise à jour' : 'Note BoardGameGeek mise à jour' })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }
}
