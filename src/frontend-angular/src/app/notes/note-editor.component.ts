import { afterNextRender, Component, DestroyRef, effect, ElementRef, inject, input, output, untracked, viewChild } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { autocompletion, startCompletion, type CompletionContext, type CompletionResult } from '@codemirror/autocomplete'
import { defaultKeymap, history, historyKeymap, indentLess, indentMore, redo, undo } from '@codemirror/commands'
import { markdown, markdownLanguage } from '@codemirror/lang-markdown'
import { HighlightStyle, syntaxHighlighting } from '@codemirror/language'
import { Annotation, EditorState, type Extension } from '@codemirror/state'
import { Decoration, type DecorationSet, EditorView, keymap, MatchDecorator, placeholder, ViewPlugin, type ViewUpdate } from '@codemirror/view'
import { tags } from '@lezer/highlight'
import type { NoteSummaryDto } from './notes.models'
import { applyTool, insertBlock, type TextEdit, type Tool } from './note-text'
import { linkChanges, linkTo } from './wiki-links'

const TOOLS: { tool: Tool, label: string, icon: string }[] = [
  { tool: 'heading', label: 'Titre', icon: 'title' },
  { tool: 'bold', label: 'Gras', icon: 'format_bold' },
  { tool: 'list', label: 'Liste', icon: 'format_list_bulleted' },
  { tool: 'task', label: 'Case à cocher', icon: 'check_box' },
]
const MORE_TOOLS: { tool: Tool, label: string, icon: string }[] = [
  { tool: 'table', label: 'Tableau', icon: 'table' },
  { tool: 'quote', label: 'Citation', icon: 'format_quote' },
  { tool: 'code', label: 'Code', icon: 'code' },
  { tool: 'details', label: 'Section repliable', icon: 'unfold_more' },
]

/** A change coming from the page, not from the keyboard. */
const outside = Annotation.define<boolean>()

