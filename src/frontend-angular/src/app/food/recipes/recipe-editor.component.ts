import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatButtonModule } from '@angular/material/button'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { addRecipeTag, buildRecipeRequest, MAX_TAG_LENGTH, recipeTags, tagChoices, type RecipeFormValues } from './recipe-form'
import type { RecipeDto } from './recipe.models'
import { RecipesApiService } from './recipes-api.service'

/** Creates a recipe (data null) or edits its name, yield, duration, categories and preparation; returns the saved recipe. */
@Component({
  selector: 'app-recipe-editor',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="recipe ? 'Modifier la recette' : 'Ajouter une recette'" formId="recipe-form"
      [saveLabel]="recipe ? 'Enregistrer' : 'Ajouter'" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="recipe-form" class="lo-form" (ngSubmit)="save()">
        <mat-form-field appearance="outline">
          <mat-label>Nom</mat-label>
          <input matInput name="name" maxlength="200" required [(ngModel)]="values.name" />
        </mat-form-field>
        <div class="lo-form-row">
          <mat-form-field appearance="outline">
            <mat-label>Portions (rendement)</mat-label>
            <input matInput name="servings" type="number" inputmode="numeric" min="1" step="1" required [(ngModel)]="values.servings" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Durée (minutes)</mat-label>
            <input matInput name="duration" type="number" inputmode="numeric" min="0" step="1" required [(ngModel)]="values.durationMinutes" />
          </mat-form-field>
        </div>
        <div class="lo-field-group">
          <span class="lo-field-label">Catégories</span>
          @if (choices().length) {
            <div class="lo-chips" role="group" aria-label="Catégories">
              @for (tag of choices(); track tag) {
                <button type="button" class="lo-filter-chip" [class.is-on]="has(tag)" [attr.aria-pressed]="has(tag)" (click)="flip(tag)">
                  @if (has(tag)) { <mat-icon svgIcon="check" /> }{{ tag }}
                </button>
              }
            </div>
          } @else { <p class="lo-help">Aucune catégorie pour l’instant.</p> }
          <div class="tag-add">
            <mat-form-field appearance="outline" subscriptSizing="dynamic">
              <mat-label>Nouvelle catégorie</mat-label>
              <input matInput name="newTag" [maxlength]="maxTagLength" placeholder="Ex. végétarien" [(ngModel)]="newTag" (keydown.enter)="addTag($event)" />
            </mat-form-field>
            <button mat-stroked-button type="button" (click)="addTag()"><mat-icon svgIcon="add" />Ajouter</button>
          </div>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Préparation</mat-label>
          <textarea matInput name="instructions" rows="8" maxlength="10000" [(ngModel)]="values.instructions"></textarea>
          <mat-hint>Une étape par ligne.</mat-hint>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .tag-add { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; margin-top: 8px; }
    .tag-add mat-form-field { flex: 1 1 200px; max-width: 320px; }
  `],
})
export class RecipeEditorComponent {
  private readonly api = inject(RecipesApiService)
  private readonly ref = inject<MatDialogRef<RecipeEditorComponent, RecipeDto>>(MatDialogRef)
  readonly recipe = inject<RecipeDto | null>(MAT_DIALOG_DATA)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly values: RecipeFormValues = this.recipe
    ? {
        name: this.recipe.name, servings: this.recipe.servings, durationMinutes: this.recipe.durationMinutes,
        tags: [...this.recipe.tags], instructions: this.recipe.instructions ?? '',
      }
    : { name: '', servings: 4, durationMinutes: 30, tags: [], instructions: '' }
  private readonly initial = formSnapshot(this.values)
  /** Categories already used by the household's recipes, plus this recipe's own and those added here. */
  readonly choices = signal<string[]>(tagChoices([], this.values.tags))
  readonly maxTagLength = MAX_TAG_LENGTH
  newTag = ''

  constructor() { void this.loadKnownTags() }

  private async loadKnownTags(): Promise<void> {
    try {
      const known = recipeTags(await firstValueFrom(this.api.list()))
      this.choices.update(choices => tagChoices(known, choices))
    } catch { /* the recipe's own categories stay offered */ }
  }

  dirty(): boolean { return hasChanges(this.initial, this.values) || !!this.newTag.trim() }
  has(tag: string): boolean { return this.values.tags.includes(tag) }

  flip(tag: string): void {
    this.values.tags = this.has(tag) ? this.values.tags.filter(t => t !== tag) : [...this.values.tags, tag]
  }

  /** Adds the typed category, reusing an existing spelling, and offers it among the choices. */
  addTag(event?: Event): void {
    event?.preventDefault()
    const tags = addRecipeTag(this.values.tags, this.newTag, this.choices())
    this.values.tags = tags
    this.choices.update(choices => tagChoices(choices, tags))
    this.newTag = ''
  }

  async save(): Promise<void> {
    if (this.busy()) return
    if (this.newTag.trim()) this.addTag()
    const request = buildRecipeRequest(this.values)
    if (!request.ok) { this.error.set(request.error); return }
    this.busy.set(true)
    this.error.set('')
    try {
      this.ref.close(this.recipe
        ? await firstValueFrom(this.api.update(this.recipe.id, request.value))
        : await firstValueFrom(this.api.create(request.value)))
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }
}
