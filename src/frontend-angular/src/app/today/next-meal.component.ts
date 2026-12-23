import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { DayService } from '@/app/core/navigation/day.service'
import { parisClock } from '@/app/core/paris-day'
import { UsagesService } from '@/app/core/usages/usages.service'
import { MEAL_WINDOW } from '@/app/shared/meal-window'
import { type MealLine, mealLines, type TodayMeal } from './today-meals'

/**
 * The meal of now or the next one, to know what to prepare (ADR 0021, ADR 0035). Nothing to tick: a meal counts as eaten. A tap opens
 * its window, where a meal of today is changed or noted « pas pris »; the other meals of today and tomorrow are folded.
 */
@Component({
  selector: 'app-next-meal',
  standalone: true,
  imports: [MatIconModule],
  template: `
    @if (lines(); as l) {
      @if (l.next || l.others.length) {
        <section class="meals" aria-label="Repas">
          @if (l.next; as m) {
            <button type="button" class="next" [disabled]="opening()" (click)="open(m)">
              <span class="when">{{ m.when }}</span><strong class="main">{{ m.main }}</strong>
              @if (m.rest) { <span class="rest">{{ m.rest }}</span> }
            </button>
          }
          @if (l.others.length) {
            <button type="button" class="toggle" [attr.aria-expanded]="othersOpen()" (click)="othersOpen.set(!othersOpen())">
              Les autres repas<mat-icon svgIcon="keyboard_arrow_down" [class.open]="othersOpen()" /></button>
            @if (othersOpen()) {
              <div class="others">
                @for (m of l.others; track m.id) {
                  <button type="button" class="other" [disabled]="opening()" (click)="open(m)">
                    <span class="hour">{{ m.short }}</span>
                    <span class="what" [class.is-skipped]="m.skipped">{{ m.main }}{{ m.rest ? ' · ' + m.rest : '' }}</span>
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
    .meals { overflow: hidden; border-radius: 24px; background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    button { width: 100%; border: 0; background: transparent; color: inherit; text-align: left; }
    button:hover { background: color-mix(in srgb, var(--mat-sys-on-secondary-container) 6%, transparent); }
    button:focus-visible { outline-offset: -3px; border-radius: 24px; }
    .next { display: flex; flex-direction: column; gap: 4px; padding: 18px; }
    .next:not(:last-child) { padding-bottom: 10px; }
    .when { font-weight: 600; }
    .main { font-size: 20px; font-weight: 700; line-height: 1.25; text-wrap: pretty; }
    .toggle { display: flex; min-height: 44px; align-items: center; gap: 4px; padding: 0 18px 4px; font-weight: 600; }
    .toggle mat-icon { width: 20px; height: 20px; transition: transform .15s; } .toggle mat-icon.open { transform: rotate(180deg); }
    .others { padding-bottom: 10px; }
    .other { display: flex; min-height: 44px; align-items: baseline; gap: 12px; padding: 10px 18px; }
    .hour { flex: 0 0 84px; font-weight: 600; }
    .what { min-width: 0; flex: 1 1 auto; }
    .is-skipped { text-decoration: line-through; }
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
  private readonly time = computed(() => parisClock(this.now()))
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
