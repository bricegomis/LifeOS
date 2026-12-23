import { Component, DestroyRef, effect, ElementRef, inject, input, output, ViewEncapsulation } from '@angular/core'
import { MatDialog } from '@angular/material/dialog'
import DOMPurify from 'dompurify'
import { openImageViewer } from '@/app/shared/ui/image-zoom'
import { renderNote, SAFE_HTML } from './note-markdown'
import { NotesApiService } from './notes-api.service'
import type { NoteRefDto } from './notes.models'

/**
 * A page as it reads (ADR 0046): its Markdown turned into HTML, always cleaned by DOMPurify before it is shown. Checkboxes tick
 * their line; a link opens its page or creates the missing one. The API serves files to their author only: pictures are loaded
 * with the session, once, and a file opens when it is pressed.
 */
@Component({
  selector: 'app-note-view',
  standalone: true,
  template: '',
  encapsulation: ViewEncapsulation.None,
  host: { class: 'note-view', '(click)': 'click($event)', '(keydown.enter)': 'zoom($event)' },
  styles: [`
    .note-view { display: block; min-width: 0; font: var(--mat-sys-body-large); line-height: 1.55; overflow-wrap: anywhere; }
    .note-view > :first-child { margin-top: 0; }
    .note-view p, .note-view ul, .note-view ol, .note-view blockquote, .note-view pre, .note-view .table, .note-view details { margin: 0 0 14px; }
    .note-view h1, .note-view h2, .note-view h3, .note-view h4, .note-view h5, .note-view h6 { margin: 22px 0 8px; font-weight: 600; line-height: 1.3; }
    .note-view h1 { font-size: 24px; } .note-view h2 { font-size: 20px; } .note-view h3 { font-size: 17px; }
    .note-view h4, .note-view h5, .note-view h6 { font-size: 16px; }
    .note-view ul, .note-view ol { padding-left: 24px; }
    .note-view li > ul, .note-view li > ol, .note-view li > p { margin-bottom: 0; }
    .note-view li { margin: 2px 0; }
    .note-view li.task { margin-left: -24px; list-style: none; padding-left: 40px; }
    .note-view li.task > input, .note-view li.task > p > input { width: 20px; height: 20px; margin: 2px 12px 0 -32px; accent-color: var(--mat-sys-primary); vertical-align: top; }
    .note-view li.task > input:not(:disabled), .note-view li.task > p > input:not(:disabled) { cursor: pointer; }
    .note-view a { font-weight: 500; }
    .note-view a.wiki { border-bottom: 1px solid; text-decoration: none; }
    .note-view .wiki.is-missing { border-bottom: 1px dashed; color: var(--mat-sys-tertiary); }
    .note-view .to-create { font-size: 13px; }
    .note-view blockquote { padding: 10px 16px; border-left: 4px solid var(--mat-sys-primary); border-radius: 8px; background: var(--mat-sys-surface-container); }
    .note-view blockquote > :last-child, .note-view details > :last-child { margin-bottom: 0; }
    .note-view code { padding: 1px 5px; border-radius: 4px; background: var(--mat-sys-surface-container-high); font-family: ui-monospace, Menlo, Consolas, monospace; font-size: .9em; }
    .note-view pre { overflow-x: auto; padding: 14px 16px; border-radius: 12px; background: var(--mat-sys-inverse-surface); color: var(--mat-sys-inverse-on-surface); line-height: 1.5; }
    .note-view pre code { padding: 0; background: transparent; font-size: 14px; overflow-wrap: normal; }
    .note-view .table { overflow-x: auto; }
    .note-view table { width: 100%; border-collapse: collapse; font-size: 14px; overflow-wrap: normal; }
    .note-view th, .note-view td { padding: 8px 12px; border: 1px solid var(--mat-sys-outline-variant); text-align: left; }
    .note-view th { background: var(--mat-sys-surface-container); font-weight: 600; }
    .note-view details { padding: 0 16px 12px; border: 1px solid var(--mat-sys-outline-variant); border-radius: 12px; }
    .note-view details:not([open]) { padding-bottom: 0; }
    .note-view summary { min-height: 48px; padding: 12px 0; font-weight: 600; cursor: pointer; }
    .note-view img { display: block; max-width: 100%; min-height: 48px; max-height: 70vh; border-radius: 12px; background: var(--mat-sys-surface-container); cursor: zoom-in; }
    .note-view img.is-unavailable { padding: 12px; cursor: default; font-size: 14px; }
    .note-view hr { margin: 20px 0; border: 0; border-top: 1px solid var(--mat-sys-outline-variant); }
  `],
})
export class NoteViewComponent {
  readonly content = input.required<string>()
  readonly links = input<readonly NoteRefDto[]>([])
  readonly editable = input(true)
  /** The line of the checkbox pressed. */
  readonly ticked = output<number>()
  readonly opened = output<string>()
  readonly created = output<string>()
  readonly fileOpened = output<string>()
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement

