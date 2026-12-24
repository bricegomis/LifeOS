import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core'
import { takeUntilDestroyed } from '@angular/core/rxjs-interop'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { ListPageComponent } from '@/app/shared/ui/list-page.component'
import { FoodApiService } from '../food-api.service'
import type { FoodDto } from '../food.models'
import { FoodImageComponent } from '../shared/food-image.component'
import { formatDate } from '../shared/format'
import { costSummary } from './recipe-cost'
import { RecipeEditorComponent } from './recipe-editor.component'
import { recipeTags, visibleRecipes } from './recipe-form'
import { recipeNutrition } from './recipe-nutrition'
import { dishSummary, suggestedForLabel } from './recipe-suggestions'
import type { RecipeCostDto, RecipeDto, RecipeState } from './recipe.models'
import { RecipesApiService } from './recipes-api.service'
import { RejectRecipeDialogComponent } from './reject-recipe-dialog.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { pager } from '@/app/shared/ui/pager'
import { ShowMoreComponent } from '@/app/shared/ui/show-more.component'

/**
 * Recipe library (validated step 1 mockup): cards with their photo, filtered by name and category; tabs for Claude's
 * suggestions, to accept, open or reject, and the rejected ones (ADR 0030).
 */
@Component({
  selector: 'app-recipes-page',
  standalone: true,
  imports: [ShowMoreComponent, SkeletonComponent, FoodImageComponent, ListPageComponent, MatButtonModule, MatIconModule, RouterLink],
  template: `
    <app-list-page heading="Recettes" addLabel="Ajouter une recette" [(query)]="search" (add)="create()">
      <div class="tabs" role="tablist" aria-label="État">
        @for (t of tabs; track t.value) {
          <button type="button" role="tab" class="tab" [class.is-on]="tab() === t.value" [attr.aria-selected]="tab() === t.value" (click)="select(t.value)">
            {{ t.label }}@if (t.value === 'suggested' && suggestedCount()) { <span class="count" [attr.aria-label]="suggestedCount() + ' en attente'">{{ suggestedCount() }}</span> }
          </button>
        }
      </div>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (tab() === 'suggested') {
        @if (loadingOther()) { <app-skeleton /> } @else {
          <p class="lo-help">Claude suggère des recettes faites des aliments de ta bibliothèque, d’après tes besoins. Accepte, ouvre-les pour les modifier, ou écarte-les avec une raison.</p>
          <div class="recipe-cards">
            @for (recipe of otherPage.items(); track recipe.id) {
              <article class="lo-card recipe-card">
                <a class="card-link" [routerLink]="['/recipes', recipe.id]">
                  <app-food-image [path]="'/food/recipes/' + recipe.id + '/image'" [hasImage]="recipe.hasImage" [version]="recipe.updatedAt"
                    [name]="recipe.name" width="100%" height="150px" />
                  <span class="recipe-card-body">
                    <span class="recipe-card-title">{{ recipe.name }}</span>
                    <span class="lo-muted">{{ meta(recipe) }}</span>
                    @if (dish(recipe); as p) { <span class="lo-muted lo-small">{{ p }}</span> }
                    @if (forLabel(recipe); as who) { <span class="lo-tags"><span class="lo-tag is-ok">{{ who }}</span></span> }
                    <span class="reason">{{ recipe.suggestion?.reason }}</span>
                  </span>
                </a>
                <div class="card-actions">
                  <button mat-flat-button type="button" [disabled]="busyId() === recipe.id" (click)="accept(recipe)"><mat-icon svgIcon="check" />Accepter</button>
                  <a mat-button [routerLink]="['/recipes', recipe.id]">Voir et modifier</a>
                  <button mat-button type="button" [disabled]="busyId() === recipe.id" (click)="reject(recipe)">Écarter</button>
                </div>
              </article>
            } @empty {
              <p class="lo-empty">Aucune suggestion en attente. Demande à Claude « propose-moi des recettes pour la semaine ».</p>
            }
          </div>
          <app-show-more [pager]="otherPage" />
        }
      } @else if (tab() === 'rejected') {
        @if (loadingOther()) { <app-skeleton /> } @else {
          <div class="lo-list">
            @for (recipe of otherPage.items(); track recipe.id) {
              <div class="lo-row rejected-row">
                <a class="lo-row-main" [routerLink]="['/recipes', recipe.id]">
                  <app-food-image [path]="'/food/recipes/' + recipe.id + '/image'" [hasImage]="recipe.hasImage" [version]="recipe.updatedAt"
                    [name]="recipe.name" width="48px" height="48px" />
                  <span class="lo-row-text"><span class="lo-row-title">{{ recipe.name }}</span>
                    <span class="lo-row-sub">Écartée{{ recipe.suggestion?.rejectedOn ? ' le ' + date(recipe.suggestion!.rejectedOn!) : '' }}{{ recipe.suggestion?.rejectReason ? ' — ' + recipe.suggestion!.rejectReason : '' }}</span></span>
                </a>
                <span class="row-actions">
                  <button mat-button type="button" [disabled]="busyId() === recipe.id" (click)="accept(recipe)">Accepter quand même</button>
                  <button mat-icon-button type="button" [disabled]="busyId() === recipe.id" (click)="remove(recipe)" aria-label="Supprimer" title="Supprimer"><mat-icon svgIcon="delete" /></button>
                </span>
              </div>
            } @empty {
              <p class="lo-empty">Aucune suggestion écartée.</p>
            }
          </div>
          <app-show-more [pager]="otherPage" />
        }
      } @else {
      @if (tags().length) {
        <div class="lo-chips" role="group" aria-label="Catégories">
          <button type="button" class="lo-filter-chip" [class.is-on]="!tag()" [attr.aria-pressed]="!tag()" (click)="tag.set('')">
            @if (!tag()) { <mat-icon svgIcon="check" /> }Toutes</button>
          @for (item of tags(); track item) {
            <button type="button" class="lo-filter-chip" [class.is-on]="tag() === item" [attr.aria-pressed]="tag() === item" (click)="tag.set(item)">
              @if (tag() === item) { <mat-icon svgIcon="check" /> }{{ item }}</button>
          }
        </div>
      }
      @if (loading()) {
        <app-skeleton />
      } @else if (!recipes().length) {
        <p class="lo-empty">Aucune recette pour le moment. Ajoute la première avec « Ajouter une recette ».</p>
      } @else if (!visible().length) {
        <p class="lo-empty">Aucune recette ne correspond à ce filtre.</p>
      } @else {
        <div class="recipe-cards">
          @for (recipe of page.items(); track recipe.id) {
            <a class="lo-card recipe-card" [routerLink]="['/recipes', recipe.id]">
              <app-food-image [path]="'/food/recipes/' + recipe.id + '/image'" [hasImage]="recipe.hasImage" [version]="recipe.updatedAt"
                [name]="recipe.name" width="100%" height="170px" />
              <span class="recipe-card-body">
                <span class="recipe-card-title">{{ recipe.name }}</span>
                <span class="lo-muted">{{ meta(recipe) }}</span>
                @if (recipe.tags.length) {
                  <span class="lo-tags">@for (item of recipe.tags; track item) { <span class="lo-tag">{{ item }}</span> }</span>
                }
                @if (cost(recipe); as summary) { <span class="lo-muted lo-small">{{ summary }}</span> }
              </span>
            </a>
          }
        </div>
        <app-show-more [pager]="page" />
      }
      }
    </app-list-page>
  `,
  styles: [`
    .tabs { display: flex; gap: 4px; overflow-x: auto; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .tab { display: inline-flex; align-items: center; gap: 6px; min-height: 48px; padding: 0 16px; border: 0; border-bottom: 3px solid transparent;
      background: transparent; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-title-small); white-space: nowrap; cursor: pointer; }
    .tab.is-on { border-bottom-color: var(--mat-sys-primary); color: var(--mat-sys-primary); }
    .count { display: inline-flex; min-width: 20px; height: 20px; align-items: center; justify-content: center; padding: 0 6px; border-radius: 10px;
      background: var(--mat-sys-primary); color: var(--mat-sys-on-primary); font: var(--mat-sys-label-small); font-weight: 700; }
    .card-link { display: flex; flex-direction: column; color: inherit; text-decoration: none; }
    .reason { color: var(--mat-sys-on-surface); font: var(--mat-sys-body-medium); }
    .card-actions { display: flex; flex-wrap: wrap; gap: 8px; margin-top: auto; padding: 0 16px 16px; }
    .rejected-row { flex-wrap: wrap; }
    .rejected-row .lo-row-main { flex: 1 1 260px; }
    .row-actions { display: flex; flex: 0 0 auto; align-items: center; gap: 4px; margin-left: auto; padding: 0 8px 8px; }
    .recipe-cards { display: grid; grid-template-columns: repeat(auto-fill, minmax(260px, 1fr)); gap: 16px; }
    .recipe-card { display: flex; flex-direction: column; color: var(--mat-sys-on-surface); }
    .recipe-card:hover { box-shadow: var(--mat-sys-level2); }
    .recipe-card ::ng-deep .lo-thumb { border-radius: 0; }
    .recipe-card-body { display: flex; flex-direction: column; gap: 8px; padding: 16px; }
    .recipe-card-title { font: var(--mat-sys-title-medium); }
  `],
})
export class RecipesPageComponent implements OnInit {
  private readonly api = inject(RecipesApiService)
  private readonly foodApi = inject(FoodApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly confirm = inject(ConfirmService)
  private readonly router = inject(Router)
  private readonly route = inject(ActivatedRoute)
  private readonly destroyRef = inject(DestroyRef)
  private loadedTab = false
  readonly tabs: { value: RecipeState, label: string }[] = [
    { value: 'library', label: 'Recettes' }, { value: 'suggested', label: 'Suggérées' }, { value: 'rejected', label: 'Écartées' },
  ]
  readonly tab = signal<RecipeState>(this.tabFrom(this.route.snapshot.queryParamMap.get('tab')))
  /** Suggested or rejected recipes, for the current tab. */
  readonly other = signal<RecipeDto[]>([])
  readonly loadingOther = signal(false)
  readonly suggestedCount = signal(0)
  readonly busyId = signal('')
  readonly foods = signal<FoodDto[]>([])
  readonly shownOther = computed(() => visibleRecipes(this.other(), this.search()))
  readonly otherPage = pager(() => this.shownOther(), () => [this.tab(), this.search()])
  readonly date = formatDate
  readonly recipes = signal<RecipeDto[]>([])
  readonly loading = signal(true)
  readonly error = signal('')
  readonly search = signal('')
  readonly tag = signal('')
  readonly tags = computed(() => recipeTags(this.recipes()))
  readonly visible = computed(() => visibleRecipes(this.recipes(), this.search(), this.tag()))
  readonly page = pager(() => this.visible(), () => [this.search(), this.tag()])
  readonly costs = signal<Map<string, RecipeCostDto>>(new Map())

  async ngOnInit(): Promise<void> {
    void this.loadCount()
    // The palette or a back link may change ?tab= while the page stays open.
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const tab = this.tabFrom(params.get('tab'))
      if (tab === this.tab() && this.loadedTab) return
      this.tab.set(tab)
      this.loadedTab = true
      if (tab !== 'library') void this.loadOther()
    })
    try {
      this.recipes.set(await firstValueFrom(this.api.list()))
      void this.loadCosts()
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    } finally {
      this.loading.set(false)
    }
  }

  /** Costs are secondary: a failure only hides them. */
  private async loadCosts(): Promise<void> {
    try {
      this.costs.set(new Map((await firstValueFrom(this.api.costs())).map(cost => [cost.recipeId, cost])))
    } catch {
      this.costs.set(new Map())
    }
  }

  cost(recipe: RecipeDto): string { return costSummary(this.costs().get(recipe.id)) }
  dish(recipe: RecipeDto): string { return this.foods().length ? dishSummary(recipeNutrition(recipe, this.foods()).cells) : '' }
  forLabel(recipe: RecipeDto): string { return suggestedForLabel(recipe.suggestion) }

  /** The address carries the tab; the query parameter subscription loads it. */
  select(tab: RecipeState): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: { tab: tab === 'library' ? null : tab }, replaceUrl: true })
  }

  async accept(recipe: RecipeDto): Promise<void> {
    await this.answer(recipe, async () => {
      const accepted = await firstValueFrom(this.api.accept(recipe.id))
      this.recipes.set([...this.recipes(), accepted].sort((a, b) => a.name.localeCompare(b.name, 'fr')))
      this.snack.open(`« ${recipe.name} » rangée dans tes recettes`, undefined, { duration: 4000 })
    })
  }

  async reject(recipe: RecipeDto): Promise<void> {
    const rejected = await firstValueFrom(openEditor<RejectRecipeDialogComponent, RecipeDto, RecipeDto>(this.dialog, RejectRecipeDialogComponent, recipe).afterClosed())
    if (!rejected) return
    this.other.set(this.other().filter(r => r.id !== recipe.id))
    this.suggestedCount.set(Math.max(0, this.suggestedCount() - 1))
    this.snack.open(`« ${recipe.name} » écartée`, undefined, { duration: 4000 })
  }

  async remove(recipe: RecipeDto): Promise<void> {
    if (!await this.confirm.ask({ message: `Supprimer « ${recipe.name} » ?`, confirmLabel: 'Supprimer', danger: true })) return
    await this.answer(recipe, async () => {
      await firstValueFrom(this.api.deleteSuggestion(recipe.id))
      this.snack.open(`« ${recipe.name} » supprimée`, undefined, { duration: 4000 })
    })
  }

  /** Runs an answer on one card; the card leaves its tab once answered. */
  private async answer(recipe: RecipeDto, action: () => Promise<void>): Promise<void> {
    this.busyId.set(recipe.id)
    try {
      await action()
      this.other.set(this.other().filter(r => r.id !== recipe.id))
      if (recipe.state === 'suggested') this.suggestedCount.set(Math.max(0, this.suggestedCount() - 1))
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.busyId.set('')
    }
  }

  private async loadOther(): Promise<void> {
    const tab = this.tab()
    this.loadingOther.set(true)
    try {
      const [recipes] = await Promise.all([firstValueFrom(this.api.list(tab)), this.loadFoods()])
      if (this.tab() === tab) this.other.set(recipes)
      this.error.set('')
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loadingOther.set(false) }
  }

  /** Foods give the calories of a suggestion; a failure only hides them. */
  private async loadFoods(): Promise<void> {
    if (this.foods().length) return
    try { this.foods.set(await firstValueFrom(this.foodApi.foods())) } catch { /* secondary */ }
  }

  private async loadCount(): Promise<void> {
    try { this.suggestedCount.set(await firstValueFrom(this.api.suggestedCount())) } catch { /* the badge is secondary */ }
  }

  private tabFrom(value: string | null): RecipeState {
    return value === 'suggested' || value === 'rejected' ? value : 'library'
  }

  meta(recipe: RecipeDto): string {
    return `${recipe.ingredients.length} ingrédient${recipe.ingredients.length > 1 ? 's' : ''} · ${recipe.durationMinutes} min`
  }

  async create(): Promise<void> {
    const recipe = await firstValueFrom(openEditor<RecipeEditorComponent, null, RecipeDto>(this.dialog, RecipeEditorComponent, null).afterClosed())
    if (recipe) await this.router.navigate(['/recipes', recipe.id])
  }
}
