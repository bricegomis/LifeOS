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

/** dropped: « Abandonner » with a reason; notwanted: « Pas envie » with a reason. */
export interface VideoGameStateDialogData { game: VideoGameDto, mode: 'dropped' | 'notwanted' }
export interface VideoGameStateDialogResult { game: VideoGameDto, message: string }

/** The window of a state that takes an optional reason (ADR 0042): given up on, or set aside on purpose. */
@Component({
  selector: 'app-video-game-state-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="dropped ? 'Abandonner' : 'Pas envie'" formId="vg-state-form" [saveLabel]="dropped ? 'Abandonner' : 'Écarter'"
      [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="vg-state-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-help">{{ dropped ? '« ' + data.game.title + ' » garde son temps de jeu et ses notes ; tu pourras le reprendre.'
          : 'Claude ne proposera plus « ' + data.game.title + ' » et tiendra compte de ta raison.' }}</p>
        <mat-form-field appearance="outline">
          <mat-label>Raison</mat-label>
          <input matInput name="reason" maxlength="300" [(ngModel)]="draft.reason"
            [placeholder]="dropped ? 'Ex. Trop répétitif, trop difficile' : 'Ex. Trop violent, pas notre genre'" />
          <mat-hint>Facultative.</mat-hint>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
})
export class VideoGameStateDialogComponent {
  private readonly api = inject(VideoGamesApiService)
  private readonly ref = inject<MatDialogRef<VideoGameStateDialogComponent, VideoGameStateDialogResult>>(MatDialogRef)
  readonly data = inject<VideoGameStateDialogData>(MAT_DIALOG_DATA)
  readonly dropped = this.data.mode === 'dropped'
  readonly busy = signal(false)
  readonly error = signal('')
  readonly draft = { reason: '' }
  private readonly initial = formSnapshot(this.draft)

  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  async save(): Promise<void> {
    if (this.busy()) return
    const reason = this.draft.reason.trim() || null
    this.busy.set(true); this.error.set('')
    try {
      const game = await firstValueFrom(this.dropped ? this.api.drop(this.data.game.id, reason) : this.api.notWanted(this.data.game.id, reason))
      this.ref.close({ game, message: this.dropped ? `« ${game.title} » abandonné` : `« ${game.title} » rangé dans « Pas envie »` })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }
}
