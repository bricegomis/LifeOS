import { afterRenderEffect, Component, ElementRef, inject, input } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { whenNearView } from './near-view'
import type { Pager } from './pager'

/** Distance to the end of the list, in pixels, at which the next items are added: before the user sees the end. */
const AHEAD = 800

/**
 * The end of a long list (ADR 0041): adds the next items by itself when the scroll comes near, or on a click. Shows nothing
 * once the whole list is there.
 */
@Component({
  selector: 'app-show-more',
  standalone: true,
  imports: [MatButtonModule],
  template: `
    @if (pager().remaining(); as left) {
      <button mat-stroked-button type="button" (click)="pager().more()">Afficher plus ({{ left }} restant{{ left > 1 ? 's' : '' }})</button>
    }
  `,
  styles: [`
    :host { display: flex; justify-content: center; }
    button { margin-top: 12px; }
  `],
})
export class ShowMoreComponent {
  readonly pager = input.required<Pager<unknown>>()

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement
    // Watched again after each page: the end may still be near once the new items are drawn.
    afterRenderEffect(onCleanup => {
      const pager = this.pager()
      if (pager.remaining()) onCleanup(whenNearView(host, AHEAD, () => pager.more()))
    })
  }
}