  private readonly api = inject(NotesApiService)
  private readonly dialog = inject(MatDialog)
  /** Addresses of the pictures already loaded: the preview is drawn again at each key. */
  private readonly pictures = new Map<string, string>()
  private readonly loading = new Set<string>()
  private gone = false

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.gone = true
      this.pictures.forEach(url => URL.revokeObjectURL(url))
    })
    effect(() => {
      const fragment = DOMPurify.sanitize(renderNote(this.content(), this.links(), this.editable()), { ...SAFE_HTML, RETURN_DOM_FRAGMENT: true })
      if (!fragment) return
      // A tick draws the page again: the sections unfolded by hand stay so.
      const open = [...this.element.querySelectorAll('details')].map(details => details.open)
      fragment.querySelectorAll('details').forEach((details, index) => { if (open[index]) details.open = true })
      this.element.replaceChildren(fragment)
      const wanted = [...this.element.querySelectorAll<HTMLImageElement>('img[data-file]')]
      wanted.forEach(image => { image.tabIndex = 0; image.setAttribute('role', 'button') })
      new Set(wanted.map(image => image.dataset['file']!)).forEach(id => void this.load(id))
    })
  }

  private async load(id: string): Promise<void> {
    const known = this.pictures.get(id)
    if (known) { this.paint(id, known); return }
    if (this.loading.has(id)) return
    this.loading.add(id)
    try {
      const blob = await this.api.file(id)
      if (this.gone) return
      // Only a picture is drawn; the API checked its content when it was added.
      if (!blob.type.startsWith('image/')) throw new Error('not a picture')
      const url = URL.createObjectURL(blob)
      this.pictures.set(id, url)
      this.paint(id, url)
    } catch {
      this.images(id).forEach(image => { image.classList.add('is-unavailable'); image.alt = `Image indisponible : ${image.alt}` })
    } finally { this.loading.delete(id) }
  }

  private images(id: string): HTMLImageElement[] {
    return [...this.element.querySelectorAll<HTMLImageElement>('img[data-file]')].filter(image => image.dataset['file'] === id)
  }

  private paint(id: string, url: string): void { this.images(id).forEach(image => { image.src = url }) }

  zoom(event: Event): void {
    const image = event.target as HTMLImageElement
    if (image.tagName === 'IMG' && image.src) openImageViewer(this.dialog, image.src, image.alt)
  }

  click(event: MouseEvent): void {
    const target = event.target as HTMLElement
    const line = target.closest<HTMLElement>('input[data-line]')?.dataset['line']
    if (line !== undefined) { this.ticked.emit(Number(line)); return }
    if (target.tagName === 'IMG') { event.preventDefault(); this.zoom(event); return }
    const file = target.closest<HTMLElement>('a[data-file]')?.dataset['file']
    if (file) { event.preventDefault(); this.fileOpened.emit(file); return }
    const link = target.closest<HTMLElement>('a[data-note], a[data-create]')
    if (!link) return
    const { note, create } = link.dataset
    // Ctrl or the middle button opens a page in another tab, as any link.
    if (note && (event.ctrlKey || event.metaKey || event.shiftKey)) return
    event.preventDefault()
    if (note) this.opened.emit(note)
    else if (create) this.created.emit(create)
  }
}
