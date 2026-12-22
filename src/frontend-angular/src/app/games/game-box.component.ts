import { Component, computed, input } from '@angular/core'
import { authenticatedImageUrl } from '@/app/shared/ui/authenticated-image'
import { ImageZoomDirective } from '@/app/shared/ui/image-zoom'
import { initial } from '@/app/shared/ui/library-rules'

/**
 * A board game box served by the API (authenticated, so loaded as a blob), square like most boxes; without one, the name on a
 * tonal background (ADR 0029).
 */
@Component({
  selector: 'app-game-box',
  standalone: true,
  imports: [ImageZoomDirective],
  host: { class: 'lo-media', '[style.width]': 'width() || null', '[style.aspect-ratio]': '"1 / 1"' },
  template: `
    @if (url(); as source) {
      <img [loZoom]="zoomable()" [src]="source" [alt]="alt()" />
    } @else if (showName()) {
      <span class="blank" [attr.aria-hidden]="alt() ? null : true" [attr.role]="alt() ? 'img' : null" [attr.aria-label]="alt() || null">
        <span class="blank-name" lang="fr">{{ name() }}</span>
      </span>
    } @else {
      <span class="blank is-small" aria-hidden="true">{{ letter() }}</span>
    }
  `,
  styles: [`
    :host { display: block; overflow: hidden; flex: 0 0 auto; border-radius: 8px; }
    img { display: block; width: 100%; height: 100%; object-fit: cover; }
    .blank {
      display: flex; box-sizing: border-box; width: 100%; height: 100%; align-items: flex-end; padding: 10px; overflow: hidden;
      background: var(--mat-sys-tertiary-container); color: var(--mat-sys-on-tertiary-container); font-weight: 700; line-height: 1.2;
    }
    .blank-name { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 4; overflow-wrap: break-word; hyphens: auto; font-size: 14px; }
    .blank.is-small { align-items: center; justify-content: center; padding: 0; font-size: 18px; }
  `],
})
export class GameBoxComponent {
  readonly gameId = input.required<string>()
  readonly hasImage = input(false)
  readonly name = input('')
  /** Changes when the box was replaced, to reload it. */
  readonly version = input('')
  readonly alt = input('')
  /** A click shows the picture in full size (detail pages). */
  readonly zoomable = input(false)
  /** CSS width (none: the width the page's CSS gives, full width by default); square. */
  readonly width = input('')
  /** The name on a blank box; the initial alone on small ones. */
  readonly showName = input(true)
  readonly letter = computed(() => initial(this.name()))
  readonly url = authenticatedImageUrl(() => {
    this.version()
    return this.hasImage() && this.gameId() ? `/games/board-games/${encodeURIComponent(this.gameId())}/image` : null
  })
}
