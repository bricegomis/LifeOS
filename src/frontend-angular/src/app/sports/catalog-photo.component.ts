import { Component, input } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'
import { authenticatedImageUrl } from '@/app/shared/ui/authenticated-image'

/** A photo of the shared exercise catalogue (ADR 0028), loaded as an authenticated blob; an image icon without one. */
@Component({
  selector: 'app-catalog-photo',
  standalone: true,
  imports: [MatIconModule],
  host: { class: 'lo-media', '[class.is-fill]': 'fill()', '[style.width.px]': 'fill() ? null : size()', '[style.height.px]': 'fill() ? null : size()' },
  template: `
    @if (url(); as source) {
      <img [src]="source" [alt]="alt()" loading="lazy" />
    } @else {
      <span class="placeholder" aria-hidden="true"><mat-icon svgIcon="image" /></span>
    }
  `,
  styles: [`
    :host { display: block; overflow: hidden; flex: 0 0 auto; border-radius: 8px; }
    :host(.is-fill) { width: 100%; height: 100%; border-radius: 0; }
    img { display: block; width: 100%; height: 100%; object-fit: cover; }
    .placeholder {
      display: flex; width: 100%; height: 100%; align-items: center; justify-content: center;
      background: var(--mat-sys-surface-container-high); color: var(--mat-sys-on-surface-variant);
    }
  `],
})
export class CatalogPhotoComponent {
  readonly catalogId = input.required<string>()
  /** 0 = start, 1 = end. */
  readonly index = input(0)
  readonly count = input(1)
  readonly alt = input('')
  readonly size = input(56)
  readonly fill = input(false)
  readonly url = authenticatedImageUrl(() =>
    this.index() < this.count() ? `/sport/exercise-catalog/${encodeURIComponent(this.catalogId())}/photos/${this.index()}` : null)
}
