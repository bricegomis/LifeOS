import { signal } from '@angular/core'
import type { ExtraSessionDto, PlannedMealDto, PlannedSessionDto } from './planning.models'
import { clock, DAY_END, DAY_START, type DragMode, STEP } from './planner-rules'
import { DEFAULT_SESSION_DURATION } from './session-rules'

/** A meal, a planned sport session or a done session « en plus » drawn in a day column, side by side with the blocks whose times overlap. */
export interface Block {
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

export interface Drag { block: Block, mode: DragMode, dx: number, dy: number, columnWidth: number, moved: boolean }

/** The 15-minute ghost under the pointer, or the range pulled to create a session (computer). */
export interface Ghost { date: string, from: number, to: number }

/** A finger must stay this long on a block before it follows the finger; moving earlier scrolls the page instead. */
const LONG_PRESS_MS = 400
const LONG_PRESS_SLOP = 10

/** What the gestures ask of the page. */
export interface GestureHost {
  /** Pixels per hour. */
  hour(): number
  draggable(block: Block): boolean
  canAdd(): boolean
  drop(drag: Drag): void
  add(date: string, start: number, duration: number): void
}

/** The pointer gestures of the week calendar (ADR 0035, ADR 0036); what they change belongs to the page. */
export class WeekGestures {
  readonly drag = signal<Drag | null>(null)
  readonly ghostSlot = signal<Ghost | null>(null)
  /** A block was just dropped: the click that follows must not open it. */
  justDragged = false
  private pulling = false
  private abortPress: (() => void) | null = null

  constructor(private readonly host: GestureHost) {}

  armed(block: Block): boolean { const d = this.drag(); return !!d && d.block.id === block.id && d.block.kind === block.kind }

  /** A second finger came down: the block held by the first one is let go. */
  abort(): void { this.abortPress?.() }

  /**
   * Mouse: the block follows the pointer at once. Finger: only after a long press (a short vibration tells it is held), so that
   * a swipe on a block still scrolls the page; once held, the page no longer scrolls and the block follows the finger.
   */
  start(event: PointerEvent, block: Block, mode: DragMode): void {
    if (event.button !== 0) return
    if (mode !== 'move') event.stopPropagation()
    if (!this.host.draggable(block)) return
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
        this.host.drop(drag)
      } else {
        // A long press released without moving must not open the block.
        if (touch && wasHeld) { this.justDragged = true; setTimeout(() => { this.justDragged = false }, 400) }
        this.drag.set(null)
      }
    }
    const cancel = () => { end(); this.drag.set(null) }
    this.abortPress = cancel
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
    window.addEventListener('pointercancel', cancel)
    // Registered now, while the finger is down: a touchmove listener added later cannot stop the scroll.
    window.addEventListener('touchmove', blockScroll, { passive: false })
  }

  // Creating a session on the computer: hover shows a 15-minute ghost, a click adds 45 minutes there, a pull sets the duration

  private slotAt(event: PointerEvent): number {
    const rect = (event.currentTarget as HTMLElement).getBoundingClientRect()
    const minutes = DAY_START + Math.floor((event.clientY - rect.top) / this.host.hour() * 60 / STEP) * STEP
    return Math.max(DAY_START, Math.min(DAY_END - STEP, minutes))
  }

  hover(date: string, event: PointerEvent): void {
    if (!this.host.canAdd() || this.pulling || this.drag() || event.pointerType === 'touch') return
    const at = this.slotAt(event), g = this.ghostSlot()
    if (!g || g.date !== date || g.from !== at) this.ghostSlot.set({ date, from: at, to: at + STEP })
  }

  leave(): void { if (!this.pulling) this.ghostSlot.set(null) }

  pull(date: string, event: PointerEvent): void {
    if (!this.host.canAdd() || event.button !== 0 || event.pointerType === 'touch') return
    event.preventDefault()
    const layer = event.currentTarget as HTMLElement
    const origin = this.slotAt(event)
    let moved = false
    this.pulling = true
    this.ghostSlot.set({ date, from: origin, to: origin + STEP })
    const at = (e: PointerEvent) => {
      const rect = layer.getBoundingClientRect()
      const minutes = DAY_START + Math.floor((e.clientY - rect.top) / this.host.hour() * 60 / STEP) * STEP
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
      this.host.add(date, g.from, duration)
    }
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
  }

  label(g: Ghost): string {
    const span = g.to - g.from
    return `${clock(g.from)}–${clock(g.to)}${span > STEP ? ' · ' + (span < 60 ? `${span} min` : `${Math.floor(span / 60)} h${span % 60 ? ' ' + String(span % 60).padStart(2, '0') : ''}`) : ''}`
  }
}
