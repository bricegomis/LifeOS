import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { VideoGamesApiService } from './video-games-api.service'
import type { VideoGameDto } from './video-games.models'
import { parseIgdb } from './video-games-rules'

export interface IgdbDialogData { game: VideoGameDto }
export interface IgdbDialogResult { game: VideoGameDto, message: string }

/** The IGDB data of a video game (ADR 0042): asks IGDB again, or fixes a wrong match with the right page (or its number). */
@Component({
  selector: 'app-igdb-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-editor-frame heading="Données IGDB" formId="igdb-form" saveLabel="Mettre à jour" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="igdb-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-help">LifeOS cherche « {{ data.game.title }} » sur IGDB, garde la note des joueurs et celle de la presse, et remplit les infos vides de la fiche. Les données se mettent à jour toutes seules chaque mois.</p>
        <mat-form-field appearance="outline">
          <mat-label>Bonne page IGDB (si ce n’est pas le bon jeu)</mat-label>
          <input matInput name="igdb" [(ngModel)]="draft.igdb" placeholder="https://www.igdb.com/games/hades" autocomplete="off" />
          <mat-hint>Laisse vide pour simplement redemander les données.</mat-hint>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
})
export class IgdbDialogComponent {
  private readonly api = inject(VideoGamesApiService)
  private readonly ref = inject<MatDialogRef<IgdbDialogComponent, IgdbDialogResult>>(MatDialogRef)
  readonly data = inject<IgdbDialogData>(MAT_DIALOG_DATA)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly draft = { igdb: '' }
  private readonly initial = formSnapshot(this.draft)

  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  async save(): Promise<void> {
    if (this.busy()) return
    const text = this.draft.igdb.trim()
    if (text && parseIgdb(text) === null) { this.error.set('Colle l’adresse d’une page igdb.com/games/…, ou son numéro.'); return }
    this.busy.set(true); this.error.set('')
    try {
      const game = await firstValueFrom(this.api.refreshIgdb(this.data.game.id, text || null))
      this.ref.close({ game, message: text ? 'Correspondance corrigée, données mises à jour' : 'Données IGDB mises à jour' })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }
}
