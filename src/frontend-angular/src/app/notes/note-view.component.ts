import { Component, effect, ElementRef, inject, input, output, ViewEncapsulation } from '@angular/core'
import DOMPurify from 'dompurify'
import { renderNote, SAFE_HTML } from './note-markdown'
import type { NoteRefDto } from './notes.models'

/**
 * A page as it reads (ADR 0046): its Markdown turned into HTML, always cleaned by DOMPurify before it is shown. Checkboxes tick
 * their line; a link opens its page or creates the missing one.
 */
@Component({
  selector: 'app-note-view',
  standalone: true,
  template: '',
  encapsulation: ViewEncapsulation.None,
  host: { class: 'note-view', '(click)': 'click($event)' },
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
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement

  constructor() {
    effect(() => {
      const fragment = DOMPurify.sanitize(renderNote(this.content(), this.links(), this.editable()), { ...SAFE_HTML, RETURN_DOM_FRAGMENT: true })
      if (!fragment) return
      // A tick draws the page again: the sections unfolded by hand stay so.
      const open = [...this.element.querySelectorAll('details')].map(details => details.open)
      fragment.querySelectorAll('details').forEach((details, index) => { if (open[index]) details.open = true })
      this.element.replaceChildren(fragment)
    })
  }

  click(event: MouseEvent): void {
    const target = event.target as HTMLElement
    const line = target.closest<HTMLElement>('input[data-line]')?.dataset['line']
    if (line !== undefined) { this.ticked.emit(Number(line)); return }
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
