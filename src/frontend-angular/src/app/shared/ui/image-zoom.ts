import { Component, Directive, ElementRef, inject, input } from '@angular/core'
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'

interface ImageViewerData {
  src: string
  alt: string
}

/** The picture at its full size on a dark backdrop; a click anywhere or Échap closes it. */
@Component({
  selector: 'app-image-viewer',
  standalone: true,
  imports: [MatButtonModule, MatIconModule],
  host: { '(click)': 'close()' },
  template: `
    <img [src]="data.src" [alt]="data.alt" />
    <button mat-icon-button type="button" class="close" (click)="close()" aria-label="Fermer" title="Fermer"><mat-icon svgIcon="close" /></button>
  `,
  styles: [`
    :host { position: relative; display: flex; align-items: center; justify-content: center; cursor: zoom-out; }
    img { display: block; max-width: calc(100vw - 32px); max-height: calc(100dvh - 32px); object-fit: contain; border-radius: 8px; }
    .close {
      position: fixed; top: max(8px, env(safe-area-inset-top)); right: 8px;
      background: var(--mat-sys-surface-container-high); color: var(--mat-sys-on-surface);
    }
  `],
})
export class ImageViewerComponent {
  readonly data = inject<ImageViewerData>(MAT_DIALOG_DATA)
  private readonly ref = inject(MatDialogRef<ImageViewerComponent>)
  close(): void { this.ref.close() }
}

/** Opens the picture `src` (an object or public URL) in full size. */
export function openImageViewer(dialog: MatDialog, src: string, alt: string): void {
  dialog.open(ImageViewerComponent, {
    data: { src, alt },
    panelClass: 'lo-image-viewer',
    backdropClass: 'lo-image-viewer-backdrop',
    maxWidth: '100vw',
    maxHeight: '100dvh',
    autoFocus: false,
    restoreFocus: true,
  })
}

/**
 * On an `<img>`: when `loZoom` is true, a click (or Entrée / Espace) shows the picture in full size.
 * The image components put it on their photo and turn it on with their `zoomable` input (detail pages).
 */
@Directive({
  selector: 'img[loZoom]',
  standalone: true,
  host: {
    '[class.lo-zoomable]': 'loZoom()',
    '[attr.role]': 'loZoom() ? "button" : null',
    '[attr.tabindex]': 'loZoom() ? 0 : null',
    '[attr.title]': 'loZoom() ? "Agrandir" : null',
    '(click)': 'open($event)',
    '(keydown.enter)': 'open($event)',
    '(keydown.space)': 'open($event)',
  },
})
export class ImageZoomDirective {
  readonly loZoom = input(false)
  private readonly dialog = inject(MatDialog)
  private readonly image = inject<ElementRef<HTMLImageElement>>(ElementRef)

  open(event: Event): void {
    if (!this.loZoom()) return
    event.preventDefault()
    event.stopPropagation()
    const img = this.image.nativeElement
    openImageViewer(this.dialog, img.src, img.alt)
  }
}
