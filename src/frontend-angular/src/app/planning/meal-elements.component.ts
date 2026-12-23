import { Component, computed, inject, input, OnDestroy, OnInit, output, signal } from '@angular/core'
import { NgTemplateOutlet } from '@angular/common'
import { FormsModule } from '@angular/forms'
import { MatAutocompleteModule, type MatAutocompleteSelectedEvent } from '@angular/material/autocomplete'
import { MatButtonModule } from '@angular/material/button'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatMenuModule } from '@angular/material/menu'
import { MatSelectModule } from '@angular/material/select'
import { firstValueFrom } from 'rxjs'
import { COST_TAGS, costDetail, costOfElements, costText, elementAmount, shortPrice, splitText } from './meal-prices'
import { PlanningApiService } from './planning-api.service'
import type { DishUseDto, ElementKind, FoodChoice, MealElementCostDto, MealElementDto, PlannedMealDto, RecipeChoice } from './planning.models'
import { cookedOn, type DishDraft, dishDraft, dishesLeft, dishOfRecipe, dishStatus, elementDraft, type ElementDraft, elementInput, KINDS, type MealDraft,
  measureOf, minutesOf, momentAt, type PlannedDish, quantityOf, roleLabel, ROLES, scaleDish, shareLabel, SHARES, slotLabel, UNITS } from './planner-rules'

/** What « Ajouter un plat » offers: a dish with something left, a recipe to copy, or a new dish by its name. */
type DishChoice = { planned: PlannedDish } | { recipe: RecipeChoice } | { create: string }

/**
 * What is eaten at a meal (ADR 0049): foods with their quantity and dishes that keep their name, whose window opens on the
 * ingredients of the whole dish (halved, doubled, changed) and the share eaten here. A free text and « À choisir » stay possible.
 * Each line shows its price (ADR 0047), refreshed while the meal is edited. The draft given is edited in place.
 */
