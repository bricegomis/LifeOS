import { BreakpointObserver } from '@angular/cdk/layout'
import { Component, computed, ElementRef, inject, input, OnDestroy, OnInit, signal, viewChild } from '@angular/core'
import { toSignal } from '@angular/core/rxjs-interop'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatMenuModule, MatMenuTrigger } from '@angular/material/menu'
import { MatSnackBar } from '@angular/material/snack-bar'
import { Router, RouterLink } from '@angular/router'
import { UsagesService } from '@/app/core/usages/usages.service'
import { firstValueFrom, map } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { HANDSET_QUERY } from '@/app/shared/ui/breakpoints'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { sportIcon } from '@/app/shared/ui/sport-icons'
import { COMPACT_HOUR, fitHour, PHONE_HOUR, pinchHour, tickStep } from './day-zoom'
import { PlanningTabsComponent } from './planning-tabs.component'
import { openMealDialog } from './meal-dialog.component'
import { type GarminLine, PlanningApiService } from './planning-api.service'
import type {
  ExtraSessionDto, MealMoment, MealProfile, MealProposalDto, PlannedMealDto, PlannedSessionDto, PlannedTaskDto, PlannerSportWeekDto, RoutineChoice, SportChoice, TemplateChoice,
  WorkdayDto,
} from './planning.models'
import {
  addDays, type CalendarDay, calendarDay, clock, DAY_END, DAY_START, daysFrom, dragTarget, freeMoments, mealSummary, metaLines, minutesOf,
  momentAt, mondayOf, pendingLabel, shownMeals, timeOf, topOf, weekTitle,
} from './planner-rules'
import { costText, splitText, sumCosts } from './meal-prices'
import { RulesDialogComponent } from './rules-dialog.component'
import { SessionDialogComponent, type SessionDialogData, type SessionDialogResult } from './session-dialog.component'
import {
  DEFAULT_SESSION_DURATION, DEFAULT_SESSION_START, dayNote, discomfortText, durationText, extraMeta, extraRange, extraSlot, extraTitle, goalLine, isDraggable,
  isShown, lanes, parisMinutes, sessionIcon, sessionMeta, sessionSlot, sessionTitle, STATE_LABELS,
} from './session-rules'
import { DayStripComponent } from './day-strip.component'
import { TaskBlockComponent } from './task-block.component'
import { TaskDialogComponent, type TaskDialogData, type TaskDialogResult } from './task-dialog.component'
import {
  type Busy, busyMeals, busySessions, busyTasks, busyText, canTick, gridSpan, isLateTask, isMovable, nextQuarter, overlaps, overlapsOfDay, taskKey, taskMeta, taskRange, taskSlot,
} from './task-rules'
import { type Block, type Drag, WeekGestures } from './week-gestures'
import { WeekSportStripComponent } from './week-sport-strip.component'
import { WorkdayDialogComponent, type WorkdayDialogData, type WorkdayDialogResult } from './workday-dialog.component'
import { isAwayDay, mainWorkdays, workdayChoice, workdayTitle } from './workday-rules'
import { parisToday } from '@/app/core/paris-day'
import { NotificationsService } from '@/app/core/notifications/notifications.service'
import { DayService } from '@/app/core/navigation/day.service'

/** The phone's day zoom, kept on the device: pixels per hour, or `fit` for the whole day. */
const ZOOM_KEY = 'lifeos.planner.zoom'

/** Below this a task has no room for its tick. */
const TASK_MIN_HEIGHT = 22

type AddKind = 'meal' | 'session' | 'task'

const parisDay = new Intl.DateTimeFormat('fr-CA', { timeZone: 'Europe/Paris' })

/**
 * The Semainier (ADR 0035, ADR 0036, ADR 0050): a week calendar from 6:00 to 21:00 (more when a task asks for it) on the computer, one day at a time on the phone, drawn by
 * quarter hours (two fingers or a button bring the whole day onto one screen). Meals and the main profile's sport sessions sit at their time, side by side when they overlap (a warning on
 * both); a block is dragged to another time or day and its top or bottom edge changes its duration. A click on an empty time, or
 * a pull over the duration, adds a meal, a session or a task (computer); « Ajouter » does too. A session shows its state (prévue, faite —
 * by Garmin, a typed session, a routine pass or by hand —, à valider, pas faite, proposée), the sport really done when Garmin
 * took over, and the days still bothered after a session are pink. The goals of the week show done / planned / proposed.
 * Todos and household routines with a time are blocks ticked in place; those without one are in a strip at the top of the day,
 * from which a todo is pulled onto a time. Any two blocks that overlap carry a warning, nothing is moved.
 * Claude's proposals (meals and sessions) show in the waiting colour with a banner to accept or refuse them all.
 */
