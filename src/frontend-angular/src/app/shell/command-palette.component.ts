import { Component, computed, effect, inject, OnInit, signal } from '@angular/core'
import { MatDialogRef } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { firstValueFrom } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { isPageOn } from '@/app/core/usages/usages'
import { UsagesService } from '@/app/core/usages/usages.service'
import { paletteEntries, type PaletteEntry, type PaletteItem, type PaletteSource } from './palette'

interface Named { id: string, name?: string, title?: string, isArchived?: boolean }

/** Lists read for the palette, each from its module's endpoint; a failed read leaves its items out. */
const SOURCES: { kind: string, label: string, icon: string, path: string, query?: Record<string, string | boolean>, pick?: (body: unknown) => Named[], link: (id: string) => string }[] = [
  { kind: 'todo', label: 'Todo', icon: 'task_alt', path: '/tasks/todos', query: { state: 'open' }, link: id => `/tasks/todo/${id}` },
  { kind: 'task-routine', label: 'Routine du foyer', icon: 'event_repeat', path: '/tasks/routines', link: id => `/tasks/routine/${id}` },
  { kind: 'recipe', label: 'Recette', icon: 'restaurant', path: '/food/recipes', link: id => `/recipes/${id}` },
  { kind: 'food', label: 'Aliment', icon: 'nutrition', path: '/food/foods', link: id => `/foods/${id}` },
  { kind: 'book', label: 'Livre', icon: 'menu_book', path: '/reading/books', link: id => `/reading/book/${id}` },
  { kind: 'screen', label: 'Film ou série', icon: 'movie', path: '/screen/titles', link: id => `/screen/title/${id}` },
  { kind: 'game', label: 'Jeu de société', icon: 'casino', path: '/games/board-games', query: { state: 'any' }, link: id => `/games/game/${id}` },
  { kind: 'video-game', label: 'Jeu vidéo', icon: 'sports_esports', path: '/video-games/games', query: { state: 'any' }, link: id => `/video-games/game/${id}` },
  {
    kind: 'supplement', label: 'Complément', icon: 'medication', path: '/health/supplements', query: { includeStopped: false },
    pick: body => (body as { supplements: Named[] }).supplements, link: id => `/health/supplement/${id}`,
  },
]

/**
 * Ctrl K palette (ADR 0023): a search field, then pages, items and « Ajouter un todo ». ↑ ↓ choose, Entrée
 * opens, Échap closes. Closes with the link to open.
 */
@Component({
  selector: 'app-command-palette',
  standalone: true,
  imports: [MatIconModule],
  template: `
    <div class="palette">
      <label class="field">
        <mat-icon svgIcon="search" />
        <input type="search" placeholder="Aller à, chercher, créer…" aria-label="Aller à, chercher ou créer" autocomplete="off"
          [value]="query()" (input)="type($any($event.target).value)" (keydown)="key($event)" />
        <kbd>Échap</kbd>
      </label>
      <div class="results" role="listbox" aria-label="Résultats">
        @for (entry of entries(); track entry.key; let i = $index) {
          @if (i === 0 || entries()[i - 1]!.group !== entry.group) { <div class="group">{{ entry.group }}</div> }
          <button type="button" role="option" class="entry" [class.is-on]="i === active()" [attr.aria-selected]="i === active()"
            (mouseenter)="active.set(i)" (click)="ref.close(entry.link)">
            <mat-icon [svgIcon]="entry.icon" />
            <span class="text"><span class="label">{{ entry.label }}</span><span class="sub">{{ entry.sub }}</span></span>
            @if (i === active()) { <kbd>Entrée</kbd> }
          </button>
        }
      </div>
    </div>
  `,
  styles: [`
    .palette { display: flex; max-height: min(70vh, 560px); flex-direction: column; }
    .field { display: flex; align-items: center; gap: 12px; padding: 14px 16px; border-bottom: 1px solid var(--mat-sys-outline-variant); color: var(--mat-sys-on-surface-variant); }
    .field input { min-width: 0; flex: 1 1 auto; border: 0; background: transparent; color: var(--mat-sys-on-surface); font: var(--mat-sys-body-large); outline: none; }
    kbd { padding: 1px 6px; border: 1px solid var(--mat-sys-outline-variant); border-radius: 4px; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-small); }
    .results { overflow-y: auto; padding: 4px 0 8px; }
    .group { padding: 10px 16px 4px; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-medium); letter-spacing: .04em; text-transform: uppercase; }
    .entry { display: flex; width: 100%; align-items: center; gap: 12px; padding: 8px 16px; border: 0; background: transparent; color: var(--mat-sys-on-surface); text-align: left; }
    .entry.is-on { background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .entry mat-icon { flex: 0 0 auto; color: var(--mat-sys-primary); }
    .text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; }
    .label { overflow: hidden; font: var(--mat-sys-body-large); text-overflow: ellipsis; white-space: nowrap; }
    .sub { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
  `],
})
export class CommandPaletteComponent implements OnInit {
  readonly ref = inject<MatDialogRef<CommandPaletteComponent, string>>(MatDialogRef)
  private readonly api = inject(LifeosApiService)
  private readonly usages = inject(UsagesService)
  readonly query = signal('')
  readonly active = signal(0)
  private readonly sources = signal<PaletteSource[]>([])
  /** Notes found by the API in their title, text and labels (ADR 0046). */
  private readonly notes = signal<PaletteSource | null>(null)
  readonly entries = computed<PaletteEntry[]>(() => {
    const notes = this.notes()
    return paletteEntries(this.query(), notes ? [notes, ...this.sources()] : this.sources(), this.usages.off())
  })

  constructor() {
    effect(onCleanup => {
      const query = this.query().trim()
      if (query.length < 2 || this.usages.off().has('notes')) { this.notes.set(null); return }
      let current = true
      const timer = setTimeout(() => void firstValueFrom(this.api.get<Named[]>('/notes/pages', { query })).then(found => {
        if (!current) return
        const items = found.slice(0, 5).map(note => ({ id: note.id, label: note.name ?? '' }))
        this.notes.set({ kind: 'note', label: 'Note', icon: 'stylus_note', link: id => `/notes/page/${id}`, items, matched: true })
      }).catch(() => undefined), 200)
      onCleanup(() => { current = false; clearTimeout(timer) })
    })
  }

  async ngOnInit(): Promise<void> {
    const lists = await Promise.all(SOURCES.filter(source => isPageOn(source.link(''), this.usages.off())).map(async source => {
      try {
        const body = await firstValueFrom(this.api.get<unknown>(source.path, source.query))
        const named = (source.pick ? source.pick(body) : body as Named[]).filter(item => !item.isArchived)
        const items: PaletteItem[] = named.map(item => ({ id: item.id, label: item.name ?? item.title ?? '' })).filter(item => item.label)
        return { kind: source.kind, label: source.label, icon: source.icon, link: source.link, items }
      } catch { return null }
    }))
    this.sources.set(lists.filter((list): list is PaletteSource => list !== null))
  }

  type(value: string): void {
    this.query.set(value)
    this.active.set(0)
  }

  key(event: KeyboardEvent): void {
    const count = this.entries().length
    if (event.key === 'ArrowDown') { this.active.set((this.active() + 1) % Math.max(1, count)); event.preventDefault() }
    else if (event.key === 'ArrowUp') { this.active.set((this.active() - 1 + count) % Math.max(1, count)); event.preventDefault() }
    else if (event.key === 'Enter') {
      const entry = this.entries()[this.active()]
      if (entry) this.ref.close(entry.link)
      event.preventDefault()
    }
  }
}
