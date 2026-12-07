import { inject, Injectable } from '@angular/core'
import { Observable } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import type { AddRecipeIngredientRequest, RecipeCostDto, RecipeDto, RecipeIngredientRequest, RecipeRequest, RecipeState } from './recipe.models'

/** Every HTTP call of the recipes screens. Ingredient calls return the whole recipe. */
@Injectable({ providedIn: 'root' })
export class RecipesApiService {
  private readonly api = inject(LifeosApiService)

  /** The recipes of one state (ADR 0030): the library by default, or Claude's suggestions, or the rejected ones. */
  list(state: RecipeState = 'library'): Observable<RecipeDto[]> {
    return this.api.get<RecipeDto[]>(state === 'library' ? '/food/recipes' : `/food/recipes?state=${state}`)
  }
  suggestedCount(): Observable<number> { return this.api.get<number>('/food/recipes/suggested/count') }
  accept(id: string): Observable<RecipeDto> { return this.api.post<RecipeDto>(`${this.path(id)}/accept`, {}) }
  reject(id: string, reason: string | null): Observable<RecipeDto> { return this.api.post<RecipeDto>(`${this.path(id)}/reject`, { reason }) }
  /** Deletes a suggested or rejected recipe for good. */
  deleteSuggestion(id: string): Observable<void> { return this.api.delete(`${this.path(id)}/suggestion`) }
  get(id: string): Observable<RecipeDto> { return this.api.get<RecipeDto>(this.path(id)) }
  create(request: RecipeRequest): Observable<RecipeDto> { return this.api.post<RecipeDto>('/food/recipes', request) }
  update(id: string, request: RecipeRequest): Observable<RecipeDto> { return this.api.put<RecipeDto>(this.path(id), request) }
  archive(id: string): Observable<void> { return this.api.delete(this.path(id)) }
  /** Min–max cost computed on read by the API. */
  cost(id: string): Observable<RecipeCostDto> { return this.api.get<RecipeCostDto>(`${this.path(id)}/cost`) }
  costs(): Observable<RecipeCostDto[]> { return this.api.get<RecipeCostDto[]>('/food/recipes/costs') }

  addIngredient(recipeId: string, request: AddRecipeIngredientRequest): Observable<RecipeDto> {
    return this.api.post<RecipeDto>(`${this.path(recipeId)}/ingredients`, request)
  }
  updateIngredient(recipeId: string, ingredientId: string, request: RecipeIngredientRequest): Observable<RecipeDto> {
    return this.api.put<RecipeDto>(this.ingredientPath(recipeId, ingredientId), request)
  }
  removeIngredient(recipeId: string, ingredientId: string): Observable<RecipeDto> {
    return this.api.delete<RecipeDto>(this.ingredientPath(recipeId, ingredientId))
  }

  private path(id: string): string { return `/food/recipes/${encodeURIComponent(id)}` }
  private ingredientPath(recipeId: string, ingredientId: string): string {
    return `${this.path(recipeId)}/ingredients/${encodeURIComponent(ingredientId)}`
  }
}