@Component({
  selector: 'app-meal-elements',
  standalone: true,
  imports: [FormsModule, MatAutocompleteModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatMenuModule, MatSelectModule, NgTemplateOutlet],
  template: `
    <div class="lo-field-group">
      <span class="lo-field-label">Au menu</span>
      <span class="lo-help">Les quantités sont pour tous les présents, en poids cru sauf aliment noté cuit.</span>
      <div class="menu">
        @for (e of draft().elements; track e; let i = $index) {
          <div class="line" role="group" [attr.aria-label]="nameOf(e)">
            <div class="line-head">
              <button type="button" class="toggle" [attr.aria-expanded]="isOpen(e)" (click)="toggle(e)">
                @if (e.kind !== 'food') { <mat-icon [svgIcon]="kindIcon(e.kind)" class="kind" aria-hidden="true" /> }
                <span class="names"><span class="name" [class.is-dish]="e.dish">{{ nameOf(e) }}</span><span class="sub">{{ subOf(e, i) }}</span></span>
                <mat-icon [svgIcon]="isOpen(e) ? 'keyboard_arrow_up' : 'keyboard_arrow_down'" aria-hidden="true" />
              </button>
              @if (e.kind === 'food') { <ng-container [ngTemplateOutlet]="quantity" [ngTemplateOutletContext]="{ $implicit: e, change: foodMeasured(e) }" /> }
              <button mat-icon-button type="button" [attr.aria-label]="'Retirer ' + nameOf(e)" (click)="remove(i)"><mat-icon svgIcon="close" /></button>
            </div>
            @if (isOpen(e)) {
              <div class="details">
                @if (e.dish; as dish) {
                  @if (!dish.recipeId) {
                    <mat-form-field appearance="outline" subscriptSizing="dynamic">
                      <mat-label>Nom du plat</mat-label>
                      <input matInput maxlength="200" [(ngModel)]="dish.name" (ngModelChange)="dish.changed = true" />
                    </mat-form-field>
                  }
                  <div class="cook">
                    <strong>{{ cooked(e) ? 'Cuisiné ' + cooked(e) : 'À cuisiner' }}, plat entier</strong>
                    <button mat-stroked-button type="button" aria-label="Diviser le plat par deux" [disabled]="!dish.ingredients.length" (click)="scale(e, 0.5)">÷ 2</button>
                    <button mat-flat-button type="button" aria-label="Doubler le plat" [disabled]="!dish.ingredients.length" (click)="scale(e, 2)">× 2</button>
                  </div>
                  @for (ing of dish.ingredients; track ing; let n = $index) {
                    <div class="ingredient">
                      <span class="ingredient-name">{{ ing.name }}</span>
                      <ng-container [ngTemplateOutlet]="quantity" [ngTemplateOutletContext]="{ $implicit: ing, change: dishChanged(e) }" />
                      <button mat-icon-button type="button" [attr.aria-label]="'Retirer ' + ing.name + ' du plat'" (click)="removeIngredient(e, n)"><mat-icon svgIcon="close" /></button>
                    </div>
                  }
                  <mat-form-field appearance="outline" subscriptSizing="dynamic">
                    <mat-label>Ajouter un ingrédient</mat-label>
                    <input matInput maxlength="200" [(ngModel)]="ingredientQuery" [matAutocomplete]="ingredientList" (keydown.enter)="$event.preventDefault()" />
                    <mat-autocomplete #ingredientList="matAutocomplete" autoActiveFirstOption [displayWith]="blank" (optionSelected)="addIngredient(e, $event)">
                      @for (f of foodChoices(ingredientQuery); track f.id) { <mat-option [value]="f">{{ f.name }}</mat-option> }
                    </mat-autocomplete>
                  </mat-form-field>
                  <div class="eaten">
                    <strong>Mangé à ce repas</strong>
                    <div class="lo-chips" role="group" aria-label="Mangé à ce repas">
                      @for (s of shares; track s.value) {
                        <button type="button" class="lo-filter-chip" [class.is-on]="e.share === s.value" [attr.aria-pressed]="e.share === s.value" [attr.aria-label]="s.name"
                          (click)="setShare(e, s.value)">{{ s.label }}</button>
                      }
                    </div>
                    <span class="lo-help" role="status">{{ statusOf(e) }}</span>
                  </div>
                } @else if (e.kind === 'text') {
                  <mat-form-field appearance="outline" subscriptSizing="dynamic">
                    <mat-label>Texte</mat-label>
                    <input matInput maxlength="200" placeholder="Ex. omelette" [(ngModel)]="e.text" (ngModelChange)="estimateLost(e)" />
                  </mat-form-field>
                  <mat-form-field appearance="outline" subscriptSizing="dynamic">
                    <mat-label>Remplacer par un aliment</mat-label>
                    <input matInput maxlength="200" [(ngModel)]="replaceQuery" [matAutocomplete]="replaceList" (keydown.enter)="$event.preventDefault()" />
                    <mat-autocomplete #replaceList="matAutocomplete" autoActiveFirstOption [displayWith]="blank" (optionSelected)="specify(e, $event)">
                      @for (f of foodChoices(replaceQuery); track f.id) { <mat-option [value]="f">{{ f.name }}</mat-option> }
                    </mat-autocomplete>
                  </mat-form-field>
                } @else if (e.kind === 'choose') {
                  <mat-form-field appearance="outline" subscriptSizing="dynamic">
                    <mat-label>Indication</mat-label>
                    <input matInput maxlength="200" placeholder="Ex. un légume du frigo" [(ngModel)]="e.text" />
                  </mat-form-field>
                }
                @if (!e.dish) {
                  <mat-form-field appearance="outline" subscriptSizing="dynamic">
                    <mat-label>Rôle</mat-label>
                    <mat-select [(ngModel)]="e.role" [required]="e.kind === 'choose'">
                      @if (e.kind !== 'choose') { <mat-option value="">Sans rôle</mat-option> }
                      @for (r of roles; track r.id) { <mat-option [value]="r.id">{{ r.label }}</mat-option> }
                    </mat-select>
                  </mat-form-field>
                }
                <div class="ready">
                  <button type="button" class="lo-filter-chip" [class.is-on]="e.ready" [attr.aria-pressed]="e.ready" (click)="e.ready = !e.ready">
                    <mat-icon [svgIcon]="e.ready ? 'check' : 'kitchen'" />Déjà prêt</button>
                  @if (e.ready) {
                    <mat-form-field appearance="outline" subscriptSizing="dynamic" class="grow">
                      <mat-label>Précision</mat-label>
                      <input matInput maxlength="200" placeholder="Ex. batch du dimanche" [(ngModel)]="e.readyNote" />
                    </mat-form-field>
                  }
                </div>
                @if (costs()[i]; as c) {
                  <div class="price" [attr.data-source]="c.source">
                    <span class="price-tag"><mat-icon [svgIcon]="tags[c.source].icon" />{{ tags[c.source].label }}</span>
                    <strong class="price-amount">{{ amount(c) }}</strong>
                    <span class="price-detail">{{ detail(e, c) }}</span>
                  </div>
                }
                @if (e.kind === 'food' && e.foodId) {
                  <button mat-button type="button" class="price-action" (click)="foodOpened.emit(e.foodId)"><mat-icon svgIcon="sell" />{{ costs()[i]?.source === 'computed' ? 'Changer de produit de référence' : 'Voir les prix de l’aliment' }}</button>
                }
              </div>
            }
          </div>
        }
        <div class="add">
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Ajouter un aliment</mat-label>
            <input matInput maxlength="200" [(ngModel)]="foodQuery" [matAutocomplete]="foodList" (keydown.enter)="$event.preventDefault()" />
            <mat-autocomplete #foodList="matAutocomplete" autoActiveFirstOption [displayWith]="blank" (optionSelected)="addFood($event)">
              @for (f of foodChoices(foodQuery); track f.id) { <mat-option [value]="f">{{ f.name }}</mat-option> }
            </mat-autocomplete>
          </mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Ajouter un plat</mat-label>
            <input matInput maxlength="200" [(ngModel)]="dishQuery" [matAutocomplete]="dishList" (keydown.enter)="$event.preventDefault()" />
            <mat-autocomplete #dishList="matAutocomplete" autoActiveFirstOption [displayWith]="blank" (optionSelected)="addDish($event)">
              @if (plannedChoices(dishQuery); as planned) {
                @if (planned.length) {
                  <mat-optgroup label="Déjà prévus">
                    @for (p of planned; track p.dish.id) { <mat-option [value]="{ planned: p }">{{ p.dish.name }} <span class="option-note">{{ leftOf(p) }}</span></mat-option> }
                  </mat-optgroup>
                }
              }
              @if (recipeChoices(dishQuery); as found) {
                @if (found.length) {
                  <mat-optgroup label="Mes recettes">
                    @for (r of found; track r.id) { <mat-option [value]="{ recipe: r }">{{ r.name }}</mat-option> }
                  </mat-optgroup>
                }
              }
              @if (typed(dishQuery); as name) { <mat-option [value]="{ create: name }">Ajouter « {{ name }} » sans recette</mat-option> }
            </mat-autocomplete>
          </mat-form-field>
        </div>
      </div>
      <div class="lo-chips" role="group" aria-label="Ajouter autre chose">
        <button type="button" class="lo-filter-chip" (click)="add('text')"><mat-icon svgIcon="add" />Texte libre</button>
        <button type="button" class="lo-filter-chip" (click)="add('choose')"><mat-icon svgIcon="add" />À choisir</button>
      </div>
      @if (totalText()) {
        <div class="total" aria-live="polite">
          <span class="total-line"><span>Prix du repas</span><strong>{{ totalText() }}</strong></span>
          @if (split()) { <span class="lo-help">{{ split() }}</span> }
          <span class="lo-help">Le prix compte ce qui est mangé à ce repas, pas le paquet ni le plat entier.</span>
        </div>
      }
    </div>

    <ng-template #quantity let-line let-change="change">
      <mat-form-field appearance="outline" subscriptSizing="dynamic" class="quantity">
        <input matInput inputmode="decimal" maxlength="9" [attr.aria-label]="'Quantité, ' + line.name" [(ngModel)]="line.quantity" (ngModelChange)="change()" />
        <button matSuffix mat-button type="button" class="unit" [attr.aria-label]="'Unité, ' + line.name + ' : ' + line.unit" [matMenuTriggerFor]="unitMenu"
          [matMenuTriggerData]="{ line, change }">{{ line.unit }}</button>
      </mat-form-field>
    </ng-template>
    <mat-menu #unitMenu="matMenu">
      <ng-template matMenuContent let-line="line" let-change="change">
        @for (u of units; track u) { <button mat-menu-item type="button" (click)="line.unit = u; change()">{{ u }}</button> }
      </ng-template>
    </mat-menu>
  `,
  styles: [`
    .menu { border: 1px solid var(--mat-sys-outline-variant); border-radius: 12px; overflow: hidden; background: var(--mat-sys-surface-container-lowest); }
    .line { border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .line-head { display: flex; align-items: center; gap: 4px; padding-right: 4px; }
    .toggle { flex: 1 1 auto; min-width: 0; display: flex; align-items: center; gap: 8px; min-height: 60px; padding: 6px 0 6px 12px; border: 0;
      background: transparent; color: var(--mat-sys-on-surface); font: var(--mat-sys-body-large); text-align: left; cursor: pointer; }
    .toggle mat-icon { flex: none; }
    .kind { color: var(--mat-sys-primary); }
    .names { flex: 1 1 auto; min-width: 0; display: flex; flex-direction: column; overflow-wrap: break-word; }
    .name.is-dish { font-weight: 600; }
    .sub { font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .quantity { flex: 0 0 124px; }
    .quantity input { text-align: right; }
    .unit { min-width: 0; padding: 0 8px; margin-right: 4px; }
    .details { display: flex; flex-direction: column; gap: 10px; padding: 12px; background: var(--mat-sys-surface-container-low); }
    .cook { display: flex; align-items: center; gap: 8px; }
    .cook strong { flex: 1 1 0; min-width: 0; }
    .ingredient { display: flex; align-items: center; gap: 4px; margin-right: -8px; }
    .ingredient-name { flex: 1 1 auto; min-width: 0; overflow-wrap: break-word; }
    .eaten { display: flex; flex-direction: column; gap: 6px; }
    .eaten .lo-filter-chip { flex: 1 1 0; justify-content: center; }
    .ready { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
    .grow { flex: 1 1 200px; }
    .add { display: flex; flex-wrap: wrap; gap: 8px; padding: 12px; }
    .add mat-form-field { flex: 1 1 200px; }
    .option-note { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .price { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; }
    .price-tag { display: inline-flex; align-items: center; gap: 4px; padding: 2px 8px; border-radius: 8px; font: var(--mat-sys-label-small);
      background: var(--mat-sys-surface-container-high); color: var(--mat-sys-on-surface-variant); }
    .price-tag mat-icon { width: 14px; height: 14px; }
    .price[data-source='computed'] .price-tag { background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); }
    .price[data-source='estimated'] .price-tag { background: var(--mat-sys-tertiary-container); color: var(--mat-sys-on-tertiary-container); }
    .price-amount { white-space: nowrap; }
    .price-detail { flex: 1 1 200px; font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .price-action { align-self: flex-start; margin-left: -12px; }
    .total { display: flex; flex-direction: column; gap: 2px; padding: 12px; border-radius: 12px; background: var(--mat-sys-surface-container-high); }
    .total-line { display: flex; justify-content: space-between; gap: 8px; font: var(--mat-sys-title-medium); }
  `],
})
export class MealElementsComponent implements OnInit, OnDestroy {
  private readonly api = inject(PlanningApiService)
  readonly draft = input.required<MealDraft>()
  readonly meal = input<PlannedMealDto | null>(null)
  /** The meals of the days around, without this one: their dishes may have something left. */
  readonly nearby = input<PlannedMealDto[]>([])
  readonly foodOpened = output<string>()
  readonly roles = ROLES
  readonly units = UNITS
  readonly shares = SHARES
  readonly tags = COST_TAGS
  private readonly recipes = signal<RecipeChoice[]>([])
  private readonly foods = signal<FoodChoice[]>([])
  private readonly open = signal<ReadonlySet<ElementDraft>>(new Set())
  private readonly left = computed(() => dishesLeft(this.nearby()))
  /** The price of each element, in the order of the draft; null while it is not known yet. */
  readonly costs = signal<(MealElementCostDto | null)[]>([])
  private readonly total = computed(() => costOfElements(this.costs()))
  readonly totalText = computed(() => costText(this.total()))
  readonly split = computed(() => this.total().estimated > 0 ? splitText(this.total(), 0) : '')
  private pricing: ReturnType<typeof setTimeout> | undefined
  private pricingRun = 0
  foodQuery = ''
  dishQuery = ''
  ingredientQuery = ''
  replaceQuery = ''