/** The id of a linked page is written in the text, never shown: `[[3f2a…|Titre]]` reads `[[Titre]]`, and `[Devis.pdf](files/3f2a…)` reads `[Devis.pdf]`. */
const linkIds = new MatchDecorator({ regexp: /(?<=\[\[)[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}\||(?<=\])\(files\/[0-9a-f-]{36}\)/gi, decoration: Decoration.replace({}) })
const hiddenIds = ViewPlugin.fromClass(class {
  decorations: DecorationSet
  constructor(view: EditorView) { this.decorations = linkIds.createDeco(view) }
  update(update: ViewUpdate): void { this.decorations = linkIds.updateDeco(update, this.decorations) }
}, {
  decorations: plugin => plugin.decorations,
  provide: plugin => EditorView.atomicRanges.of(view => view.plugin(plugin)?.decorations ?? Decoration.none),
})

const colours = HighlightStyle.define([
  { tag: tags.heading1, fontSize: '1.35em', fontWeight: '600' },
  { tag: tags.heading2, fontSize: '1.2em', fontWeight: '600' },
  { tag: tags.heading, fontWeight: '600' },
  { tag: tags.strong, fontWeight: '700' },
  { tag: tags.emphasis, fontStyle: 'italic' },
  { tag: tags.strikethrough, textDecoration: 'line-through' },
  { tag: [tags.link, tags.url], color: 'var(--mat-sys-primary)' },
  { tag: tags.monospace, color: 'var(--mat-sys-tertiary)' },
  { tag: tags.quote, color: 'var(--mat-sys-on-surface-variant)' },
  { tag: [tags.processingInstruction, tags.contentSeparator], color: 'var(--mat-sys-outline)' },
])

const theme = EditorView.theme({
  '&': { backgroundColor: 'transparent', color: 'var(--mat-sys-on-surface)', fontSize: '16px' },
  '&.cm-focused': { outline: 'none' },
  '.cm-scroller': { fontFamily: 'ui-monospace, Menlo, Consolas, monospace', lineHeight: '1.6' },
  '.cm-content': { padding: '16px 0 96px', caretColor: 'var(--mat-sys-primary)', minHeight: '240px' },
  '.cm-line': { padding: '0' },
  '.cm-placeholder': { color: 'var(--mat-sys-on-surface-variant)' },
  '.cm-tooltip.cm-tooltip-autocomplete': {
    border: '0', borderRadius: '12px', padding: '8px', backgroundColor: 'var(--mat-sys-surface-container-high)', boxShadow: 'var(--mat-sys-level2)',
  },
  '.cm-tooltip.cm-tooltip-autocomplete > ul': { fontFamily: 'inherit', maxHeight: '264px', maxWidth: 'min(420px, calc(100vw - 48px))' },
  '.cm-tooltip.cm-tooltip-autocomplete > ul > li': {
    display: 'flex', alignItems: 'center', gap: '8px', minHeight: '44px', padding: '4px 12px', borderRadius: '8px', color: 'var(--mat-sys-on-surface)',
  },
  '.cm-tooltip.cm-tooltip-autocomplete > ul > li[aria-selected]': { backgroundColor: 'var(--mat-sys-secondary-container)', color: 'var(--mat-sys-on-secondary-container)' },
  '.cm-completionLabel': { overflow: 'hidden', textOverflow: 'ellipsis', fontSize: '15px' },
  '.cm-completionDetail': { marginLeft: 'auto', fontStyle: 'normal', color: 'var(--mat-sys-on-surface-variant)', fontSize: '13px' },
})

const plain = (text: string): string => text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLocaleLowerCase('fr').replaceAll('’', '\'')

/**
 * The Markdown text of a page (ADR 0046): CodeMirror, whose text stays editable by the phone's own keyboard, under a toolbar.
 * `[[` offers the pages to link, or to link one still to create.
 */
@Component({
  selector: 'app-note-editor',
  standalone: true,
  imports: [MatButtonModule, MatIconModule],
  template: `
    <div class="tools" role="toolbar" aria-label="Mise en forme">
      @for (t of tools; track t.tool) {
        <button mat-icon-button type="button" (mousedown)="$event.preventDefault()" (click)="press(t.tool)" [attr.aria-label]="t.label" [title]="t.label"><mat-icon [svgIcon]="t.icon" /></button>
      }
      <button mat-icon-button type="button" (mousedown)="$event.preventDefault()" (click)="link()" aria-label="Lier une page" title="Lier une page"><mat-icon svgIcon="link" /></button>
      <button mat-icon-button type="button" (mousedown)="$event.preventDefault()" (click)="file.click()" aria-label="Image ou PDF" title="Image ou PDF"><mat-icon svgIcon="image" /></button>
      <input #file class="sr-only" type="file" multiple accept="image/*,application/pdf" tabindex="-1" aria-hidden="true" (change)="pick($event)" />
      @for (t of moreTools; track t.tool) {
        <button mat-icon-button type="button" (mousedown)="$event.preventDefault()" (click)="press(t.tool)" [attr.aria-label]="t.label" [title]="t.label"><mat-icon [svgIcon]="t.icon" /></button>
      }
      <button mat-icon-button type="button" (mousedown)="$event.preventDefault()" (click)="undo()" aria-label="Annuler la frappe" title="Annuler la frappe"><mat-icon svgIcon="undo" /></button>
      <button mat-icon-button type="button" (mousedown)="$event.preventDefault()" (click)="redo()" aria-label="Rétablir la frappe" title="Rétablir la frappe"><mat-icon svgIcon="redo" /></button>
    </div>
    <div #host class="host"></div>
  `,
  styles: [`
    :host { display: flex; min-width: 0; flex-direction: column; }
    .tools {
      position: sticky; top: 0; z-index: 2; display: flex; overflow-x: auto; margin: 0 -12px; border-bottom: 1px solid var(--mat-sys-outline-variant);
      background: var(--mat-sys-surface); scrollbar-width: none;
    }
    .tools::-webkit-scrollbar { display: none; }
    .tools > * { flex: 0 0 auto; }
    @media (min-width: 761px) { .tools { flex-wrap: wrap; } }
  `],
})
export class NoteEditorComponent {
  readonly value = input.required<string>()
  /** Pages offered after `[[`. */
  readonly pages = input<readonly NoteSummaryDto[]>([])
  readonly typed = output<string>()
  /** Files chosen, pasted or dropped on the text; their line is written by `insert` once they are stored. */
  readonly files = output<File[]>()
  readonly tools = TOOLS
  readonly moreTools = MORE_TOOLS
  private readonly host = viewChild.required<ElementRef<HTMLElement>>('host')
  private view: EditorView | null = null

  constructor() {
    afterNextRender(() => {
      this.view = new EditorView({ parent: this.host().nativeElement, state: EditorState.create({ doc: this.value(), extensions: this.extensions() }) })
    })
    inject(DestroyRef).onDestroy(() => this.view?.destroy())
    // The page's text changed without the keyboard: a link found its page, another version was taken.
    effect(() => {
      const value = this.value()
      untracked(() => {
        if (!this.view) return
        const changes = linkChanges(this.view.state.doc.toString(), value)
        if (changes.length) this.view.dispatch({ changes, annotations: outside.of(true) })
      })
    })
  }

  focus(): void { this.view?.focus() }
  undo(): void { if (this.view) undo(this.view) }
  redo(): void { if (this.view) redo(this.view) }

  press(tool: Tool): void { this.edit((text, from, to) => applyTool(tool, text, from, to)) }

  pick(event: Event): void {
    const field = event.target as HTMLInputElement
    const files = [...field.files ?? []]
    field.value = ''
    if (files.length) this.files.emit(files)
  }

  /** Adds a block (a picture, a file) where the cursor is. */
  insert(block: string): void { this.edit((text, _from, to) => insertBlock(text, to, block)) }

  link(): void {
    if (!this.view) return
    const { from, to } = this.view.state.selection.main
    const chosen = this.view.state.sliceDoc(from, to).replace(/[[\]|\n]/g, ' ').trim()
    this.view.dispatch({ changes: { from, to, insert: `[[${chosen}` }, selection: { anchor: from + 2 + chosen.length }, userEvent: 'input.type' })
    this.view.focus()
    startCompletion(this.view)
  }

  private edit(build: (text: string, from: number, to: number) => TextEdit): void {
    if (!this.view) return
    const { from, to } = this.view.state.selection.main
    const edit = build(this.view.state.doc.toString(), from, to)
    this.view.dispatch({
      changes: { from: edit.from, to: edit.to, insert: edit.insert }, selection: { anchor: edit.selectFrom, head: edit.selectTo }, scrollIntoView: true, userEvent: 'input',
    })
    this.view.focus()
  }

  private extensions(): Extension[] {
    return [
      history(), hiddenIds, theme, syntaxHighlighting(colours), EditorView.lineWrapping, placeholder('Écris en Markdown. [[ pour lier une page.'),
      markdown({ base: markdownLanguage }),
      autocompletion({ override: [context => this.offer(context)], icons: false, activateOnTyping: true }),
      keymap.of([
        { key: 'Mod-b', run: () => { this.press('bold'); return true } },
        // Tab moves a list item; elsewhere it leaves the text, as everywhere on the page.
        { key: 'Tab', run: view => inList(view.state) && indentMore(view), shift: view => inList(view.state) && indentLess(view) },
        ...defaultKeymap, ...historyKeymap,
      ]),
      EditorView.contentAttributes.of({ 'aria-label': 'Contenu en Markdown', spellcheck: 'true', autocapitalize: 'sentences', autocorrect: 'on' }),
      EditorView.domEventHandlers({
        // A copied table brings its picture along: the text wins.
        paste: event => !event.clipboardData?.getData('text/plain') && this.takeFiles(event.clipboardData?.files, event),
        drop: (event, view) => {
          const at = view.posAtCoords({ x: event.clientX, y: event.clientY })
          if (event.dataTransfer?.files.length && at !== null) view.dispatch({ selection: { anchor: at } })
          return this.takeFiles(event.dataTransfer?.files, event)
        },
      }),
      EditorView.updateListener.of(update => {
        if (update.docChanged && !update.transactions.some(transaction => transaction.annotation(outside))) this.typed.emit(update.state.doc.toString())
      }),
    ]
  }

  private takeFiles(files: FileList | undefined, event: Event): boolean {
    if (!files?.length) return false
    event.preventDefault()
    this.files.emit([...files])
    return true
  }

  private offer(context: CompletionContext): CompletionResult | null {
    const before = context.matchBefore(/\[\[[^[\]|\n]*$/)
    if (!before) return null
    const typed = before.text.slice(2)
    const wanted = plain(typed.trim())
    const found = this.pages().filter(page => plain(page.name).includes(wanted))
      .sort((a, b) => Number(!plain(a.name).startsWith(wanted)) - Number(!plain(b.name).startsWith(wanted)) || a.name.localeCompare(b.name, 'fr'))
    const put = (link: string) => (view: EditorView, _completion: unknown, from: number, to: number): void => {
      const after = view.state.sliceDoc(to, to + 2) === ']]' ? 2 : 0
      view.dispatch({ changes: { from, to: to + after, insert: link }, selection: { anchor: from + link.length }, userEvent: 'input.complete' })
    }
    const options = found.slice(0, 20).map(page => ({ label: `${page.icon ? `${page.icon} ` : ''}${page.name}`, apply: put(linkTo(page.id, page.name)) }))
    if (typed.trim() && !this.pages().some(page => plain(page.title) === wanted))
      options.push({ label: `Lier « ${typed.trim()} », page à créer`, apply: put(`[[${typed.trim()}]]`) })
    return { from: before.from, options, filter: false }
  }
}

function inList(state: EditorState): boolean {
  return /^\s*(?:[-*+]|\d+[.)])\s/.test(state.doc.lineAt(state.selection.main.head).text)
}
