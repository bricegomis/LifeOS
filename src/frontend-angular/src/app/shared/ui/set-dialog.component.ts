import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'

export interface SetDialogData {
  title: string
  /** Lines under the title: progress, sets of the day, jokers. */
  lines: string[]
  /** Label of the typed field (« Répétitions », « Minutes »). */
  fieldLabel: string
  steps: { value: number, label: string }[]
  /** Offers « Retirer la dernière série » when the day has one. */
  canUndo: boolean
}
export type SetDialogResult = { add: number } | { undo: true }

/**
 * One set for a daily challenge (ADR 0023, the « ⋯ » of a compact challenge row): a proposed amount,
 * a typed one, or removing the day's last set. Used by the home page and the sport page.
 */
@Component({
  selector: 'app-set-dialog',
  standalone: true,
  imports: [FormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <form mat-dialog-content id="set-dialog" class="body" (ngSubmit)="save()">
      @for (line of data.lines; track $index) { <p class="lo-muted">{{ line }}</p> }
      <div class="lo-chips" role="group" aria-label="Valeurs proposées">
        @for (step of data.steps; track step.value) {
          <button type="button" class="lo-chip" [class.is-on]="amount() === step.value" [attr.aria-pressed]="amount() === step.value"
            (click)="amount.set(step.value)">{{ step.label }}</button>
        }
      </div>
      <mat-form-field appearance="outline">
        <mat-label>{{ data.fieldLabel }}</mat-label>
        <input matInput type="number" min="1" step="1" inputmode="numeric" name="amount" required
          [ngModel]="amount()" (ngModelChange)="amount.set($event)" />
      </mat-form-field>
    </form>
    <mat-dialog-actions class="actions">
      @if (data.canUndo) {
        <button mat-button type="button" class="undo" (click)="ref.close({ undo: true })"><mat-icon svgIcon="undo" />Retirer la dernière série</button>
      }
      <button mat-button type="button" mat-dialog-close>Annuler</button>
      <button mat-flat-button type="submit" form="set-dialog" [disabled]="!valid()">Ajouter</button>
    </mat-dialog-actions>
  `,
  styles: [`
    .body { display: flex; flex-direction: column; gap: 12px; }
    .actions { flex-wrap: wrap; justify-content: flex-end; }
    .undo { margin-right: auto; }
  `],
})
export class SetDialogComponent {
  readonly data = inject<SetDialogData>(MAT_DIALOG_DATA)
  readonly ref = inject<MatDialogRef<SetDialogComponent, SetDialogResult>>(MatDialogRef)
  readonly amount = signal<number | null>(this.data.steps[0]?.value ?? null)

  valid(): boolean { const value = Number(this.amount()); return Number.isInteger(value) && value > 0 }
  save(): void { if (this.valid()) this.ref.close({ add: Number(this.amount()) }) }
}