  ngOnInit(): void {
    this.costs.set(this.meal()?.elements.map((e: MealElementDto) => e.cost) ?? [])
    firstValueFrom(this.api.recipes()).then(list => this.recipes.set(list), () => undefined)
    firstValueFrom(this.api.foods()).then(list => this.foods.set(list), () => undefined)
  }

  ngOnDestroy(): void { clearTimeout(this.pricing); this.pricingRun++ }

  // Lines

  kindIcon(kind: ElementKind): string { return KINDS.find(k => k.id === kind)!.icon }
  nameOf(e: ElementDraft): string {
    if (e.dish) return e.dish.name || 'Plat sans nom'
    return e.kind === 'food' ? e.name : e.kind === 'text' ? e.text || 'Texte libre' : 'À choisir'
  }
  subOf(e: ElementDraft, index: number): string {
    const cost = this.costs()[index]
    const cooked = this.cooked(e)
    const ready = cooked ? `déjà prêt (cuisiné ${cooked})` : e.ready ? `déjà prêt${e.readyNote ? ` (${e.readyNote})` : ''}` : ''
    if (e.kind === 'choose') return [[roleLabel(e.role).toLowerCase(), e.text].filter(Boolean).join(', '), ready].filter(Boolean).join(' · ') || 'Dis quel rôle'
    return [[e.dish ? shareLabel(e.share) : '', ready].filter(Boolean).join(', '), cost ? shortPrice(cost) : ''].filter(Boolean).join(' · ')
  }
  isOpen(e: ElementDraft): boolean { return this.open().has(e) }
  toggle(e: ElementDraft, open = !this.isOpen(e)): void {
    this.ingredientQuery = this.replaceQuery = ''
    this.open.set(new Set(open ? [e] : []))
  }
  add(kind: ElementKind, values: Partial<ElementDraft> = {}, open = true): void {
    const element = { ...elementDraft(kind), ...values }
    this.draft().elements.push(element)
    this.costs.update(list => [...list, null])
    if (open) this.toggle(element, true)
    this.reprice()
  }
  remove(index: number): void {
    this.draft().elements.splice(index, 1)
    this.costs.update(list => list.filter((_, i) => i !== index))
    this.reprice()
  }

