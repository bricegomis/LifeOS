import { DestroyRef, Directive, ElementRef, inject, output, signal } from '@angular/core'
import { swipeStep, swipeTicks, type SwipeMode } from './swipe'

/**
 * A row acted on by swiping it to the left on the phone (the gesture of `app-check-row`, for a row that is not ticked). While the
 * finger pulls, the row has the class `is-swiping` and its pull in `--swipe`, for its own styles. Always give the row a button
 * doing the same: nothing announces a gesture.
 */
@Directive({
  selector: '[loSwipeLeft]',
  standalone: true,
  host: { '[class.is-swiping]': 'offset() > 0', '[style.--swipe.px]': 'offset()' },
})
export class SwipeLeftDirective {
  /** The row was pulled far enough, then released. */
  readonly loSwipeLeft = output<void>()
  readonly offset = signal(0)

  /** Touch events, the move one not passive, for the reasons given in `app-check-row` (Safari on the iPhone). */
  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement
    let gesture: { x: number, y: number, mode: SwipeMode } | null = null
    let swiped = false
    const start = (event: TouchEvent) => {
      const touch = event.touches[0]
      gesture = event.touches.length === 1 && touch ? { x: touch.clientX, y: touch.clientY, mode: 'pending' } : null
      swiped = false
    }
    const move = (event: TouchEvent) => {
      const touch = event.touches[0]
      if (!gesture || !touch) return
      const step = swipeStep(gesture.mode, touch.clientX - gesture.x, touch.clientY - gesture.y)
      gesture.mode = step.mode
      if (step.mode === 'swipe' && event.cancelable) event.preventDefault()
      this.offset.set(step.offset)
    }
    const end = () => {
      const done = gesture !== null && swipeTicks(gesture.mode, this.offset())
      swiped = gesture?.mode === 'swipe'
      gesture = null
      this.offset.set(0)
      if (done) this.loSwipeLeft.emit()
    }
    const cancel = () => { gesture = null; this.offset.set(0) }
    // The click that ends a swipe opens nothing.
    const click = (event: MouseEvent) => {
      if (!swiped) return
      swiped = false
      event.preventDefault()
      event.stopPropagation()
    }
    host.addEventListener('touchstart', start, { passive: true })
    host.addEventListener('touchmove', move, { passive: false })
    host.addEventListener('touchend', end)
    host.addEventListener('touchcancel', cancel)
    host.addEventListener('click', click, { capture: true })
    inject(DestroyRef).onDestroy(() => {
      host.removeEventListener('touchstart', start)
      host.removeEventListener('touchmove', move)
      host.removeEventListener('touchend', end)
      host.removeEventListener('touchcancel', cancel)
      host.removeEventListener('click', click, { capture: true })
    })
  }
}
