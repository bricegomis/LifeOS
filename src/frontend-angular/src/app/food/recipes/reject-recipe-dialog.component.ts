import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import type { RecipeDto } from './recipe.models'
import { RecipesApiService } from './recipes-api.service'

/** Rejects Claude's suggestion with an optional reason he reads before suggesting again (ADR 0030); returns the recipe. */
@Component({
  selector: 'app-reject-recipe-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="'Écarter « ' + recipe.name + ' »'" formId="reject-recipe-form" saveLabel="Écarter"
      [busy]="busy()" [dirty]="reason.trim() !== ''" [error]="error()">
      <form id="reject-recipe-form" class="lo-form" (ngSubmit)="save()">
        <mat-form-field appearance="outline">
          <mat-label>Raison (facultatif)</mat-label>
          <input matInput name="reason" maxlength="500" placeholder="Ex. trop long, pas aimé le fenouil" [(ngModel)]="reason" />
          <mat-hint>Claude la lit et ne repropose pas la même idée.</mat-hint>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
})
export class RejectRecipeDialogComponent {
  private readonly api = inject(RecipesApiService)
  private readonly ref = inject<MatDialogRef<RejectRecipeDialogComponent, RecipeDto>>(MatDialogRef)
  readonly recipe = inject<RecipeDto>(MAT_DIALOG_DATA)
  readonly busy = signal(false)
  readonly error = signal('')
  reason = ''

  async save(): Promise<void> {
    if (this.busy()) return
    this.busy.set(true)
    this.error.set('')
    try {
      this.ref.close(await firstValueFrom(this.api.reject(this.recipe.id, this.reason.trim() || null)))
    } catch (failure) {
      this.error.set(apiErrorMessage(failure))
      this.busy.set(false)
    }
  }
}
