/** Swipe left to tick a row (ADR 0023, as on iOS): the gesture's rules, apart from the DOM so they can be tested. */

/** Distance of a swipe that ticks the row, in px. */
export const SWIPE_THRESHOLD = 80
/** A press held that long without moving is a long press (postpone, skip), in ms. */
export const HOLD_MS = 550
/** How far the row follows the finger, in px. */
export const SWIPE_MAX = 160
/** Movement before the gesture is read as horizontal (a swipe) or vertical (a scroll), in px. */
const SLOP = 8

/** `pending` until the finger has moved enough to tell; `swipe` follows it; `scroll` leaves it to the page. */
export type SwipeMode = 'pending' | 'swipe' | 'scroll'

/** The mode after a move of (dx, dy) from the touch start, and how far the row is pulled to the left (px, positive). */
export function swipeStep(mode: SwipeMode, dx: number, dy: number): { mode: SwipeMode, offset: number } {
  let next = mode
  if (mode === 'pending' && Math.max(Math.abs(dx), Math.abs(dy)) > SLOP) {
    next = dx < 0 && Math.abs(dx) > Math.abs(dy) ? 'swipe' : 'scroll'
  }
  return { mode: next, offset: next === 'swipe' ? Math.min(Math.max(-dx, 0), SWIPE_MAX) : 0 }
}

/** Whether a swipe that ends there ticks the row. */
export function swipeTicks(mode: SwipeMode, offset: number): boolean {
  return mode === 'swipe' && offset >= SWIPE_THRESHOLD
}