  // Adding

  /** An autocomplete picked from goes back to empty. */
  readonly blank = (value: unknown): string => typeof value === 'string' ? value : ''
  /** The query of an autocomplete holds the picked option until it is emptied. */
  typed(query: unknown): string { return typeof query === 'string' ? query.trim() : '' }
  private matching<T extends { name: string }>(list: T[], query: unknown): T[] {
    const text = this.typed(query).toLocaleLowerCase('fr')
    return list.filter(c => c.name.toLocaleLowerCase('fr').includes(text)).slice(0, 30)
  }
  foodChoices(query: unknown): FoodChoice[] { return this.matching(this.foods().filter(f => !f.archived), query) }
  recipeChoices(query: unknown): RecipeChoice[] { return this.matching(this.recipes(), query) }
  plannedChoices(query: unknown): PlannedDish[] {
    const text = this.typed(query).toLocaleLowerCase('fr')
    return this.left().filter(p => p.dish.name.toLocaleLowerCase('fr').includes(text) && !this.draft().elements.some(e => e.dish?.id === p.dish.id))
  }
  leftOf(p: PlannedDish): string { return `${slotLabel(p.uses[0]!, this.draft().date)}, reste : ${shareLabel(p.left).toLowerCase()}` }

  addFood(event: MatAutocompleteSelectedEvent): void {
    const food = event.option.value as FoodChoice
    this.foodQuery = ''
    this.add('food', { foodId: food.id, name: food.name, unit: food.unit }, false)
  }
  addDish(event: MatAutocompleteSelectedEvent): void {
    const choice = event.option.value as DishChoice
    this.dishQuery = ''
    if ('planned' in choice) this.add('dish', { dish: dishDraft(choice.planned.dish), share: SHARES.some(s => s.value === choice.planned.left) ? choice.planned.left : null })
    else this.add('dish', { share: 1, dish: 'recipe' in choice ? dishOfRecipe(choice.recipe, this.foods())
      : { id: null, recipeId: null, name: choice.create, ingredients: [], changed: true } })
  }
  /** Turns a free text into a food picked by hand; nothing is matched by name. */
  specify(e: ElementDraft, event: MatAutocompleteSelectedEvent): void {
    const food = event.option.value as FoodChoice
    this.replaceQuery = ''
    Object.assign(e, { kind: 'food', foodId: food.id, name: food.name, unit: food.unit, text: '' })
    this.estimateLost(e)
  }

