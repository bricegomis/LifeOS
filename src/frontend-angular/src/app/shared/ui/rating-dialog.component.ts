import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from './editor-frame.component'
import type { ProfileRating } from './library-rules'

export interface RatingDialogData<T> {
  /** The name of the item rated. */
  name: string
  rating: ProfileRating
  /** An example of comment. */
  placeholder: string
  save: (rating: number | null, comment: string | null) => Observable<T>
}
export interface RatingDialogResult<T> { item: T, message: string }

/**
 * One profile's rating of a library item with its comment (ADR 0041): the stars of the sheet give 1 to 10 in one click; this
 * window also gives 0 (a rating, not « non noté ») and the comment.
 */
@Component({
  selector: 'app-rating-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="'Note de ' + data.rating.profileName" formId="rating-form" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="rating-form" class="lo-form" (ngSubmit)="save()">
        <div class="lo-field-group">
          <span class="lo-field-label" id="rating-label">{{ data.name }} · note sur 10</span>
          <div class="values" role="radiogroup" aria-labelledby="rating-label">
            @for (v of values; track v.label) {
              <button type="button" role="radio" class="value" [class.is-on]="draft.rating === v.value" [attr.aria-checked]="draft.rating === v.value"
                [attr.aria-label]="v.value === null ? 'Non noté' : v.value + ' sur 10'" (click)="draft.rating = v.value">{{ v.label }}</button>
            }
          </div>
          <span class="lo-help">0 est une note : « je n’aime pas du tout ».</span>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Commentaire</mat-label>
          <textarea matInput name="comment" rows="3" maxlength="1000" [(ngModel)]="draft.comment" [placeholder]="data.placeholder"></textarea>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .values { display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 6px; }
    .value {
      min-height: 44px; border: 1px solid var(--mat-sys-outline-variant); border-radius: 12px; background: transparent;
      color: var(--mat-sys-on-surface); font: var(--mat-sys-title-medium); cursor: pointer;
    }
    .value.is-on { border-color: var(--mat-sys-primary); background: var(--mat-sys-primary); color: var(--mat-sys-on-primary); }
    .value:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .value:first-child { grid-column: span 2; font: var(--mat-sys-label-large); }
  `],
})
export class RatingDialogComponent<T> {
  private readonly ref = inject<MatDialogRef<RatingDialogComponent<T>, RatingDialogResult<T>>>(MatDialogRef)
  readonly data = inject<RatingDialogData<T>>(MAT_DIALOG_DATA)
  readonly values: { value: number | null, label: string }[] = [
    { value: null, label: 'Non noté' }, ...Array.from({ length: 11 }, (_, n) => ({ value: n, label: String(n) })),
  ]
  readonly busy = signal(false)
  readonly error = signal('')
  readonly draft = { rating: this.data.rating.rating, comment: this.data.rating.comment ?? '' }
  private readonly initial = formSnapshot(this.draft)

  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  async save(): Promise<void> {
    if (this.busy()) return
    const comment = this.draft.comment.trim() || null
    this.busy.set(true); this.error.set('')
    try {
      const item = await firstValueFrom(this.data.save(this.draft.rating, comment))
      this.ref.close({ item, message: this.draft.rating === null && !comment ? 'Note retirée' : 'Note enregistrée' })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }
}
