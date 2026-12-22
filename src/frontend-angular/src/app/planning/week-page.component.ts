import { BreakpointObserver } from '@angular/cdk/layout'
import { Component, computed, ElementRef, inject, input, OnDestroy, OnInit, signal } from '@angular/core'
import { toSignal } from '@angular/core/rxjs-interop'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { Router, RouterLink } from '@angular/router'
import { UsagesService } from '@/app/core/usages/usages.service'
import { firstValueFrom, map } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { HANDSET_QUERY } from '@/app/shared/ui/breakpoints'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { sportIcon } from '@/app/shared/ui/sport-icons'
import { MealDialogComponent, type MealDialogData, type MealDialogResult } from './meal-dialog.component'
import { type GarminLine, PlanningApiService } from './planning-api.service'
import type {
  ExtraSessionDto, MealMoment, MealProfile, MealProposalDto, PlannedMealDto, PlannedSessionDto, PlannerSportWeekDto, RoutineChoice, SportChoice, TemplateChoice,
  WorkdayDto,
} from './planning.models'
import {
  addDays, type CalendarDay, calendarDay, clock, DAY_END, DAY_START, daysFrom, type DragMode, dragTarget, freeMoments, mealSummary, minutesOf,
  momentAt, mondayOf, pendingLabel, shownMeals, STEP, timeOf, topOf, weekTitle,
} from './planner-rules'
import { RulesDialogComponent } from './rules-dialog.component'
import { SessionDialogComponent, type SessionDialogData, type SessionDialogResult } from './session-dialog.component'
import {
  DEFAULT_SESSION_DURATION, DEFAULT_SESSION_START, dayNote, discomfortText, extraMeta, extraRange, extraSlot, extraTitle, goalLine, isDraggable,
  isShown, lanes, parisMinutes, sessionIcon, sessionMeta, sessionSlot, sessionTitle, STATE_LABELS,
} from './session-rules'
import { WeekSportStripComponent } from './week-sport-strip.component'
import { WorkdayDialogComponent, type WorkdayDialogData, type WorkdayDialogResult } from './workday-dialog.component'
import { isAwayDay, mainWorkdays, workdayChoice, workdayTitle } from './workday-rules'

/** A meal, a planned sport session or a done session « en plus » drawn in a day column, side by side with the blocks whose times overlap. */
interface Block {
  kind: 'meal' | 'session' | 'extra'
  id: string
  date: string
  start: number
  duration: number
  col: number
  cols: number
  meal?: PlannedMealDto
  session?: PlannedSessionDto
  extra?: ExtraSessionDto
}

interface Drag { block: Block, mode: DragMode, dx: number, dy: number, columnWidth: number, moved: boolean }

/** The 15-minute ghost under the pointer, or the range pulled to create a session (computer). */
interface Ghost { date: string, from: number, to: number }

/** A finger must stay this long on a block before it follows the finger; moving earlier scrolls the page instead. */
const LONG_PRESS_MS = 400
const LONG_PRESS_SLOP = 10