  // Dishes

  private slot() {
    const { date, start } = this.draft()
    return { date, moment: momentAt(start ? minutesOf(start) : 0) }
  }
  private usesOf(dish: DishDraft): DishUseDto[] {
    if (!dish.id) return []
    const known = this.meal()?.dishUses.filter(u => u.dishId === dish.id) ?? []
    return known.length ? known : this.left().find(p => p.dish.id === dish.id)?.uses ?? []
  }
  cooked(e: ElementDraft): string { return e.dish ? cookedOn(this.usesOf(e.dish), this.slot()) : '' }
  statusOf(e: ElementDraft): string { return dishStatus(e.share, this.usesOf(e.dish!), this.slot()) }
  scale(e: ElementDraft, factor: number): void { scaleDish(e.dish!, factor); this.estimateLost(e) }
  setShare(e: ElementDraft, share: number): void { if (e.share !== share) { e.share = share; this.estimateLost(e) } }
  removeIngredient(e: ElementDraft, index: number): void { e.dish!.ingredients.splice(index, 1); this.dishChanged(e)() }
  addIngredient(e: ElementDraft, event: MatAutocompleteSelectedEvent): void {
    const food = event.option.value as FoodChoice
    this.ingredientQuery = ''
    e.dish!.ingredients.push({ foodId: food.id, name: food.name, quantity: '', unit: food.unit })
    this.dishChanged(e)()
  }

