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
import { } from './games-rules'
import { parisToday } from '@/app/core/paris-day'

/** gone: « Plus à la maison » with a day and a reason; notwanted: « Pas envie » with a reason. */
export interface GameStateDialogData { game: BoardGameDto, mode: 'gone' | 'notwanted' }
export interface GameStateDialogResult { game: BoardGameDto, message: string }

/** The window of a state that takes optional details (ADR 0029): sold, given or lost; or set aside on purpose. */
@Component({
  selector: 'app-game-state-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="gone ? 'Plus à la maison' : 'Pas envie'" formId="game-state-form" [saveLabel]="gone ? 'Enregistrer' : 'Écarter'"
      [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="game-state-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-help">{{ gone ? '« ' + data.game.name + ' » garde ses notes ; tu pourras le remettre à la maison.'
          : 'Claude ne proposera plus « ' + data.game.name + ' » et tiendra compte de ta raison.' }}</p>
        @if (gone) {
          <mat-form-field appearance="outline">
            <mat-label>Depuis le</mat-label>
            <input matInput type="date" name="day" [max]="today" [(ngModel)]="draft.day" />
            <mat-hint>Facultatif.</mat-hint>
          </mat-form-field>
        }
        <mat-form-field appearance="outline">
          <mat-label>Raison</mat-label>
          <input matInput name="reason" maxlength="300" [(ngModel)]="draft.reason"
            [placeholder]="gone ? 'Ex. Donné à Lucie, vendu, pièces perdues' : 'Ex. Trop long, pas notre genre'" />
          <mat-hint>Facultative.</mat-hint>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
})
export class GameStateDialogComponent {
  private readonly api = inject(GamesApiService)
  private readonly ref = inject<MatDialogRef<GameStateDialogComponent, GameStateDialogResult>>(MatDialogRef)
  readonly data = inject<GameStateDialogData>(MAT_DIALOG_DATA)
  readonly gone = this.data.mode === 'gone'
  readonly today = parisToday()
  readonly busy = signal(false)
  readonly error = signal('')
  readonly draft = { day: '', reason: '' }
  private readonly initial = formSnapshot(this.draft)

  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  async save(): Promise<void> {
    if (this.busy()) return
    if (this.draft.day && this.draft.day > this.today) { this.error.set('Le jour ne peut pas être dans le futur.'); return }
    const reason = this.draft.reason.trim() || null
    this.busy.set(true); this.error.set('')
    try {
      const game = await firstValueFrom(this.gone
        ? this.api.gone(this.data.game.id, this.draft.day || null, reason)
        : this.api.notWanted(this.data.game.id, reason))
      this.ref.close({ game, message: this.gone ? `« ${game.name} » n’est plus à la maison` : `« ${game.name} » rangé dans « Pas envie »` })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }
}
