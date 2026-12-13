import { BreakpointObserver } from '@angular/cdk/layout'
import { Component, computed, ElementRef, inject, OnDestroy, OnInit, signal } from '@angular/core'
import { toSignal } from '@angular/core/rxjs-interop'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { firstValueFrom, map } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { HANDSET_QUERY } from '@/app/shared/ui/breakpoints'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { MealDialogComponent, type MealDialogData, type MealDialogResult } from './meal-dialog.component'
import { PlanningApiService } from './planning-api.service'
import type { MealMoment, MealProfile, MealProposalDto, PlannedMealDto } from './planning.models'
import {
  addDays, type CalendarDay, calendarDay, clock, DAY_END, DAY_START, daysFrom, type DragMode, dragTarget, freeMoments, mealSummary, minutesOf,
  momentAt, mondayOf, pendingLabel, shownMeals, timeOf, topOf, weekTitle,
} from './planner-rules'
import { RulesDialogComponent } from './rules-dialog.component'

interface Drag { meal: PlannedMealDto, mode: DragMode, dx: number, dy: number, columnWidth: number, moved: boolean }

/** A finger must stay this long on a meal before it follows the finger; moving earlier scrolls the page instead. */
const LONG_PRESS_MS = 400
const LONG_PRESS_SLOP = 10

