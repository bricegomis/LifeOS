import { signal } from '@angular/core'
import type { ExtraSessionDto, PlannedMealDto, PlannedSessionDto, PlannedTaskDto } from './planning.models'
import { clock, type DragMode, STEP } from './planner-rules'
import { isMovable, taskKey, UNKNOWN_DURATION } from './task-rules'

/** A meal, a planned sport session, a done session « en plus » or a task with a time drawn in a day column, side by side with the blocks whose times overlap. */
export interface Block {
  kind: 'meal' | 'session' | 'extra' | 'task'
  id: string
  date: string
  start: number
  duration: number
  col: number
  cols: number
  meal?: PlannedMealDto
  session?: PlannedSessionDto
  extra?: ExtraSessionDto
  task?: PlannedTaskDto
}

export interface Drag { block: Block, mode: DragMode, dx: number, dy: number, columnWidth: number, moved: boolean }

/** The 15-minute ghost under the pointer, the range pulled to add something (computer), or where a task of the strip lands. */
export interface Ghost { date: string, from: number, to: number, label?: string }

/** A task of the strip being pulled, and where it would land: a day and a time, or the strip of a day. */
export interface StripDrag { key: string, target: { date: string, at: number | null } | null }

/** A finger must stay this long on a block before it follows the finger; moving earlier scrolls the page instead. */
const LONG_PRESS_MS = 400
const LONG_PRESS_SLOP = 10

/** What the gestures ask of the page. */
export interface GestureHost {
  /** Pixels per hour. */
  hour(): number
  /** The hours drawn, in minutes (6:00 to 21:00, more when a task asks for it). */
  span(): { from: number, to: number }
  draggable(block: Block): boolean
  canAdd(): boolean
  drop(drag: Drag): void
  /** A click on an empty time (no duration) or a pull over a range, and where the pointer is. */
  add(date: string, start: number, duration: number | null, at: { x: number, y: number }): void
  place(task: PlannedTaskDto, date: string, at: number | null): void
  /** Scrolls the page when the pointer is near its bottom, or its top when `up`; whether it moved. */
  autoScroll(y: number, up: boolean): boolean
}

/** The pointer gestures of the week calendar (ADR 0035, ADR 0036, ADR 0050); what they change belongs to the page. */
export class WeekGestures {
  readonly drag = signal<Drag | null>(null)
  readonly ghostSlot = signal<Ghost | null>(null)
  readonly stripDrag = signal<StripDrag | null>(null)
  /** A block was just dropped: the click that follows must not open it. */
  justDragged = false
  private pulling = false
  private abortPress: (() => void) | null = null

  constructor(private readonly host: GestureHost) {}

  armed(block: Block): boolean { const d = this.drag(); return !!d && d.block.id === block.id && d.block.kind === block.kind }

  /** A second finger came down: the block held by the first one is let go. */
  abort(): void { this.abortPress?.() }

  /** Something is being held: a swipe must not change the day, nor a click open a window. */
  busy(): boolean { return !!this.drag() || !!this.stripDrag() }

  start(event: PointerEvent, block: Block, mode: DragMode): void {
    if (event.button !== 0) return
    if (mode !== 'move') event.stopPropagation()
    if (!this.host.draggable(block)) return
    const columnWidth = (event.currentTarget as HTMLElement).closest('.day-col')!.getBoundingClientRect().width
    const x = event.clientX, y = event.clientY
    this.hold(event, {
      held: () => this.drag.set({ block, mode, dx: 0, dy: 0, columnWidth, moved: false }),
      move: e => {
        const current = this.drag(), dx = e.clientX - x, dy = e.clientY - y
        if (current) this.drag.set({ ...current, dx, dy, moved: current.moved || Math.abs(dx) + Math.abs(dy) > 5 })
      },
      drop: () => {
        const drag = this.drag()
        if (drag?.moved) this.host.drop(drag)
        else this.drag.set(null)
        return !!drag?.moved
      },
      cancel: () => this.drag.set(null),
    })
  }

  /**
   * A todo of the strip (« dans la journée ») pulled over the calendar: the quarter hour under the pointer is drawn, and
   * dropped there it takes that time; dropped on the strip of another day, it goes to that day (ADR 0050).
   */
  startStrip(event: PointerEvent, task: PlannedTaskDto): void {
    if (event.button !== 0 || !isMovable(task)) return
    const x = event.clientX, y = event.clientY
    let last = event, moved = false, wentDown = false
    let scroll: ReturnType<typeof setInterval> | undefined
    const follow = () => {
      const target = this.targetAt(last)
      this.stripDrag.set({ key: taskKey(task), target })
      if (!target || target.at === null) { this.ghostSlot.set(null); return }
      const to = target.at + (task.durationMinutes ?? UNKNOWN_DURATION)
      this.ghostSlot.set({ date: target.date, from: target.at, to, label: `${clock(target.at)} · ${task.title}` })
    }
    const clear = () => { clearInterval(scroll); this.stripDrag.set(null); this.ghostSlot.set(null) }
    this.hold(event, {
      held: () => this.stripDrag.set({ key: taskKey(task), target: null }),
      move: e => {
        last = e
        moved ||= Math.abs(e.clientX - x) + Math.abs(e.clientY - y) > 5
        // Leaving the strip crosses the top edge: it scrolls up only when the pointer comes back to it.
        wentDown ||= e.clientY - y > 160
        if (!moved) return
        // The hour wanted may be further down: the page scrolls while the pointer stays near an edge.
        scroll ??= setInterval(() => { if (this.host.autoScroll(last.clientY, wentDown)) follow() }, 30)
        follow()
      },
      drop: () => {
        const target = this.stripDrag()?.target
        clear()
        if (moved && target && (target.at !== null || target.date !== task.date)) this.host.place(task, target.date, target.at)
        return moved
      },
      cancel: clear,
    })
  }

