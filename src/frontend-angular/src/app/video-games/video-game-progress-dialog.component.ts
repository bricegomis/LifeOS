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
import { parseHours, parseWhole } from './video-games-rules'
import { parisToday } from '@/app/core/paris-day'

export interface VideoGameProgressDialogData { game: VideoGameDto }
export interface VideoGameProgressDialogResult { game: VideoGameDto, message: string }

/** « Mettre à jour » (ADR 0042): hours played, progress in percent and the last day played, typed by hand. */
@Component({
  selector: 'app-video-game-progress-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-editor-frame heading="Temps de jeu et avancement" formId="vg-progress-form" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="vg-progress-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-help">{{ data.game.title }}</p>
        <div class="lo-form-row">
          <mat-form-field appearance="outline">
            <mat-label>Heures jouées</mat-label>
            <input matInput name="hours" inputmode="decimal" maxlength="7" [(ngModel)]="draft.hours" placeholder="Ex. 42,5" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Avancement (%)</mat-label>
            <input matInput name="progress" inputmode="numeric" maxlength="3" [(ngModel)]="draft.progress" />
            <mat-hint>De 0 à 100.</mat-hint>
          </mat-form-field>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Dernière partie</mat-label>
          <input matInput type="date" name="last" [max]="today" [(ngModel)]="draft.lastPlayedOn" />
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
})
export class VideoGameProgressDialogComponent {
  private readonly api = inject(VideoGamesApiService)
  private readonly ref = inject<MatDialogRef<VideoGameProgressDialogComponent, VideoGameProgressDialogResult>>(MatDialogRef)
  readonly data = inject<VideoGameProgressDialogData>(MAT_DIALOG_DATA)
  readonly today = parisToday()
  readonly busy = signal(false)
  readonly error = signal('')
  readonly draft = {
    hours: this.data.game.hoursPlayed === null ? '' : String(this.data.game.hoursPlayed).replace('.', ','),
    progress: this.data.game.progress === null ? '' : String(this.data.game.progress),
    lastPlayedOn: this.data.game.lastPlayedOn ?? '',
  }
  private readonly initial = formSnapshot(this.draft)

  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  async save(): Promise<void> {
    if (this.busy()) return
    const hours = parseHours(this.draft.hours), progress = parseWhole(this.draft.progress)
    if (Number.isNaN(hours)) { this.error.set('Les heures sont un nombre, par exemple 42,5.'); return }
    if (Number.isNaN(progress) || (progress !== null && progress > 100)) { this.error.set('L’avancement est un nombre entier de 0 à 100.'); return }
    if (this.draft.lastPlayedOn && this.draft.lastPlayedOn > this.today) { this.error.set('La dernière partie ne peut pas être dans le futur.'); return }
    this.busy.set(true); this.error.set('')
    try {
      const game = await firstValueFrom(this.api.progress(this.data.game.id,
        { hours, progress, lastPlayedOn: this.draft.lastPlayedOn || null, finishedOn: null }))
      this.ref.close({ game, message: 'Avancement enregistré' })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }
}
