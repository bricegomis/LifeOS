import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { DayService } from '@/app/core/navigation/day.service'
import { UsagesService } from '@/app/core/usages/usages.service'
import { MEAL_WINDOW } from '@/app/shared/meal-window'
import { type MealLine, mealLines, type TodayMeal } from './today-meals'

/**
 * The meal of now or the next one, to know what to prepare, then the one after it (ADR 0021, ADR 0035). Nothing to tick: a meal
 * counts as eaten. A tap opens its window, where a meal of today is changed or noted « pas pris »; the day's other meals are folded.
 */
@Component({
  selector: 'app-next-meal',
  standalone: true,
  imports: [MatButtonModule, MatIconModule],
  template: `
    @if (lines(); as l) {
      @if (l.next || l.others.length) {
        <section class="meals" aria-label="Repas">
          @if (l.next; as m) {
            <div class="lo-list">
              <button type="button" class="lo-row lo-row-main next" [disabled]="opening()" (click)="open(m)">
                <mat-icon svgIcon="restaurant" />
                <span class="lo-row-text"><span class="when">{{ m.now ? m.when : 'Prochain repas · ' + m.when }}</span>
                  <strong class="title">{{ m.title }}</strong><span class="lo-row-sub">{{ m.sub }}</span></span>
                <mat-icon svgIcon="edit" class="edit" />
              </button>
              @if (l.then; as t) {
                <button type="button" class="lo-row lo-row-main then" [disabled]="opening()" (click)="open(t)">
                  <span class="lo-row-text"><span class="lo-row-sub">Ensuite · {{ t.when }}</span><span class="lo-row-title">{{ t.title }}</span></span>
                </button>
              }
            </div>
          }
          @if (l.others.length) {
            <button mat-button type="button" class="toggle" [attr.aria-expanded]="othersOpen()" (click)="othersOpen.set(!othersOpen())">
              <mat-icon svgIcon="chevron_right" [class.open]="othersOpen()" />Autres repas du jour ({{ l.others.length }})</button>
            @if (othersOpen()) {
              <div class="lo-list">
                @for (m of l.others; track m.id) {
                  <button type="button" class="lo-row lo-row-main then" [disabled]="opening()" (click)="open(m)">
                    <span class="lo-row-text"><span class="lo-row-title" [class.is-skipped]="m.skipped">{{ m.title }}</span>
                      <span class="lo-row-sub">{{ m.sub }} · {{ m.when }}</span></span>
                    @if (m.skipped) { <span class="lo-tag is-off">Pas pris</span> }
                  </button>
                }
              </div>
            }
          }
        </section>
      }
    }
  `,
  styles: [`
    :host { display: block; }
    :host:not(:has(.meals)) { display: none; }
    .meals { display: flex; flex-direction: column; gap: 4px; }
    .lo-row-main { width: 100%; cursor: pointer; font: inherit; }
    .lo-row-main:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; border-radius: 12px; }
    .next { background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); }
    .next:hover { background: color-mix(in srgb, var(--mat-sys-on-primary-container) 8%, var(--mat-sys-primary-container)); }
    .next mat-icon { flex: none; }
    .next .edit { width: 20px; height: 20px; }
    .next .lo-row-text { gap: 2px; }
    .next .lo-row-sub { color: inherit; }
    .when { font: var(--mat-sys-label-large); }
    .title { font: var(--mat-sys-title-medium); font-weight: 600; }
    .then { min-height: 56px; }
    .next + .then { padding-left: 56px; }
    .is-skipped { color: var(--mat-sys-on-surface-variant); text-decoration: line-through; }
    .toggle { align-self: flex-start; }
    .toggle mat-icon { transition: transform .15s; } .toggle mat-icon.open { transform: rotate(90deg); }
  `],
})
export class NextMealComponent implements OnInit {
  private readonly api = inject(LifeosApiService)
  private readonly day = inject(DayService)
  private readonly usages = inject(UsagesService)
  private readonly snack = inject(MatSnackBar)
  private readonly window = inject(MEAL_WINDOW)
  private readonly destroyRef = inject(DestroyRef)
  private readonly meals = signal<TodayMeal[] | null>(null)
  private readonly now = signal(new Date())
  private readonly time = computed(() => new Intl.DateTimeFormat('fr-FR', { timeZone: 'Europe/Paris', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(this.now()))
  readonly lines = computed(() => this.meals() ? mealLines(this.meals()!, this.day.today(), this.time()) : null)
  readonly opening = signal(false)
  readonly othersOpen = signal(false)

  constructor() { this.day.onReload(() => { this.now.set(new Date()); return this.load() }) }

  async ngOnInit(): Promise<void> {
    // The next meal moves on while the page stays open.
    const timer = setInterval(() => this.now.set(new Date()), 60_000)
    this.destroyRef.onDestroy(() => clearInterval(timer))
    await this.load()
  }

  async open(meal: MealLine): Promise<void> {
    if (this.opening()) return
    this.opening.set(true)
    let changed = false
    try { changed = await this.window(meal) }
    catch (error) { this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 }) }
    finally { this.opening.set(false) }
    if (changed) await this.load()
  }

  private async load(): Promise<void> {
    const off = this.usages.off()
    if (off.has('food') || off.has('planning')) return
    const today = this.day.today()
    const tomorrow = new Date(Date.parse(`${today}T00:00:00Z`) + 86_400_000).toISOString().slice(0, 10)
    try { this.meals.set(await firstValueFrom(this.api.get<TodayMeal[]>('/planning/meals', { from: today, to: tomorrow }))) }
    catch (error) { this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 }) }
  }
}
