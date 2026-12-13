import { Component, input } from '@angular/core'
import { authenticatedImageUrl } from '@/app/shared/ui/authenticated-image'
import { ImageZoomDirective } from '@/app/shared/ui/image-zoom'

/** A photo of a done session (ADR 0036), served by the API and loaded as a blob; a click shows it in full size. */
@Component({
  selector: 'app-session-photo',
  standalone: true,
  imports: [ImageZoomDirective],
  host: { class: 'lo-media' },
  template: `@if (url(); as source) { <img [loZoom]="true" [src]="source" [alt]="alt()" /> } @else { <span class="placeholder" aria-hidden="true"></span> }`,
  styles: [`
    :host { display: block; overflow: hidden; width: 100%; aspect-ratio: 4 / 3; border-radius: 12px; background: var(--mat-sys-surface-container-high); }
    img { display: block; width: 100%; height: 100%; object-fit: cover; }
    .placeholder { display: block; width: 100%; height: 100%; }
  `],
})
export class SessionPhotoComponent {
  readonly sessionId = input.required<string>()
  readonly photoId = input.required<string>()
  readonly alt = input('Photo de la séance')
  readonly url = authenticatedImageUrl(() =>
    `/sport/sessions/${encodeURIComponent(this.sessionId())}/photos/${encodeURIComponent(this.photoId())}`)
}
