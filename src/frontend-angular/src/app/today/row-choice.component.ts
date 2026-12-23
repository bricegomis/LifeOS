import { Component, inject } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog'

export interface RowChoiceData<T = unknown> { heading: string, note?: string, options: { label: string, value: T }[] }

/** The « ⋯ » or a long press on a row of the home page (ADR 0023): the days a todo may be postponed to, or skipping a household routine this time. */
@Component({
  selector: 'app-row-choice',
  standalone: true,
  imports: [MatButtonModule, MatDialogModule],
  template: `
    <h2 mat-dialog-title>{{ data.heading }}</h2>
    <div mat-dialog-content class="choices">
      @if (data.note) { <p class="lo-muted">{{ data.note }}</p> }
      @for (option of data.options; track option.label) {
        <button mat-stroked-button type="button" (click)="ref.close(option)">{{ option.label }}</button>
      }
    </div>
    <mat-dialog-actions align="end"><button mat-button type="button" mat-dialog-close>Annuler</button></mat-dialog-actions>
  `,
  styles: [`.choices { display: flex; flex-direction: column; gap: 8px; }`],
})
export class RowChoiceComponent {
  readonly data = inject<RowChoiceData>(MAT_DIALOG_DATA)
  readonly ref = inject<MatDialogRef<RowChoiceComponent, { label: string, value: unknown }>>(MatDialogRef)
}