function localToday(): string {
  const now = new Date()
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`
}

const parisDay = new Intl.DateTimeFormat('fr-CA', { timeZone: 'Europe/Paris' })

/**
 * The Semainier (ADR 0035, ADR 0036): a week calendar from 6:00 to 21:00 on the computer, one day at a time on the phone, drawn by
 * quarter hours. Meals and the main profile's sport sessions sit at their time, side by side when they overlap (a warning on
 * both); a block is dragged to another time or day and its top or bottom edge changes its duration. A click on an empty time, or
 * a pull over the duration, adds a session (computer); « + » adds one on the phone. A session shows its state (prévue, faite —
 * by Garmin, a typed session, a routine pass or by hand —, à valider, pas faite, proposée), the sport really done when Garmin
 * took over, and the days still bothered after a session are pink. The goals of the week show done / planned / proposed.
 * Claude's proposals (meals and sessions) show in the waiting colour with a banner to accept or refuse them all.
 */
@Component({
  selector: 'app-week-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink, SkeletonComponent, WeekSportStripComponent],
  templateUrl: './week-page.component.html',
  styleUrl: './week-page.component.css',
})
export class WeekPageComponent implements OnInit, OnDestroy {
  private readonly api = inject(PlanningApiService)
  private readonly dialog = inject(MatDialog)
  private readonly usages = inject(UsagesService)
  /** The planner holds meals and sessions: each part goes with its usage (ADR 0043). */
  readonly food = computed(() => !this.usages.off().has('food'))
  readonly sport = computed(() => !this.usages.off().has('sport'))
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef)
  readonly phone = toSignal(inject(BreakpointObserver).observe(HANDSET_QUERY).pipe(map(state => state.matches)), { initialValue: false })

  readonly today = signal(localToday())
  /** First day shown: the Monday of the week on the computer, a day on the phone. */
  readonly first = signal(this.phone() ? localToday() : mondayOf(localToday()))
  /** `?date=2026-12-15`: the day to open on, as the calendar feed's links give it (ADR 0037). */
  readonly date = input<string>()
  readonly meals = signal<PlannedMealDto[]>([])
  readonly sessions = signal<PlannedSessionDto[]>([])
  readonly proposals = signal<MealProposalDto[]>([])
  readonly sportWeek = signal<PlannerSportWeekDto | null>(null)
  /** The main profile's status per day of the week (ADR 0039). */
  readonly workdays = signal(new Map<string, WorkdayDto>())
  readonly profiles = signal<MealProfile[]>([])
  readonly sports = signal<SportChoice[]>([])
  readonly templates = signal<TemplateChoice[]>([])
  readonly routines = signal<RoutineChoice[]>([])
  readonly garmin = signal<GarminLine | null>(null)
  readonly rules = signal('')
  readonly loading = signal(true)
  readonly error = signal('')
  readonly explain = signal(false)
  readonly drag = signal<Drag | null>(null)
  readonly ghostSlot = signal<Ghost | null>(null)
  readonly now = signal(this.minutesNow())
  private timer: ReturnType<typeof setInterval> | undefined
  /** The click that ends a drag must not open the block. */
  private justDragged = false
  private pulling = false
  private scrollPending = true
  private swipe: { x: number, y: number } | null = null

  /** Pixels per hour: on the phone one day is drawn tall enough to read a card and to place it by quarter hours (40 px each). */
  readonly hour = computed(() => this.phone() ? 160 : 64)
  readonly height = computed(() => (DAY_END - DAY_START) / 60 * this.hour())
  readonly days = computed<CalendarDay[]>(() => daysFrom(this.first(), this.phone() ? 1 : 7))
  readonly monday = computed(() => mondayOf(this.first()))
  readonly title = computed(() => this.phone() ? calendarDay(this.first()).label : weekTitle(this.first()))
  /** The phone's day strip: the seven days of the shown day's week. */
  readonly strip = computed(() => daysFrom(this.monday(), 7))
  /** Lines and labels of the time column: every quarter hour on the phone, every hour on the computer. */
  readonly ticks = computed(() => {
    const step = this.phone() ? 15 : 60
    return Array.from({ length: (DAY_END - DAY_START) / step + 1 }, (_, i) => DAY_START + i * step)
  })
  readonly shown = computed(() => this.food() ? shownMeals(this.meals()) : [])
  readonly shownSessions = computed(() => this.sport() ? this.sessions().filter(isShown) : [])
  readonly pending = computed(() => this.food() ? this.meals().filter(m => m.state === 'pending') : [])
  readonly isCurrent = computed(() => this.days().some(d => d.date === this.today()))

  /** Every block of a day, meals and sessions, with its lane. */
  readonly blocks = computed(() => {
    const byDay = new Map<string, Block[]>()
    const add = (block: Omit<Block, 'col' | 'cols'>) => {
      const list = byDay.get(block.date) ?? []
      list.push({ ...block, col: 0, cols: 1 })
      byDay.set(block.date, list)
    }
    for (const meal of this.shown()) add({ kind: 'meal', id: meal.id, date: meal.date, start: minutesOf(meal.start), duration: meal.durationMinutes, meal })
    for (const session of this.shownSessions()) {
      const slot = sessionSlot(session)
      add({ kind: 'session', id: session.id, date: session.date, start: slot.start, duration: slot.duration, session })
    }
    // Done sessions that validate no planned one: read-only, at their real time.
    for (const extra of this.sport() ? this.sportWeek()?.extraSessions ?? [] : []) {
      const slot = extraSlot(extra)
      add({ kind: 'extra', id: extra.id, date: extra.date, start: slot.start, duration: slot.duration, extra })
    }
    for (const list of byDay.values()) {
      const placed = lanes(list.map(b => ({ id: `${b.kind}:${b.id}`, start: b.start, duration: b.duration })))
      for (const block of list) Object.assign(block, placed.get(`${block.kind}:${block.id}`))
    }
    return byDay
  })

  // Proposals: meals and sessions together

  readonly banner = computed(() => this.proposals()
    .map(p => ({ ...p, meals: this.food() ? p.meals : [], sessions: this.sport() ? p.sessions : [] }))
    .filter(p => p.meals.some(m => m.state === 'pending') || p.sessions.some(s => s.state === 'pending')))
  readonly bannerMeals = computed(() => this.banner().reduce((sum, p) => sum + p.meals.filter(m => m.state === 'pending').length, 0))
  readonly bannerSessions = computed(() => this.banner().reduce((sum, p) => sum + p.sessions.filter(s => s.state === 'pending').length, 0))
  readonly bannerTitle = computed(() => {
    const parts = []
    if (this.bannerMeals()) parts.push(`${this.bannerMeals()} repas`)
    if (this.bannerSessions()) parts.push(`${this.bannerSessions()} séance${this.bannerSessions() > 1 ? 's' : ''}`)
    return `Claude propose ${parts.join(' et ')}`
  })
  /** The first day of a waiting proposal, when none of its items is in the days shown. */
  readonly proposalDay = computed(() => {
    const dates = this.banner().flatMap(p => [...p.meals.filter(m => m.state === 'pending'), ...p.sessions.filter(s => s.state === 'pending')].map(i => i.date)).sort()
    const shown = new Set(this.days().map(d => d.date))
    return dates.length && !dates.some(d => shown.has(d)) ? dates[0]! : null
  })

  // Sport of the week

  readonly goals = computed(() => (this.sportWeek()?.goals ?? []).map(goalLine))
  readonly toValidate = computed(() => this.sessions().filter(s => s.state === 'tovalidate' && s.date >= this.monday() && s.date <= addDays(this.monday(), 6)).length)
  readonly garminText = computed(() => {
    const g = this.garmin()
    if (!g || g.state === 'never') return ''
    const last = g.lastSuccessAt ? `Dernière synchro ${this.when(g.lastSuccessAt)}` : 'Pas encore synchronisé'
    return g.nextSyncAt ? `${last} · prochaine ${this.when(g.nextSyncAt)}` : last
  })

  ngOnInit(): void {
    const date = this.date()
    if (date && /^\d{4}-\d{2}-\d{2}$/.test(date)) this.first.set(this.phone() ? date : mondayOf(date))
    firstValueFrom(this.api.profiles()).then(list => this.profiles.set(list), () => undefined)
    firstValueFrom(this.api.rules()).then(rules => this.rules.set(rules.text), () => undefined)
    firstValueFrom(this.api.sports()).then(list => this.sports.set(list), () => undefined)
    firstValueFrom(this.api.templates()).then(list => this.templates.set(list), () => undefined)
    firstValueFrom(this.api.routines()).then(list => this.routines.set(list), () => undefined)
    firstValueFrom(this.api.garmin()).then(line => this.garmin.set(line), () => undefined)
    void this.load()
    this.timer = setInterval(() => { this.now.set(this.minutesNow()); this.today.set(localToday()) }, 60_000)
  }

  ngOnDestroy(): void { clearInterval(this.timer) }

  async load(): Promise<void> {
    const days = this.days(), monday = this.monday()
    this.error.set('')
    try {
      // Sessions are read for the whole week: the goals strip counts those to validate even when the phone shows one day.
      const [meals, sessions, proposals, sportWeek, workdays] = await Promise.all([
        firstValueFrom(this.api.meals(days[0]!.date, days[days.length - 1]!.date)),
        firstValueFrom(this.api.sessions(monday, addDays(monday, 6))),
        firstValueFrom(this.api.proposals()),
        firstValueFrom(this.api.sportWeek(monday)).catch(() => null),
        firstValueFrom(this.api.workdays(monday, addDays(monday, 6))),
      ])
      this.meals.set(meals)
      this.sessions.set(sessions)
      this.proposals.set(proposals)
      this.sportWeek.set(sportWeek)
      this.workdays.set(mainWorkdays(workdays))
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally {
      this.loading.set(false)
      if (this.phone() && this.scrollPending) { this.scrollPending = false; setTimeout(() => this.scrollToAnchor(), 50) }
    }
  }

  /** On the phone, brings the current time (today) or the first block of the day into view. */
  private scrollToAnchor(): void {
    this.host.nativeElement.querySelector('.now, .block')?.scrollIntoView({ block: 'center' })
  }

  // Navigation

  shift(direction: number): void {
    this.scrollPending = true
    this.first.set(addDays(this.first(), direction * (this.phone() ? 1 : 7)))
    void this.load()
  }

  selectDay(date: string): void {
    this.scrollPending = true
    this.first.set(this.phone() ? date : mondayOf(date))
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

  blocksOf(day: string): Block[] { return this.blocks().get(day) ?? [] }
  freeOf(day: string) { return this.food() ? freeMoments(day, this.shown()) : [] }
  top(minutes: number): number { return topOf(minutes, this.hour()) }
  clock = clock
  summary(meal: PlannedMealDto) { return mealSummary(meal, this.profiles()) }
  range(block: Block): string { return `${clock(block.start)} – ${clock(block.start + block.duration)}` }
  nowShown(day: string): boolean { return day === this.today() && this.now() >= DAY_START && this.now() <= DAY_END }
  sessionTitle = sessionTitle
  sessionMeta = sessionMeta
  extraTitle = extraTitle
  extraMeta = extraMeta
  extraRange = extraRange
  extraIcon(extra: ExtraSessionDto): string { return sportIcon(extra.sport) }
  stateLabel(session: PlannedSessionDto): string { return STATE_LABELS[session.state] }
  sessionIcon(session: PlannedSessionDto): string { return sessionIcon(session, sportIcon) }
  isDraggable(block: Block): boolean { return block.kind === 'meal' || (block.kind === 'session' && isDraggable(block.session!)) }
  /** A planned or proposed session overlapping a meal, and the meal it overlaps, carry the warning. */
  warns(block: Block): boolean {
    if (block.kind === 'meal') return block.meal!.sessionOverlaps.some(id => this.shownSessions().some(s => s.id === id && s.state === 'planned'))
    if (block.kind === 'extra') return false
    const s = block.session!
    return (s.state === 'planned' || s.state === 'pending') && s.mealOverlaps.length > 0
  }
  sessionsOf(day: string): PlannedSessionDto[] { return this.shownSessions().filter(s => s.date === day) }
  noteOf(day: string): string { return dayNote(this.sessionsOf(day)) }
  soreOf(day: string): string { return !this.sport() ? '' : discomfortText((this.sportWeek()?.discomfort ?? []).filter(d => d.date === day)) }
  workdayOf(day: string): WorkdayDto | undefined { return this.workdays().get(day) }
  isAway(day: string): boolean { return isAwayDay(this.workdayOf(day)) }
  workdayIcon(workday: WorkdayDto): string { return workdayChoice(workday.status).icon }
  workdayLabel(workday: WorkdayDto): string { return workdayChoice(workday.status).label }
  workdayTitle(workday: WorkdayDto): string { return workdayTitle(workday) }

  /** Sets, changes or removes the day's status (ADR 0039); Claude reads it, nothing else changes on the page. */
  openWorkday(day: string): void {
    const ref = openEditor<WorkdayDialogComponent, WorkdayDialogData, WorkdayDialogResult>(this.dialog, WorkdayDialogComponent,
      { date: day, label: calendarDay(day).label, current: this.workdayOf(day) ?? null })
    ref.afterClosed().subscribe(result => {
      if (!result) return
      const next = new Map(this.workdays())
      if (result.workday) next.set(day, result.workday); else next.delete(day)
      this.workdays.set(next)
      this.snack.open(result.workday ? `${this.workdayLabel(result.workday)} noté` : 'Statut retiré', undefined, { duration: 3000 })
    })
  }

  soreTitle(day: string): string {
    const list = (this.sportWeek()?.discomfort ?? []).filter(d => d.date === day)
    return list.map(d => `Gêne après ${d.sportLabel.toLowerCase()} : ${d.zoneLabels.join(', ').toLowerCase()}, ${d.maxIntensity}/10`
      + (d.preventedTraining ? ', empêche de s’entraîner' : '')).join(' ; ')
  }

  /** Lane geometry: a lone block takes the whole column, overlapping ones share it. */
  left(block: Block): string { return `calc(${block.col * 100 / block.cols}% + 3px)` }
  width(block: Block): string { return `calc(${100 / block.cols}% - 6px)` }

  /** Where the dragged block is drawn while it moves. */
  ghost(block: Block): { top: number, height: number, shift: number } | null {
    const drag = this.drag()
    if (!drag?.moved || drag.block.id !== block.id || drag.block.kind !== block.kind) return null
    const target = this.target(drag)
    return { top: this.top(target.start), height: target.duration / 60 * this.hour(), shift: target.dayShift * drag.columnWidth }
  }

  private target(drag: Drag) {
    const index = this.days().findIndex(d => d.date === drag.block.date)
    return dragTarget(drag.block.start, drag.block.duration, drag.mode, Math.round(drag.dx / drag.columnWidth), drag.dy,
      this.hour(), index, this.days().length)
  }

  armed(block: Block): boolean { const d = this.drag(); return !!d && d.block.id === block.id && d.block.kind === block.kind }
  heightOf(block: Block): number { return (this.ghost(block)?.height ?? block.duration / 60 * this.hour()) }

  /**
   * Mouse: the block follows the pointer at once. Finger: only after a long press (a short vibration tells it is held), so that
   * a swipe on a block still scrolls the page; once held, the page no longer scrolls and the block follows the finger.
   */
  startDrag(event: PointerEvent, block: Block, mode: DragMode): void {
    if (event.button !== 0) return
    if (mode !== 'move') event.stopPropagation()
    if (!this.isDraggable(block)) return
    const touch = event.pointerType === 'touch'
    const column = (event.currentTarget as HTMLElement).closest('.day-col')!.getBoundingClientRect()
    const x = event.clientX, y = event.clientY
    let held = !touch
    let timer: ReturnType<typeof setTimeout> | undefined
    if (held) this.drag.set({ block, mode, dx: 0, dy: 0, columnWidth: column.width, moved: false })
    else timer = setTimeout(() => {
      held = true
      navigator.vibrate?.(15)
      this.drag.set({ block, mode, dx: 0, dy: 0, columnWidth: column.width, moved: false })
    }, LONG_PRESS_MS)
    const blockScroll = (e: TouchEvent) => { if (held && e.cancelable) e.preventDefault() }
    const end = () => {
      clearTimeout(timer)
      window.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', up)
      window.removeEventListener('pointercancel', cancel)
      window.removeEventListener('touchmove', blockScroll)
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
        // A long press released without moving must not open the block.
        if (touch && wasHeld) { this.justDragged = true; setTimeout(() => { this.justDragged = false }, 400) }
        this.drag.set(null)
      }
    }
    const cancel = () => { end(); this.drag.set(null) }
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
    window.addEventListener('pointercancel', cancel)
    // Registered now, while the finger is down: a touchmove listener added later cannot stop the scroll.
    window.addEventListener('touchmove', blockScroll, { passive: false })
  }

  private async drop(drag: Drag): Promise<void> {
    const target = this.target(drag), block = drag.block
    const date = addDays(block.date, target.dayShift)
    if (date === block.date && target.start === block.start && target.duration === block.duration) { this.drag.set(null); return }
    const request = { date, start: timeOf(target.start), durationMinutes: target.duration }
    const moved = { date, start: timeOf(target.start), end: timeOf(target.start + target.duration), durationMinutes: target.duration }
    let message: string
    if (block.kind === 'meal') {
      const meal = block.meal!
      const swapped = meal.state === 'planned' && this.shown().some(m => m.id !== meal.id && m.state === 'planned' && m.date === date
        && m.moment === momentAt(target.start))
      // Shown at once; the server swaps the other meal if the moment is taken.
      this.meals.update(list => list.map(m => m.id === meal.id ? { ...m, ...moved, moment: momentAt(target.start) } : m))
      message = drag.mode === 'move'
        ? `Déplacé à ${clock(target.start)}${swapped ? ' ; échangé avec le repas qui y était' : ''}`
        : `Repas de ${clock(target.start)} à ${clock(target.start + target.duration)}`
    } else {
      this.sessions.update(list => list.map(s => s.id === block.id ? { ...s, ...moved } : s))
      message = drag.mode === 'move' ? `Séance déplacée à ${clock(target.start)}` : `Séance de ${clock(target.start)} à ${clock(target.start + target.duration)}`
    }
    this.drag.set(null)
    try {
      if (block.kind === 'meal') await firstValueFrom(this.api.move(block.id, request))
      else await firstValueFrom(this.api.moveSession(block.id, request))
      this.snack.open(message, undefined, { duration: 3000 })
    } catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
    await this.load()
  }

  // Creating a session on the computer: hover shows a 15-minute ghost, a click adds 45 minutes there, a pull sets the duration

  private slotAt(event: PointerEvent): number {
    const rect = (event.currentTarget as HTMLElement).getBoundingClientRect()
    const minutes = DAY_START + Math.floor((event.clientY - rect.top) / this.hour() * 60 / STEP) * STEP
    return Math.max(DAY_START, Math.min(DAY_END - STEP, minutes))
  }

  hoverSlot(date: string, event: PointerEvent): void {
    if (!this.sport() || this.pulling || this.drag() || event.pointerType === 'touch') return
    const at = this.slotAt(event), g = this.ghostSlot()
    if (!g || g.date !== date || g.from !== at) this.ghostSlot.set({ date, from: at, to: at + STEP })
  }

  leaveSlot(): void { if (!this.pulling) this.ghostSlot.set(null) }

  pullSlot(date: string, event: PointerEvent): void {
    if (!this.sport() || event.button !== 0 || event.pointerType === 'touch') return
    event.preventDefault()
    const layer = event.currentTarget as HTMLElement
    const origin = this.slotAt(event)
    let moved = false
    this.pulling = true
    this.ghostSlot.set({ date, from: origin, to: origin + STEP })
    const at = (e: PointerEvent) => {
      const rect = layer.getBoundingClientRect()
      const minutes = DAY_START + Math.floor((e.clientY - rect.top) / this.hour() * 60 / STEP) * STEP
      return Math.max(DAY_START, Math.min(DAY_END - STEP, minutes))
    }
    const move = (e: PointerEvent) => {
      const t = at(e)
      if (t !== origin) moved = true
      this.ghostSlot.set({ date, from: Math.min(origin, t), to: Math.max(origin, t) + STEP })
    }
    const up = () => {
      window.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', up)
      this.pulling = false
      const g = this.ghostSlot()
      this.ghostSlot.set(null)
      if (!g) return
      const duration = moved ? g.to - g.from : Math.min(DEFAULT_SESSION_DURATION, DAY_END - g.from)
      this.openSession(null, date, g.from, duration)
    }
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
  }

  ghostLabel(g: Ghost): string {
    const span = g.to - g.from
    return `${clock(g.from)}–${clock(g.to)}${span > STEP ? ' · ' + (span < 60 ? `${span} min` : `${Math.floor(span / 60)} h${span % 60 ? ' ' + String(span % 60).padStart(2, '0') : ''}`) : ''}`
  }

  /** « + Séance » : today when shown, else the first day shown, at 18:30. */
  newSession(): void {
    const date = this.days().some(d => d.date === this.today()) ? this.today() : this.days()[0]!.date
    this.openSession(null, date, DEFAULT_SESSION_START, DEFAULT_SESSION_DURATION)
  }

  // Windows and decisions

  openBlock(block: Block): void {
    if (block.kind === 'meal') this.open(block.meal!, block.date, block.meal!.moment)
    else if (block.kind === 'extra') { if (!this.justDragged) void this.router.navigate(['/sports/session', block.id]) }
    else this.openSession(block.session!, block.date, block.start, block.duration)
  }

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

  openSession(session: PlannedSessionDto | null, date: string, start: number, duration: number): void {
    if (this.drag() || this.justDragged) return
    const days = daysFrom(addDays(mondayOf(date), -7), 21)
    const from = session ? minutesOf(session.start) : start, span = session ? session.durationMinutes : duration
    const ref = openEditor<SessionDialogComponent, SessionDialogData, SessionDialogResult>(this.dialog, SessionDialogComponent, {
      session, date, start, duration, days, sports: this.sports(), templates: this.templates(), routines: this.routines(),
      overlaps: this.overlapText(session?.date ?? date, from, span), draggable: !this.phone(),
    })
    ref.afterClosed().subscribe(result => {
      if (!result) return
      this.snack.open(result.message, undefined, { duration: 3000 })
      void this.load()
    })
  }

  /** « le repas « Poulet, riz » (12:30–13:30) », the meals of the plan a session at this time would overlap. */
  private overlapText(date: string, start: number, duration: number): string {
    const meals = this.shown().filter(m => m.state === 'planned' && m.date === date
      && minutesOf(m.start) < start + duration && start < minutesOf(m.start) + m.durationMinutes)
    return meals.map(m => `le repas « ${this.summary(m).title} » (${clock(minutesOf(m.start))}–${clock(minutesOf(m.end))})`).join(' et ')
  }

  async decideAll(accept: boolean): Promise<void> {
    try {
      for (const proposal of this.banner()) await firstValueFrom(this.api.decide(proposal.id, accept))
      this.snack.open(accept ? 'Proposition acceptée' : 'Proposition refusée', undefined, { duration: 3000 })
    } catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
    await this.load()
  }

  seeProposal(): void { const day = this.proposalDay(); if (day) this.selectDay(day) }

  async syncGarmin(): Promise<void> {
    try {
      this.garmin.set(await firstValueFrom(this.api.requestGarminSync()))
      this.snack.open('Synchro Garmin demandée : les séances arrivent dans quelques minutes', undefined, { duration: 4000 })
    } catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
  }

  openRules(): void {
    const ref = openEditor<RulesDialogComponent, string, string>(this.dialog, RulesDialogComponent, this.rules())
    ref.afterClosed().subscribe(text => {
      if (text === undefined) return
      this.rules.set(text)
      this.snack.open('Règles enregistrées', undefined, { duration: 3000 })
    })
  }

  /** « 9 h 00 » today, « 12 déc. 9 h 00 » another day (Paris time). */
  private when(instant: string): string {
    const minutes = parisMinutes(instant), day = parisDay.format(new Date(instant))
    const time = `${Math.floor(minutes / 60)} h ${String(minutes % 60).padStart(2, '0')}`
    return day === this.today() ? time : `${calendarDay(day).label.split(' ').slice(1).join(' ')} ${time}`
  }

  private minutesNow(): number { const d = new Date(); return d.getHours() * 60 + d.getMinutes() }
}
