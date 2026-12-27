import { BreakpointObserver } from '@angular/cdk/layout'
import { Component, computed, ElementRef, inject, OnInit, signal } from '@angular/core'
import { toSignal } from '@angular/core/rxjs-interop'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { firstValueFrom, map } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { DayService } from '@/app/core/navigation/day.service'
import { parisToday } from '@/app/core/paris-day'
import { HANDSET_QUERY } from '@/app/shared/ui/breakpoints'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { openMealDialog } from './meal-dialog.component'
import { addDays, mealSummary, mondayOf, weekList, weekTitle } from './planner-rules'
import { PlanningApiService } from './planning-api.service'
import type { MealMoment, MealProfile, PlannedMealDto, WorkdayDto } from './planning.models'
import { PlanningTabsComponent } from './planning-tabs.component'
import { mainWorkdays, workdayChoice } from './workday-rules'

const SHORT: Record<MealMoment, string> = { breakfast: 'Matin', lunch: 'Midi', dinner: 'Soir' }

/** The week's meals as a list, names only (ADR 0035): the whole week at a glance on the phone; a tap opens the meal window. */
@Component({
  selector: 'app-meals-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, PlanningTabsComponent, SkeletonComponent],
  template: `
    <div class="lo-page">
      <app-planning-tabs />
      <header class="nav">
        <button mat-icon-button type="button" (click)="shift(-1)" aria-label="Semaine précédente"><mat-icon svgIcon="chevron_left" /></button>
        <h1 class="lo-bar-title">{{ title() }}</h1>
        <button mat-icon-button type="button" (click)="shift(1)" aria-label="Semaine suivante"><mat-icon svgIcon="chevron_right" /></button>
        @if (!isCurrent()) { <button mat-button type="button" (click)="thisWeek()">Cette semaine</button> }
      </header>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (loading()) {
        <app-skeleton />
      } @else {
        @for (d of days(); track d.day.date) {
          <section class="day" [class.is-today]="d.day.date === today()" [attr.aria-label]="d.day.label">
            <h2>{{ d.day.label }}@if (workday(d.day.date); as w) { <span class="workday"><mat-icon [svgIcon]="w.icon" />{{ w.label }}</span> }</h2>
            <div class="lo-list">
              @for (r of d.rows; track r.moment.id) {
                <button type="button" class="meal" [class.is-pending]="r.meal?.state === 'pending'" [class.is-skipped]="r.meal?.skipped"
                  [class.is-empty]="!r.meal || r.meal.nothing" (click)="open(r.meal, d.day.date, r.moment.id)">
                  <span class="moment">{{ short[r.moment.id] }}</span>
                  @if (r.meal; as meal) {
                    <span class="title">{{ titleOf(meal) }}</span>
                    @if (meal.state === 'pending') { <mat-icon svgIcon="star_shine" aria-label="Proposé par Claude" /> }
                    @if (meal.skipped) { <span class="sr-note">pas pris</span> }
                  } @else {
                    <span class="title"><mat-icon svgIcon="add" />Ajouter</span>
                  }
                </button>
              }
            </div>
          </section>
        }
      }
    </div>
  `,
  styles: `
    .lo-page { gap: 8px; }
    .nav { display: flex; align-items: center; gap: 4px; }
    .nav h1 { margin: 0 4px; }
    .day { margin: 0; scroll-margin-top: 8px; }
    h2 { display: flex; align-items: center; justify-content: space-between; margin: 0 0 2px; font: var(--mat-sys-title-small); }
    h2::first-letter { text-transform: uppercase; }
    .day.is-today h2 { color: var(--mat-sys-primary); }
    .day.is-today .lo-list { border-color: var(--mat-sys-primary); }
    .workday { display: inline-flex; align-items: center; gap: 4px; font: var(--mat-sys-label-medium); color: var(--mat-sys-on-surface-variant); }
    mat-icon { flex: none; width: 16px; height: 16px; }
    .meal { display: flex; width: 100%; min-height: 34px; align-items: center; gap: 12px; padding: 4px 12px; border: 0; cursor: pointer;
      background: transparent; color: var(--mat-sys-on-surface); font: var(--mat-sys-body-medium); text-align: left; }
    .meal + .meal { border-top: 1px solid var(--mat-sys-outline-variant); }
    .moment { flex: 0 0 44px; font: var(--mat-sys-label-medium); color: var(--mat-sys-on-surface-variant); }
    .title { flex: 1 1 auto; min-width: 0; }
    .meal.is-empty .title { color: var(--mat-sys-on-surface-variant); }
    .meal.is-skipped .title { text-decoration: line-through; color: var(--mat-sys-on-surface-variant); }
    .title mat-icon { margin-right: 4px; vertical-align: text-bottom; }
    .meal.is-pending { background: var(--mat-sys-tertiary-container); color: var(--mat-sys-on-tertiary-container); }
    .meal.is-pending .moment { color: inherit; }
    .sr-note { font: var(--mat-sys-label-small); color: var(--mat-sys-on-surface-variant); }
  `,
})
export class MealsPageComponent implements OnInit {
  private readonly api = inject(PlanningApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef)
  readonly phone = toSignal(inject(BreakpointObserver).observe(HANDSET_QUERY).pipe(map(state => state.matches)), { initialValue: false })
  readonly today = inject(DayService).today
  readonly monday = signal(mondayOf(parisToday()))
  readonly meals = signal<PlannedMealDto[]>([])
  readonly profiles = signal<MealProfile[]>([])
  readonly workdays = signal(new Map<string, WorkdayDto>())
  readonly loading = signal(true)
  readonly error = signal('')
  readonly title = computed(() => weekTitle(this.monday()))
  readonly isCurrent = computed(() => this.monday() === mondayOf(this.today()))
  readonly days = computed(() => weekList(this.monday(), this.meals()))
  readonly short = SHORT
  private scrollPending = true

  constructor() { inject(DayService).onReload(() => this.load()) }

  ngOnInit(): void {
    firstValueFrom(this.api.profiles()).then(list => this.profiles.set(list), () => undefined)
    void this.load()
  }

  async load(): Promise<void> {
    const monday = this.monday()
    this.error.set('')
    try {
      const [meals, workdays] = await Promise.all([
        firstValueFrom(this.api.meals(monday, addDays(monday, 6))),
        firstValueFrom(this.api.workdays(monday, addDays(monday, 6))),
      ])
      if (monday !== this.monday()) return
      this.meals.set(meals)
      this.workdays.set(mainWorkdays(workdays))
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    this.loading.set(false)
    // Mid-week, the page opens on today.
    if (this.scrollPending && this.isCurrent()) setTimeout(() => this.host.nativeElement.querySelector('.day.is-today')?.scrollIntoView({ block: 'start' }))
    this.scrollPending = false
  }

  shift(direction: number): void { this.show(addDays(this.monday(), direction * 7)) }
  thisWeek(): void { this.show(mondayOf(this.today())) }

  private show(monday: string): void {
    this.scrollPending = true
    this.monday.set(monday)
    void this.load()
  }

  titleOf(meal: PlannedMealDto): string { return mealSummary(meal, this.profiles()).title }
  workday(day: string) {
    const status = this.workdays().get(day)
    return status ? workdayChoice(status.status) : null
  }

  open(meal: PlannedMealDto | null, date: string, moment: MealMoment): void {
    openMealDialog(this.dialog, { meal, date, moment, profiles: this.profiles(), draggable: false }).afterClosed().subscribe(result => {
      if (!result) return
      this.snack.open(result.message, undefined, { duration: 3000 })
      void this.load()
    })
  }
}
