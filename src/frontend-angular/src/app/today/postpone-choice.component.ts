import { Component, inject } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog'
import { postponeOptions } from '@/app/shared/quick-capture/quick-capture'

export interface PostponeChoiceData { title: string, today: string }
/** The new due day, or null for « Sans date ». */
export type PostponeChoiceResult = { dueOn: string | null }

/** A long press on a todo of the home page (ADR 0023): postpone it to tomorrow, next Monday, a week later or no date. */
@Component({
  selector: 'app-postpone-choice',
  standalone: true,
  imports: [MatButtonModule, MatDialogModule],
  template: `
    <h2 mat-dialog-title>Reporter « {{ data.title }} »</h2>
    <div mat-dialog-content class="choices">
      @for (option of options; track option.label) {
        <button mat-stroked-button type="button" (click)="ref.close({ dueOn: option.date })">{{ option.label }}</button>
      }
    </div>
    <mat-dialog-actions align="end"><button mat-button type="button" mat-dialog-close>Annuler</button></mat-dialog-actions>
  `,
  styles: [`.choices { display: flex; flex-direction: column; gap: 8px; }`],
})
export class PostponeChoiceComponent {
  readonly data = inject<PostponeChoiceData>(MAT_DIALOG_DATA)
  readonly ref = inject<MatDialogRef<PostponeChoiceComponent, PostponeChoiceResult>>(MatDialogRef)
  readonly options = postponeOptions(this.data.today)
}