  // Prices (ADR 0047)

  amount(cost: MealElementCostDto): string { return elementAmount(cost) }
  detail(e: ElementDraft, cost: MealElementCostDto): string {
    const { quantity, unit } = measureOf(e)
    return costDetail({ kind: e.kind, share: e.share, quantity: quantity ?? null, unit: unit ?? null, estimateNote: e.estimateNote }, cost)
  }
  /** The element is another one, or another quantity: Claude's estimate no longer says anything of it. */
  estimateLost(e: ElementDraft): void { e.estimatedCost = null; e.estimateNote = null; this.reprice() }
  readonly foodMeasured = (e: ElementDraft) => () => { if (quantityOf(e.quantity) !== null) this.estimateLost(e); else this.reprice() }
  readonly dishChanged = (e: ElementDraft) => () => { e.dish!.changed = true; this.estimateLost(e) }

  private reprice(): void {
    clearTimeout(this.pricing)
    const run = ++this.pricingRun
    this.pricing = setTimeout(() => {
      const elements = this.draft().elements.map(elementInput)
      if (!elements.length) return
      // Without an answer (offline), the prices shown would be those of the former draft: none is better.
      firstValueFrom(this.api.mealPrices(elements)).then(costs => { if (run === this.pricingRun) this.costs.set(costs) },
        () => { if (run === this.pricingRun) this.costs.set(elements.map(() => null)) })
    }, 400)
  }
}
