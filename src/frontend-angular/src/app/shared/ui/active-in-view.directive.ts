import { afterEveryRender, Directive, ElementRef, inject } from '@angular/core'
import { scrollToShow } from './active-in-view.ts'

/**
 * On a row of tabs or chips that scrolls sideways: brings the active one (`.is-on`) into view when it changes or
 * moves (counts loaded), and never fights a scroll made by hand in between.
 */
@Directive({ selector: '[loActiveInView]', standalone: true })
export class ActiveInViewDirective {
  constructor() {
    const row = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement
    let last: Element | null = null
    let lastLeft = 0
    afterEveryRender({
      read: () => {
        const active = row.querySelector('.is-on')
        if (!active) { last = null; return }
        const box = row.getBoundingClientRect()
        const chip = active.getBoundingClientRect()
        const left = chip.left - box.left + row.scrollLeft
        if (active === last && Math.abs(left - lastLeft) < 1) return
        last = active
        lastLeft = left
        const target = scrollToShow(left, chip.width, row.scrollLeft, row.clientWidth)
        if (target !== null) row.scrollLeft = target
      },
    })
  }
}