  /** The day and quarter hour under the pointer; no time over a strip, nothing elsewhere. */
  private targetAt(event: PointerEvent): { date: string, at: number | null } | null {
    for (const element of document.elementsFromPoint(event.clientX, event.clientY)) {
      const strip = element.closest<HTMLElement>('app-day-strip')
      if (strip) return { date: strip.dataset['day']!, at: null }
      const column = element.closest<HTMLElement>('.day-col[data-day]')
      if (column) return { date: column.dataset['day']!, at: this.minutesAt(event, column) }
    }
    return null
  }

  /**
   * Mouse: the block follows the pointer at once. Finger: only after a long press (a short vibration tells it is held), so that
   * a swipe on a block still scrolls the page; once held, the page no longer scrolls and the block follows the finger.
   * `drop` tells whether it moved: the click that follows must then not open it, nor after a long press released in place.
   */
  private hold(event: PointerEvent, on: { held(): void, move(e: PointerEvent): void, drop(): boolean, cancel(): void }): void {
    const touch = event.pointerType === 'touch'
    const x = event.clientX, y = event.clientY
    let held = !touch
    let timer: ReturnType<typeof setTimeout> | undefined
    if (held) on.held()
    else timer = setTimeout(() => { held = true; navigator.vibrate?.(15); on.held() }, LONG_PRESS_MS)
    const blockScroll = (e: TouchEvent) => { if (held && e.cancelable) e.preventDefault() }
    const end = () => {
      clearTimeout(timer)
      window.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', up)
      window.removeEventListener('pointercancel', cancel)
      window.removeEventListener('touchmove', blockScroll)
    }
    const move = (e: PointerEvent) => {
      if (held) on.move(e)
      else if (Math.abs(e.clientX - x) + Math.abs(e.clientY - y) > LONG_PRESS_SLOP) end()
    }
    const up = () => {
      end()
      if (!held) return
      const moved = on.drop()
      if (!moved && !touch) return
      this.justDragged = true
      setTimeout(() => { this.justDragged = false }, moved ? 0 : 400)
    }
    const cancel = () => { end(); if (held) on.cancel() }
    this.abortPress = cancel
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
    window.addEventListener('pointercancel', cancel)
    // Registered now, while the finger is down: a touchmove listener added later cannot stop the scroll.
    window.addEventListener('touchmove', blockScroll, { passive: false })
  }

  // Adding on the computer: hover shows a 15-minute ghost, a click adds there, a pull sets the duration

  /** The quarter hour of a column under the pointer. */
  private minutesAt(event: PointerEvent, column: HTMLElement): number {
    const { from, to } = this.host.span()
    const minutes = from + Math.floor((event.clientY - column.getBoundingClientRect().top) / this.host.hour() * 60 / STEP) * STEP
    return Math.max(from, Math.min(to - STEP, minutes))
  }

  hover(date: string, event: PointerEvent): void {
    if (!this.host.canAdd() || this.pulling || this.busy() || event.pointerType === 'touch') return
    const at = this.minutesAt(event, event.currentTarget as HTMLElement), g = this.ghostSlot()
    if (!g || g.date !== date || g.from !== at) this.ghostSlot.set({ date, from: at, to: at + STEP })
  }

  leave(): void { if (!this.pulling && !this.stripDrag()) this.ghostSlot.set(null) }

  pull(date: string, event: PointerEvent): void {
    if (!this.host.canAdd() || event.button !== 0 || event.pointerType === 'touch') return
    event.preventDefault()
    const layer = event.currentTarget as HTMLElement
    const origin = this.minutesAt(event, layer)
    let moved = false
    this.pulling = true
    this.ghostSlot.set({ date, from: origin, to: origin + STEP })
    const move = (e: PointerEvent) => {
      const t = this.minutesAt(e, layer)
      if (t !== origin) moved = true
      this.ghostSlot.set({ date, from: Math.min(origin, t), to: Math.max(origin, t) + STEP })
    }
    const up = (e: PointerEvent) => {
      window.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', up)
      this.pulling = false
      const g = this.ghostSlot()
      this.ghostSlot.set(null)
      if (!g) return
      this.host.add(date, g.from, moved ? g.to - g.from : null, { x: e.clientX, y: e.clientY })
    }
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
  }

  label(g: Ghost): string {
    if (g.label) return g.label
    const span = g.to - g.from
    return `${clock(g.from)}–${clock(g.to)}${span > STEP ? ' · ' + (span < 60 ? `${span} min` : `${Math.floor(span / 60)} h${span % 60 ? ' ' + String(span % 60).padStart(2, '0') : ''}`) : ''}`
  }
}
