import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import type { Observable } from 'rxjs'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { runAndClose } from './dialog-run'

export interface NeedsTextDialogData {
  heading: string
  label: string
  hint: string
  text: string | null
  save: (text: string) => Observable<unknown>
}

/** Edits a free text of the needs page: a profile's notes or the household's cooking habits. An empty text clears it. */
@Component({
  selector: 'app-needs-text-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="data.heading" formId="needs-text-form" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="needs-text-form" class="lo-form" (ngSubmit)="save()">
        <mat-form-field appearance="outline">
          <mat-label>{{ data.label }}</mat-label>
          <textarea matInput name="text" rows="8" maxlength="4000" [(ngModel)]="text"></textarea>
          <mat-hint>{{ data.hint }}</mat-hint>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
})
export class NeedsTextDialogComponent {
  private readonly ref = inject<MatDialogRef<NeedsTextDialogComponent, string>>(MatDialogRef)
  readonly data = inject<NeedsTextDialogData>(MAT_DIALOG_DATA)
  readonly busy = signal(false)
  readonly error = signal('')
  text = this.data.text ?? ''

  dirty(): boolean { return this.text !== (this.data.text ?? '') }

  save(): Promise<void> {
    return runAndClose(this.busy, this.error, this.ref, () => this.data.save(this.text.trim()), 'Enregistré')
  }
}