@Component({
  selector: 'app-week-page',
  standalone: true,
  imports: [DayStripComponent, TaskBlockComponent, MatButtonModule, MatIconModule, MatMenuModule, PlanningTabsComponent, RouterLink, SkeletonComponent, WeekSportStripComponent],
  templateUrl: './week-page.component.html',
  styleUrl: './week-page.component.css',
})
export class WeekPageComponent implements OnInit, OnDestroy {
  private readonly api = inject(PlanningApiService)
  private readonly dialog = inject(MatDialog)
  private readonly usages = inject(UsagesService)
  /** The planner holds meals, sessions and tasks: each part goes with its usage (ADR 0044). */
  readonly food = computed(() => !this.usages.off().has('food'))
  readonly sport = computed(() => !this.usages.off().has('sport'))
  readonly tasksOn = computed(() => !this.usages.off().has('tasks'))
  private readonly bell = inject(NotificationsService)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef)
  readonly phone = toSignal(inject(BreakpointObserver).observe(HANDSET_QUERY).pipe(map(state => state.matches)), { initialValue: false })

  readonly today = inject(DayService).today
  /** First day shown: the Monday of the week on the computer, a day on the phone. */
  readonly first = signal(this.phone() ? parisToday() : mondayOf(parisToday()))
  /** `?date=2026-12-15`: the day to open on, as the calendar feed's links give it (ADR 0037). */
  readonly date = input<string>()
  readonly meals = signal<PlannedMealDto[]>([])
  readonly sessions = signal<PlannedSessionDto[]>([])
  readonly tasks = signal<PlannedTaskDto[]>([])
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
  readonly now = signal(this.minutesNow())
  private timer: ReturnType<typeof setInterval> | undefined
  private scrollPending = true
  private swipe: { x: number, y: number } | null = null

  /**
   * Pixels per hour: on the phone one day is drawn tall enough to read a card and to place it by quarter hours (40 px each),
   * or pinched down to the whole day.
   */
  private readonly phoneHour = signal(PHONE_HOUR)
  readonly hour = computed(() => this.phone() ? this.phoneHour() : 64)
  readonly compact = computed(() => this.phone() && this.hour() < COMPACT_HOUR)
  private pinch: { hour: number, distance: number, fit: number, at: number, y: number } | null = null
  /** Moving and resizing the blocks, pulling a new session (computer). */
  readonly gestures = new WeekGestures({
    hour: () => this.hour(),
    draggable: block => this.isDraggable(block),
    span: () => this.span(),
    canAdd: () => this.food() || this.sport() || this.tasksOn(),
    drop: drag => void this.drop(drag),
    add: (date, start, duration, at) => this.openAdd({ date, start, duration, ...at }),
    place: (task, date, at) => void this.placeTask(task, date, at),
    autoScroll: (y, up) => this.autoScroll(y, up),
  })
  /** The hours drawn: 6:00 to 21:00, more when a task of the days shown asks for it. */
  readonly span = computed(() => {
    const days = new Set(this.days().map(d => d.date))
    return gridSpan(this.shownTasks().filter(t => t.at && days.has(t.date)).map(taskSlot))
  }, { equal: (a, b) => a.from === b.from && a.to === b.to })
  readonly height = computed(() => (this.span().to - this.span().from) / 60 * this.hour())
  readonly days = computed<CalendarDay[]>(() => daysFrom(this.first(), this.phone() ? 1 : 7))
  readonly monday = computed(() => mondayOf(this.first()))
  readonly title = computed(() => this.phone() ? calendarDay(this.first()).label : weekTitle(this.first()))
  /** The phone's day strip: the seven days of the shown day's week. */
  readonly strip = computed(() => daysFrom(this.monday(), 7))
  /** Lines and labels of the time column: every quarter hour on the phone, every hour on the computer. */
  readonly ticks = computed(() => {
    const step = this.phone() ? tickStep(this.hour()) : 60
    const { from, to } = this.span()
    return Array.from({ length: (to - from) / step + 1 }, (_, i) => from + i * step)
  })
  readonly shown = computed(() => this.food() ? shownMeals(this.meals()) : [])
  readonly shownSessions = computed(() => this.sport() ? this.sessions().filter(isShown) : [])
  readonly shownTasks = computed(() => this.tasksOn() ? this.tasks() : [])
  readonly pending = computed(() => this.food() ? this.meals().filter(m => m.state === 'pending') : [])
  readonly isCurrent = computed(() => this.days().some(d => d.date === this.today()))

  // Prices of the meals shown (ADR 0047)

  readonly weekCost = computed(() => sumCosts(this.shown()))
  readonly weekPrice = computed(() => costText(this.weekCost()))
  readonly weekSplit = computed(() => splitText(this.weekCost(), this.weekCost().mealsUnpriced))
  private readonly dayPrices = computed(() => new Map(daysFrom(this.monday(), 7).map(d => [d.date, costText(sumCosts(this.shown().filter(m => m.date === d.date)))])))
  dayPrice(day: string): string { return this.dayPrices().get(day) ?? '' }
  mealPrice(meal: PlannedMealDto): string { return costText(meal.cost) }

  /** Every block of a day, meals, sessions and tasks with a time, with its lane. */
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
    for (const task of this.shownTasks()) {
      if (task.at) add({ kind: 'task', id: taskKey(task), date: task.date, ...taskSlot(task), task })
    }
    // A short task is drawn taller than it lasts: the next block must not hide it.
    const least = TASK_MIN_HEIGHT / this.hour() * 60
    for (const list of byDay.values()) {
      const placed = lanes(list.map(b => ({ id: `${b.kind}:${b.id}`, start: b.start, duration: b.kind === 'task' ? Math.max(least, b.duration) : b.duration })))
      for (const block of list) Object.assign(block, placed.get(`${block.kind}:${block.id}`))
    }
    return byDay
  })

  // Tasks without a time, and what overlaps (ADR 0050)

  readonly stripOpen = signal(false)
  private readonly strips = computed(() => {
    const byDay = new Map<string, PlannedTaskDto[]>()
    for (const task of this.shownTasks()) if (!task.at) byDay.set(task.date, [...byDay.get(task.date) ?? [], task])
    return byDay
  })
  /** The strip is drawn as soon as one of the days shown has such a task. */
  readonly hasStrip = computed(() => this.days().some(d => this.strips().has(d.date)))
  stripOf(day: string): PlannedTaskDto[] { return this.strips().get(day) ?? [] }

  private busyOf(day: string): Busy[] {
    return [
      ...busyMeals(this.shown(), day, meal => this.summary(meal).title), ...busySessions(this.shownSessions(), day, sessionTitle), ...busyTasks(this.shownTasks(), day),
    ]
  }
  private readonly clashes = computed(() => new Map(daysFrom(this.monday(), 7).flatMap(d => [...overlapsOfDay(this.busyOf(d.date))])))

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

  constructor() { inject(DayService).onReload(() => this.load()) }

  ngOnInit(): void {
    const host = this.host.nativeElement
    host.addEventListener('touchstart', this.pinchStart, { passive: true })
    // Not passive: two fingers on the calendar must not zoom the whole page.
    host.addEventListener('touchmove', this.pinchMove, { passive: false })
    host.addEventListener('touchend', this.pinchEnd)
    host.addEventListener('touchcancel', this.pinchEnd)
    const date = this.date()
    if (date && /^\d{4}-\d{2}-\d{2}$/.test(date)) this.first.set(this.phone() ? date : mondayOf(date))
    firstValueFrom(this.api.profiles()).then(list => this.profiles.set(list), () => undefined)
    firstValueFrom(this.api.rules()).then(rules => this.rules.set(rules.text), () => undefined)
    firstValueFrom(this.api.sports()).then(list => this.sports.set(list), () => undefined)
    firstValueFrom(this.api.templates()).then(list => this.templates.set(list), () => undefined)
    firstValueFrom(this.api.routines()).then(list => this.routines.set(list), () => undefined)
    firstValueFrom(this.api.garmin()).then(line => this.garmin.set(line), () => undefined)
    void this.load()
    this.timer = setInterval(() => { this.now.set(this.minutesNow()) }, 60_000)
  }

  ngOnDestroy(): void { clearInterval(this.timer) }

  async load(): Promise<void> {
    const monday = this.monday()
    this.error.set('')
    try {
      // Meals and sessions are read for the whole week, even when the phone shows one day: its price and the sessions to validate.
      const [meals, sessions, proposals, sportWeek, workdays, tasks] = await Promise.all([
        firstValueFrom(this.api.meals(monday, addDays(monday, 6))),
        firstValueFrom(this.api.sessions(monday, addDays(monday, 6))),
        firstValueFrom(this.api.proposals()),
        firstValueFrom(this.api.sportWeek(monday)).catch(() => null),
        firstValueFrom(this.api.workdays(monday, addDays(monday, 6))),
        this.tasksOn() ? firstValueFrom(this.api.tasks(monday, addDays(monday, 6))) : [],
      ])
      this.meals.set(meals)
      this.sessions.set(sessions)
      this.proposals.set(proposals)
      this.tasks.set(tasks)
      this.sportWeek.set(sportWeek)
      this.workdays.set(mainWorkdays(workdays))
      // A meal or session just decided leaves « À traiter » without waiting for the next page (ADR 0034).
      if (this.bell.state()?.pending.some(p => p.key === 'planning')) void this.bell.refresh()
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally {
      this.loading.set(false)
      if (this.phone() && this.scrollPending) { this.scrollPending = false; setTimeout(() => this.openView(), 50) }
    }
  }

  // The phone's day zoom

  /** The day as the device left it, then the current time or the whole day in view. */
  private openView(): void {
    const saved = localStorage.getItem(ZOOM_KEY)
    if (saved === 'fit') this.phoneHour.set(this.fit())
    else if (saved) this.phoneHour.set(Math.max(this.fit(), Math.min(PHONE_HOUR, Number(saved) || PHONE_HOUR)))
    setTimeout(() => this.compact() ? this.showCalendar() : this.scrollToAnchor())
  }

  /** The hour that shows the whole day in the space between the top and tab bars. */
  private fit(): number {
    const scroller = this.host.nativeElement.closest('mat-sidenav-content')
    return fitHour(scroller?.clientHeight ?? window.innerHeight, (this.span().to - this.span().from) / 60)
  }

  private showCalendar(): void { this.host.nativeElement.querySelector('.calendar')?.scrollIntoView({ block: 'start' }) }

  /** The button doing what two fingers do: the whole day, or back to quarter hours. */
  toggleZoom(): void {
    const whole = !this.compact()
    this.phoneHour.set(whole ? this.fit() : PHONE_HOUR)
    this.saveZoom()
    setTimeout(() => whole ? this.showCalendar() : this.scrollToAnchor())
  }

  private saveZoom(): void { localStorage.setItem(ZOOM_KEY, this.phoneHour() <= this.fit() + 2 ? 'fit' : String(this.phoneHour())) }

  private readonly pinchStart = (event: TouchEvent): void => {
    const [a, b] = [event.touches[0], event.touches[1]]
    const column = this.host.nativeElement.querySelector('.day-col')
    if (!this.phone() || event.touches.length !== 2 || !a || !b || !column || !(event.target as Element).closest('.calendar')) return
    this.gestures.abort()
    this.swipe = null
    const rect = column.getBoundingClientRect(), y = (a.clientY + b.clientY) / 2
    this.pinch = { hour: this.hour(), distance: Math.hypot(a.clientX - b.clientX, a.clientY - b.clientY), fit: this.fit(), at: (y - rect.top) / rect.height, y }
  }

  private readonly pinchMove = (event: TouchEvent): void => {
    const pinch = this.pinch, a = event.touches[0], b = event.touches[1]
    if (!pinch || !a || !b) return
    if (event.cancelable) event.preventDefault()
    const hour = pinchHour(pinch.hour, pinch.distance, Math.hypot(a.clientX - b.clientX, a.clientY - b.clientY), pinch.fit)
    if (hour === this.hour()) return
    this.phoneHour.set(hour)
    // The time between the fingers stays there while the day shrinks or grows.
    requestAnimationFrame(() => {
      const rect = this.host.nativeElement.querySelector('.day-col')?.getBoundingClientRect()
      if (rect) this.host.nativeElement.closest('mat-sidenav-content')?.scrollBy(0, rect.top + pinch.at * rect.height - pinch.y)
    })
  }

  private readonly pinchEnd = (event: TouchEvent): void => {
    if (!this.pinch || event.touches.length >= 2) return
    this.pinch = null
    this.saveZoom()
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
    this.swipe = event.touches.length === 1 && t && !this.gestures.busy() ? { x: t.clientX, y: t.clientY } : null
  }

  /** A quick horizontal swipe on the phone goes to the next or previous day. */
  swipeEnd(event: TouchEvent): void {
    const start = this.swipe, t = event.changedTouches[0]
    this.swipe = null
    if (!start || !t || this.gestures.busy() || this.gestures.justDragged) return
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
  top(minutes: number): number { return topOf(minutes, this.hour(), this.span().from) }
  clock = clock
  metaLines = metaLines
  summary(meal: PlannedMealDto) { return mealSummary(meal, this.profiles()) }
  range(block: Block): string { return `${clock(block.start)} – ${clock(block.start + block.duration)}` }
  nowShown(day: string): boolean { return day === this.today() && this.now() >= this.span().from && this.now() <= this.span().to }
  sessionTitle = sessionTitle
  sessionMeta = sessionMeta
  extraTitle = extraTitle
  extraMeta = extraMeta
  extraRange = extraRange
  extraIcon(extra: ExtraSessionDto): string { return sportIcon(extra.sport) }
  stateLabel(session: PlannedSessionDto): string { return STATE_LABELS[session.state] }
  sessionIcon(session: PlannedSessionDto): string { return sessionIcon(session, sportIcon) }
  taskRange = taskRange
  taskMeta = taskMeta
  isLate = isLateTask
  isDraggable(block: Block): boolean { return block.kind === 'task' ? isMovable(block.task!) : block.kind === 'meal' || (block.kind === 'session' && isDraggable(block.session!)) }
  /** Any two blocks of the main profile that overlap carry the warning (ADR 0050): what the page finds, or the API for a meal and a session. */
  warns(block: Block): boolean { return this.clashes().has(`${block.kind}:${block.id}`) || this.mealWarns(block) }
  /** « , chevauche « Laverie » (15:00–16:15) », read out and shown on hover; empty when nothing overlaps. */
  warnText(block: Block): string {
    const found = this.clashes().get(`${block.kind}:${block.id}`)
    const meal = this.mealWarns(block) ? block.kind === 'meal' ? 'une séance' : 'un repas' : ''
    const text = [meal, found ? busyText(found) : ''].filter(Boolean).join(' et ')
    return text && `, chevauche ${text}`
  }
  /** A planned or proposed session overlapping a meal, and the meal it overlaps. */
  private mealWarns(block: Block): boolean {
    if (block.kind === 'meal') return block.meal!.sessionOverlaps.some(id => this.shownSessions().some(s => s.id === id && s.state === 'planned'))
    if (block.kind !== 'session') return false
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
  ghost(block: Block): { start: number, top: number, height: number, shift: number } | null {
    const drag = this.gestures.drag()
    if (!drag?.moved || drag.block.id !== block.id || drag.block.kind !== block.kind) return null
    const target = this.target(drag)
    return { start: target.start, top: this.top(target.start), height: target.duration / 60 * this.hour(), shift: target.dayShift * drag.columnWidth }
  }

  private target(drag: Drag) {
    const index = this.days().findIndex(d => d.date === drag.block.date)
    return dragTarget(drag.block.start, drag.block.duration, drag.mode, Math.round(drag.dx / drag.columnWidth), drag.dy,
      this.hour(), index, this.days().length, ...(drag.block.kind === 'task' ? [this.span().from, this.span().to] : []))
  }

  heightOf(block: Block): number {
    const height = this.ghost(block)?.height ?? block.duration / 60 * this.hour()
    return block.kind === 'task' ? Math.max(TASK_MIN_HEIGHT, height) : height
  }

  private async drop(drag: Drag): Promise<void> {
    const target = this.target(drag), block = drag.block
    const date = addDays(block.date, target.dayShift)
    if (date === block.date && target.start === block.start && target.duration === block.duration) { this.gestures.drag.set(null); return }
    if (block.kind === 'task') {
      this.gestures.drag.set(null)
      await this.placeTask(block.task!, date, target.start, drag.mode === 'move' ? undefined : target.duration)
      return
    }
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
    this.gestures.drag.set(null)
    try {
      if (block.kind === 'meal') await firstValueFrom(this.api.move(block.id, request))
      else await firstValueFrom(this.api.moveSession(block.id, request))
      this.snack.open(message, undefined, { duration: 3000 })
    } catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
    await this.load()
  }

  // Tasks (ADR 0050): written in Tasks, never copied here

  /** Gives a todo a day and a time (null: the strip), and a duration when an edge was pulled. */
  private async placeTask(task: PlannedTaskDto, date: string, start: number | null, durationMinutes?: number): Promise<void> {
    const at = start === null ? null : timeOf(start)
    this.tasks.update(list => list.map(t => t === task ? { ...t, date, at, durationMinutes: durationMinutes ?? t.durationMinutes } : t))
    try {
      await firstValueFrom(this.api.moveTodo(task.id, { dueOn: date, dueAt: at, durationMinutes }))
      const day = date === task.date ? '' : ` ${calendarDay(date).label}`
      const notified = start !== null && !task.at ? ' · notification à l’heure' : ''
      this.snack.open(`« ${task.title} »${day}${start === null ? '' : ` à ${clock(start)}`}${durationMinutes ? ` pendant ${durationText(durationMinutes)}` : ''}${notified}`,
        undefined, { duration: 4000 })
    } catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
    await this.load()
  }

  async tick(task: PlannedTaskDto): Promise<void> {
    if (!canTick(task) || this.ticking.has(taskKey(task))) return
    this.ticking.add(taskKey(task))
    const done = task.state === 'done'
    this.tasks.update(list => list.map(t => t === task ? { ...t, state: done ? 'open' : 'done' } : t))
    try { await firstValueFrom(this.api.tickTask(task)) }
    catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
    await this.load()
    this.ticking.delete(taskKey(task))
  }
  private readonly ticking = new Set<string>()

  /** An open todo opens its window; a routine or a done todo, its page in Tasks. */
  openTask(task: PlannedTaskDto): void {
    if (this.gestures.busy() || this.gestures.justDragged) return
    if (isMovable(task)) this.openTaskWindow(task, task.date, null, null)
    else void this.router.navigate(['/tasks', task.kind, task.id])
  }

  private openTaskWindow(task: PlannedTaskDto | null, date: string, start: number | null, duration: number | null): void {
    const own = task ? `task:${taskKey(task)}` : ''
    openEditor<TaskDialogComponent, TaskDialogData, TaskDialogResult>(this.dialog, TaskDialogComponent, {
      task, date, start, duration, suggested: date === this.today() ? nextQuarter(this.now()) : 9 * 60,
      overlaps: (day, from, span) => this.clashText(day, { key: own, kind: 'task', label: '', start: from, duration: span }),
    }).afterClosed().subscribe(result => {
      if (!result) return
      this.snack.open(result.message, undefined, { duration: 3000 })
      void this.load()
    })
  }

  private clashText(day: string, what: Busy): string {
    return busyText(this.busyOf(day).filter(b => b.key !== what.key && (b.kind !== 'meal' || what.kind === 'task') && overlaps(what, b)))
  }

  private autoScroll(y: number, up: boolean): boolean {
    const scroller = this.host.nativeElement.closest('mat-sidenav-content')
    if (!scroller) return false
    const view = scroller.getBoundingClientRect(), before = scroller.scrollTop
    const strip = this.host.nativeElement.querySelector('app-day-strip')?.getBoundingClientRect().bottom ?? view.top
    if (y > view.bottom - 60) scroller.scrollTop += 10
    else if (up && y > strip && y < Math.max(view.top, strip) + 40) scroller.scrollTop -= 10
    return scroller.scrollTop !== before
  }

  // Adding: « Ajouter », a click on an empty time or a pull over a range; the menu asks what when several kinds are possible

  readonly adding = signal<{ date: string, start: number | null, duration: number | null, x: number, y: number } | null>(null)
  private readonly addTrigger = viewChild.required<MatMenuTrigger>('addTrigger')
  readonly addKinds = computed(() => {
    const at = this.adding()
    if (!at) return []
    const inside = at.start === null || (at.start >= DAY_START && at.start < DAY_END)
    const kinds: { kind: AddKind, label: string, icon: string }[] = []
    if (this.tasksOn()) kinds.push({ kind: 'task', label: 'Tâche', icon: 'task_alt' })
    if (this.sport() && inside) kinds.push({ kind: 'session', label: 'Séance', icon: 'fitness_center' })
    if (inside && this.freeMoment(at.date, at.start)) kinds.push({ kind: 'meal', label: 'Repas', icon: 'restaurant' })
    return kinds
  })

  private freeMoment(date: string, start: number | null): MealMoment | null {
    const free = this.freeOf(date).map(m => m.id)
    return (start === null ? free[0] : free.find(id => id === momentAt(start))) ?? null
  }

  /** « Ajouter » : today when shown, else the first day shown. */
  add(event: Event): void {
    const box = (event.currentTarget as HTMLElement).getBoundingClientRect()
    const date = this.days().some(d => d.date === this.today()) ? this.today() : this.days()[0]!.date
    this.openAdd({ date, start: null, duration: null, x: box.left, y: box.bottom })
  }

  private openAdd(at: { date: string, start: number | null, duration: number | null, x: number, y: number }): void {
    this.adding.set(at)
    const kinds = this.addKinds()
    if (kinds.length === 1) this.addOne(kinds[0]!.kind)
    // Once its anchor is where the pointer is.
    else if (kinds.length) setTimeout(() => this.addTrigger().openMenu())
  }

  addOne(kind: AddKind): void {
    const at = this.adding()
    if (!at) return
    if (kind === 'task') this.openTaskWindow(null, at.date, at.start, at.duration)
    else if (kind === 'meal') this.open(null, at.date, this.freeMoment(at.date, at.start)!, at.start ?? undefined)
    else {
      const start = at.start ?? DEFAULT_SESSION_START
      this.openSession(null, at.date, start, Math.min(at.duration ?? DEFAULT_SESSION_DURATION, DAY_END - start))
    }
  }

  // Windows and decisions

  openBlock(block: Block): void {
    if (block.kind === 'task') this.openTask(block.task!)
    else if (block.kind === 'meal') this.open(block.meal!, block.date, block.meal!.moment)
    else if (block.kind === 'extra') { if (!this.gestures.justDragged) void this.router.navigate(['/sports/session', block.id]) }
    else this.openSession(block.session!, block.date, block.start, block.duration)
  }

  open(meal: PlannedMealDto | null, date: string, moment: MealMoment, start?: number): void {
    if (this.gestures.busy() || this.gestures.justDragged) return
    openMealDialog(this.dialog, { meal, date, moment, start, profiles: this.profiles(), draggable: !this.phone() }).afterClosed().subscribe(result => {
      if (!result) return
      const left = this.pending().filter(m => m.id !== meal?.id).length
      this.snack.open(result.message + (meal?.state === 'pending' && left ? ` · ${pendingLabel(left)}` : ''), undefined, { duration: 3000 })
      void this.load()
    })
  }

  openSession(session: PlannedSessionDto | null, date: string, start: number, duration: number): void {
    if (this.gestures.busy() || this.gestures.justDragged) return
    const days = daysFrom(addDays(mondayOf(date), -7), 21)
    const from = session ? minutesOf(session.start) : start, span = session ? session.durationMinutes : duration
    const ref = openEditor<SessionDialogComponent, SessionDialogData, SessionDialogResult>(this.dialog, SessionDialogComponent, {
      session, date, start, duration, days, sports: this.sports(), templates: this.templates(), routines: this.routines(),
      overlaps: this.overlapText(session?.date ?? date, from, span), draggable: !this.phone(),
      alsoOverlaps: this.clashText(session?.date ?? date, { key: session ? `session:${session.id}` : '', kind: 'session', label: '', start: from, duration: span }),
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