function localToday(): string {
  const now = new Date()
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`
}

/**
 * The Semainier (ADR 0035): a week calendar from 6:00 to 21:00 on the computer, one day at a time on the phone, drawn by quarter hours. A meal sits at its
 * time, as tall as its duration; it is dragged to another time or day (onto a taken moment, the two meals swap) and its top
 * or bottom edge changes its duration. Claude's proposed meals show in the waiting colour with a banner to accept or refuse
 * them all; each one opens to be accepted, edited then accepted, or refused. The planner rules open in a window.
 */
@Component({
  selector: 'app-week-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, SkeletonComponent],
  templateUrl: './week-page.component.html',
  styleUrl: './week-page.component.css',
})
export class WeekPageComponent implements OnInit, OnDestroy {
  private readonly api = inject(PlanningApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef)
  readonly phone = toSignal(inject(BreakpointObserver).observe(HANDSET_QUERY).pipe(map(state => state.matches)), { initialValue: false })

  readonly today = signal(localToday())
  /** First day shown: the Monday of the week on the computer, a day on the phone. */
  readonly first = signal(this.phone() ? localToday() : mondayOf(localToday()))
  readonly meals = signal<PlannedMealDto[]>([])
  readonly proposals = signal<MealProposalDto[]>([])
  readonly profiles = signal<MealProfile[]>([])
  readonly rules = signal('')
  readonly loading = signal(true)
  readonly error = signal('')
  readonly explain = signal(false)
  readonly drag = signal<Drag | null>(null)
  readonly now = signal(this.minutesNow())
  private timer: ReturnType<typeof setInterval> | undefined
  /** The click that ends a drag must not open the meal. */
  private justDragged = false
  private scrollPending = true
  private swipe: { x: number, y: number } | null = null

  /** Pixels per hour: on the phone one day is drawn tall enough to read a card and to place it by quarter hours (40 px each). */
  readonly hour = computed(() => this.phone() ? 160 : 64)
  readonly height = computed(() => (DAY_END - DAY_START) / 60 * this.hour())
  readonly days = computed<CalendarDay[]>(() => daysFrom(this.first(), this.phone() ? 1 : 7))
  readonly title = computed(() => this.phone() ? calendarDay(this.first()).label : weekTitle(this.first()))
  /** The phone's day strip: the seven days of the shown day's week. */
  readonly strip = computed(() => daysFrom(mondayOf(this.first()), 7))
  /** Lines and labels of the time column: every quarter hour on the phone, every hour on the computer. */
  readonly ticks = computed(() => {
    const step = this.phone() ? 15 : 60
    return Array.from({ length: (DAY_END - DAY_START) / step + 1 }, (_, i) => DAY_START + i * step)
  })
  readonly shown = computed(() => shownMeals(this.meals()))
  readonly pending = computed(() => this.meals().filter(m => m.state === 'pending'))
  readonly isCurrent = computed(() => this.days().some(d => d.date === this.today()))
  /** The proposals with a meal waiting in the days shown. */
  readonly banner = computed(() => this.proposals().filter(p => p.meals.some(m => m.state === 'pending')))
  readonly bannerCount = computed(() => this.banner().reduce((sum, p) => sum + p.meals.filter(m => m.state === 'pending').length, 0))

  ngOnInit(): void {
    firstValueFrom(this.api.profiles()).then(list => this.profiles.set(list), () => undefined)
    firstValueFrom(this.api.rules()).then(rules => this.rules.set(rules.text), () => undefined)
    void this.load()
    this.timer = setInterval(() => { this.now.set(this.minutesNow()); this.today.set(localToday()) }, 60_000)
  }

  ngOnDestroy(): void { clearInterval(this.timer) }

  async load(): Promise<void> {
    const days = this.days()
    this.error.set('')
    try {
      const [meals, proposals] = await Promise.all([
        firstValueFrom(this.api.meals(days[0]!.date, days[days.length - 1]!.date)),
        firstValueFrom(this.api.proposals()),
      ])
      this.meals.set(meals)
      this.proposals.set(proposals)
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally {
      this.loading.set(false)
      if (this.phone() && this.scrollPending) { this.scrollPending = false; setTimeout(() => this.scrollToAnchor(), 50) }
    }
  }

  /** On the phone, brings the current time (today) or the first meal of the day into view. */
  private scrollToAnchor(): void {
    const el = this.host.nativeElement
    el.querySelector('.now, .meal')?.scrollIntoView({ block: 'center' })
  }

  // Navigation

  shift(direction: number): void {
    this.scrollPending = true
    this.first.set(addDays(this.first(), direction * (this.phone() ? 1 : 7)))
    void this.load()
  }

  selectDay(date: string): void {
    this.scrollPending = true
    this.first.set(date)
    void this.load()
  }

  swipeStart(event: TouchEvent): void {
    const t = event.touches[0]
    this.swipe = event.touches.length === 1 && t && !this.drag() ? { x: t.clientX, y: t.clientY } : null
  }

  /** A quick horizontal swipe on the phone goes to the next or previous day. */
  swipeEnd(event: TouchEvent): void {
    const start = this.swipe, t = event.changedTouches[0]
    this.swipe = null
    if (!start || !t || this.drag() || this.justDragged) return
    const dx = t.clientX - start.x, dy = t.clientY - start.y
    if (Math.abs(dx) > 70 && Math.abs(dy) < 50) this.shift(dx < 0 ? 1 : -1)
  }

  thisWeek(): void {
    this.scrollPending = true
    this.first.set(this.phone() ? this.today() : mondayOf(this.today()))
    void this.load()
  }

  // Calendar

  mealsOf(day: string): PlannedMealDto[] { return this.shown().filter(m => m.date === day) }
  freeOf(day: string) { return freeMoments(day, this.shown()) }
  top(minutes: number): number { return topOf(minutes, this.hour()) }
  clock = clock
  summary(meal: PlannedMealDto) { return mealSummary(meal, this.profiles()) }
  startOf(meal: PlannedMealDto): number { return minutesOf(meal.start) }
  range(meal: PlannedMealDto): string { return `${clock(minutesOf(meal.start))} – ${clock(minutesOf(meal.end))}` }
  nowShown(day: string): boolean { return day === this.today() && this.now() >= DAY_START && this.now() <= DAY_END }

  /** Where the dragged meal is drawn while it moves. */
  ghost(meal: PlannedMealDto): { top: number, height: number, shift: number } | null {
    const drag = this.drag()
    if (!drag?.moved || drag.meal.id !== meal.id) return null
    const target = this.target(drag)
    return { top: this.top(target.start), height: target.duration / 60 * this.hour(), shift: target.dayShift * drag.columnWidth }
  }

  private target(drag: Drag) {
    const index = this.days().findIndex(d => d.date === drag.meal.date)
    return dragTarget(minutesOf(drag.meal.start), drag.meal.durationMinutes, drag.mode, Math.round(drag.dx / drag.columnWidth), drag.dy,
      this.hour(), index, this.days().length)
  }

  armed(meal: PlannedMealDto): boolean { const d = this.drag(); return !!d && d.meal.id === meal.id }

  /**
   * Mouse: the meal follows the pointer at once. Finger: only after a long press (a short vibration tells it is held), so that
   * a swipe on a meal still scrolls the page; once held, the page no longer scrolls and the meal follows the finger.
   */
  startDrag(event: PointerEvent, meal: PlannedMealDto, mode: DragMode): void {
    if (event.button !== 0) return
    if (mode !== 'move') event.stopPropagation()
    const touch = event.pointerType === 'touch'
    const column = (event.currentTarget as HTMLElement).closest('.day-col')!.getBoundingClientRect()
    const x = event.clientX, y = event.clientY
    let held = !touch
    let timer: ReturnType<typeof setTimeout> | undefined
    if (held) this.drag.set({ meal, mode, dx: 0, dy: 0, columnWidth: column.width, moved: false })
    else timer = setTimeout(() => {
      held = true
      navigator.vibrate?.(15)
      this.drag.set({ meal, mode, dx: 0, dy: 0, columnWidth: column.width, moved: false })
    }, LONG_PRESS_MS)
    const block = (e: TouchEvent) => { if (held && e.cancelable) e.preventDefault() }
    const end = () => {
      clearTimeout(timer)
      window.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', up)
      window.removeEventListener('pointercancel', cancel)
      window.removeEventListener('touchmove', block)
    }
    const move = (e: PointerEvent) => {
      const dx = e.clientX - x, dy = e.clientY - y
      if (!held) { if (Math.abs(dx) + Math.abs(dy) > LONG_PRESS_SLOP) end(); return }
      const current = this.drag()
      if (current) this.drag.set({ ...current, dx, dy, moved: current.moved || Math.abs(dx) + Math.abs(dy) > 5 })
    }
    const up = () => {
      const wasHeld = held
      end()
      const drag = this.drag()
      if (drag?.moved) {
        this.justDragged = true
        setTimeout(() => { this.justDragged = false })
        void this.drop(drag)
      } else {
        // A long press released without moving must not open the meal.
        if (touch && wasHeld) { this.justDragged = true; setTimeout(() => { this.justDragged = false }, 400) }
        this.drag.set(null)
      }
    }
    const cancel = () => { end(); this.drag.set(null) }
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
    window.addEventListener('pointercancel', cancel)
    // Registered now, while the finger is down: a touchmove listener added later cannot stop the scroll.
    window.addEventListener('touchmove', block, { passive: false })
  }

  private async drop(drag: Drag): Promise<void> {
    const target = this.target(drag)
    const date = addDays(drag.meal.date, target.dayShift)
    const unchanged = date === drag.meal.date && target.start === minutesOf(drag.meal.start) && target.duration === drag.meal.durationMinutes
    if (unchanged) { this.drag.set(null); return }
    const swapped = drag.meal.state === 'planned' && this.shown().some(m => m.id !== drag.meal.id && m.state === 'planned' && m.date === date
      && m.moment === momentAt(target.start))
    // Shown at once; the server swaps the other meal if the moment is taken.
    this.meals.update(list => list.map(m => m.id === drag.meal.id
      ? { ...m, date, start: timeOf(target.start), end: timeOf(target.start + target.duration), durationMinutes: target.duration, moment: momentAt(target.start) }
      : m))
    this.drag.set(null)
    try {
      await firstValueFrom(this.api.move(drag.meal.id, { date, start: timeOf(target.start), durationMinutes: target.duration }))
      this.snack.open(drag.mode === 'move'
        ? `Déplacé à ${clock(target.start)}${swapped ? ' ; échangé avec le repas qui y était' : ''}`
        : `Repas de ${clock(target.start)} à ${clock(target.start + target.duration)}`, undefined, { duration: 3000 })
    } catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
    await this.load()
  }

  // Windows and decisions

  open(meal: PlannedMealDto | null, date: string, moment: MealMoment): void {
    if (this.drag() || this.justDragged) return
    const days = daysFrom(addDays(mondayOf(date), -7), 21)
    const ref = openEditor<MealDialogComponent, MealDialogData, MealDialogResult>(this.dialog, MealDialogComponent,
      { meal, date, moment, days, profiles: this.profiles(), draggable: !this.phone() })
    ref.afterClosed().subscribe(result => {
      if (!result) return
      const left = this.pending().filter(m => m.id !== meal?.id).length
      this.snack.open(result.message + (meal?.state === 'pending' && left ? ` · ${pendingLabel(left)}` : ''), undefined, { duration: 3000 })
      void this.load()
    })
  }

  async decideAll(accept: boolean): Promise<void> {
    try {
      for (const proposal of this.banner()) await firstValueFrom(this.api.decide(proposal.id, accept))
      this.snack.open(accept ? 'Repas acceptés' : 'Repas refusés', undefined, { duration: 3000 })
    } catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
    await this.load()
  }

  openRules(): void {
    const ref = openEditor<RulesDialogComponent, string, string>(this.dialog, RulesDialogComponent, this.rules())
    ref.afterClosed().subscribe(text => {
      if (text === undefined) return
      this.rules.set(text)
      this.snack.open('Règles enregistrées', undefined, { duration: 3000 })
    })
  }

  private minutesNow(): number { const d = new Date(); return d.getHours() * 60 + d.getMinutes() }
}
