import { Component, computed, effect, inject, signal, untracked } from '@angular/core'
import { toSignal } from '@angular/core/rxjs-interop'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router'
import { filter, map, startWith } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { DayService } from '@/app/core/navigation/day.service'
import { OfflineService } from '@/app/core/offline/offline.service'
import { AddButtonComponent, type AddAction } from '@/app/shared/ui/add-button.component'
import { SearchFieldComponent } from '@/app/shared/ui/search-field.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { askNotePlace } from './note-move-dialog.component'
import { hasTag, tagsOf, treeRows, unfoldedTo, type NoteRow } from './note-tree'
import { NotesApiService } from './notes-api.service'
import type { NoteState, NoteSummaryDto } from './notes.models'

const FOLDED_KEY = 'lifeos.notes.folded'
const EMPTY: Record<NoteState, string> = {
  active: 'Aucune page. Ajoute la première, ou note une idée avec « Noter ».', inbox: 'Rien à trier.',
  favorites: 'Aucun favori. L’étoile d’une page l’ajoute ici.', archived: 'Aucune archive.',
}

/**
 * The notes (ADR 0046): search, « À trier », favourites, archives and labels over the tree of pages. On the computer the page
 * opened shows beside it; on the phone it takes its place.
 */
@Component({
  selector: 'app-notes-page',
  standalone: true,
  imports: [AddButtonComponent, MatButtonModule, MatIconModule, RouterLink, RouterOutlet, SearchFieldComponent, SkeletonComponent],
  template: `
    <div class="notes" [class.has-page]="openId()" [class.is-writing]="writing()">
      <section class="list" aria-label="Liste des notes">
        <h1 class="lo-bar-title">Notes</h1>
        <app-search-field label="Rechercher dans les notes" placeholder="Titre, contenu, étiquette" [query]="query()" (queryChange)="query.set($event)" />
        <div class="lo-chips" role="group" aria-label="Vue">
          @for (v of views(); track v.state) {
            <button type="button" class="lo-filter-chip" [class.is-on]="state() === v.state" [attr.aria-pressed]="state() === v.state" (click)="show(v.state)">{{ v.label }}</button>
          }
        </div>
        @if (tags().length) {
          <div class="lo-chips" role="group" aria-label="Étiquettes">
            @for (t of tags(); track t) {
              <button type="button" class="lo-filter-chip" [class.is-on]="tag() === t" [attr.aria-pressed]="tag() === t" (click)="tag.set(tag() === t ? '' : t)">#{{ t }}</button>
            }
          </div>
        }
        @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
        @if (loading()) { <app-skeleton /> } @else {
          <div class="rows">
            @for (row of rows(); track row.note.id) {
              <div class="row" [class.is-on]="row.note.id === openId()" [style.padding-left.px]="row.depth * 20">
                @if (tree()) {
                  <button mat-icon-button type="button" class="fold" [class.is-hidden]="!row.children" [attr.aria-expanded]="row.open"
                    [attr.aria-label]="(row.open ? 'Replier ' : 'Déplier ') + row.note.name" (click)="fold(row)"><mat-icon svgIcon="chevron_right" [class.is-open]="row.open" /></button>
                }
                <a class="row-main" [routerLink]="['/notes/page', row.note.id]" [attr.aria-current]="row.note.id === openId() ? 'page' : null">
                  @if (row.note.icon) { <span class="icon" aria-hidden="true">{{ row.note.icon }}</span> } @else { <mat-icon svgIcon="notes" /> }
                  <span class="text"><span class="name">{{ row.note.name }}</span>
                    @if (!tree() && row.note.excerpt) { <span class="lo-row-sub excerpt">{{ row.note.excerpt }}</span> }</span>
                </a>
                @if (state() === 'inbox') { <button mat-stroked-button type="button" (click)="file(row.note)">Ranger</button> }
                @if (state() === 'archived') { <button mat-stroked-button type="button" (click)="restore(row.note)">Restaurer</button> }
              </div>
            } @empty { <p class="lo-empty">{{ query().trim() || tag() ? 'Aucune note ne correspond.' : empty() }}</p> }
          </div>
          <button mat-stroked-button type="button" class="add lo-desktop-only" (click)="add()"><mat-icon svgIcon="add" />Ajouter une page</button>
          <p class="lo-muted">Toi seul vois tes notes.</p>
        }
      </section>
      <div class="page"><router-outlet />
        @if (!openId()) { <p class="lo-empty lo-desktop-only">Choisis une page, ou ajoutes-en une.</p> }
      </div>
    </div>
    @if (!openId()) { <app-add-button [actions]="addActions" /> }
  `,
  styles: [`
    .notes { display: flex; align-items: flex-start; gap: 32px; }
    .list { display: flex; min-width: 0; flex-direction: column; gap: 12px; }
    app-search-field { flex: 0 0 auto; }
    .rows { display: flex; flex-direction: column; }
    .row { display: flex; min-height: 48px; align-items: center; border-radius: 12px; }
    .row.is-on { background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .row-main { display: flex; min-width: 0; min-height: 48px; flex: 1 1 auto; align-items: center; gap: 10px; padding: 6px 8px; border-radius: 12px; color: inherit; }
    .row-main:hover { background: color-mix(in srgb, var(--mat-sys-on-surface) 6%, transparent); }
    .row-main mat-icon { flex: 0 0 24px; color: var(--mat-sys-on-surface-variant); }
    .icon { flex: 0 0 24px; font-size: 19px; line-height: 1; text-align: center; }
    .text { display: flex; min-width: 0; flex-direction: column; }
    .name { font-weight: 500; overflow-wrap: anywhere; }
    .excerpt { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; overflow-wrap: anywhere; }
    .fold { flex: 0 0 auto; --mat-icon-button-state-layer-size: 40px; width: 40px; height: 40px; padding: 8px; }
    .fold.is-hidden { visibility: hidden; }
    .fold mat-icon { transition: transform 150ms ease; }
    .fold mat-icon.is-open { transform: rotate(90deg); }
    .add { align-self: flex-start; }
    .page { min-width: 0; flex: 1 1 auto; }
    @media (min-width: 761px) {
      .list { position: sticky; top: 0; max-height: calc(100dvh - 96px); flex: 0 0 316px; overflow-y: auto; padding: 4px 16px 4px 4px; border-right: 1px solid var(--mat-sys-outline-variant); }
    }
    @media (min-width: 761px) and (max-width: 1500px) { .is-writing .list { display: none; } }
    @media (max-width: 760px) {
      .list { flex: 1 1 auto; }
      .has-page .list, .notes:not(.has-page) .page { display: none; }
    }
  `],
})
export class NotesPageComponent {
  private readonly api = inject(NotesApiService)
  private readonly router = inject(Router)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly offline = inject(OfflineService)
  readonly writing = this.api.writing
  readonly query = signal('')
  readonly state = signal<NoteState>('active')
  readonly tag = signal('')
  readonly error = signal('')
  readonly loading = signal(true)
  /** The active pages, which give the tree, the labels and what waits « À trier »; then the list of another view or a search. */
  private readonly active = signal<NoteSummaryDto[]>([])
  private readonly shown = signal<NoteSummaryDto[] | null>(null)
  private readonly folded = signal(readFolded())
  readonly openId = toSignal(this.router.events.pipe(filter(event => event instanceof NavigationEnd), startWith(null),
    map(() => /^\/notes\/page\/([^/?#(]+)/.exec(this.router.url)?.[1] ?? null)), { initialValue: null })
  readonly views = computed(() => {
    const inbox = this.active().filter(note => note.isInbox).length
    return [
      { state: 'active' as const, label: 'Pages' }, { state: 'inbox' as const, label: inbox ? `À trier ${inbox}` : 'À trier' },
      { state: 'favorites' as const, label: 'Favoris' }, { state: 'archived' as const, label: 'Archives' },
    ]
  })
  readonly tags = computed(() => tagsOf(this.active()))
  readonly empty = computed(() => EMPTY[this.state()])
  /** The tree shows all the pages; a search, a label or another view lists what it finds, with a line of its text. */
  readonly tree = computed(() => this.state() === 'active' && !this.query().trim() && !this.tag())
  readonly rows = computed<NoteRow[]>(() => {
    if (this.tree()) return treeRows(this.active().filter(note => !note.isInbox), this.folded())
    const list = this.query().trim() || this.state() === 'archived' ? this.shown() ?? []
      : this.active().filter(note => this.state() === 'active' || (this.state() === 'inbox' ? note.isInbox : note.isFavorite))
    return list.filter(note => hasTag(note, this.tag())).map(note => ({ note, depth: 0, children: 0, open: false }))
  })
  readonly addActions: AddAction[] = [{ label: 'Ajouter une page', icon: 'add', run: () => void this.add() }]
  private asked = 0

  constructor() {
    // Read again after a change made by a page, a note sent at last, or a new day.
    effect(() => {
      this.api.changes()
      this.offline.replayed()
      untracked(() => void this.load())
    })
    effect(onCleanup => {
      const [query, state] = [this.query().trim(), this.state()]
      const timer = setTimeout(() => void this.search(query, state), query ? 250 : 0)
      onCleanup(() => clearTimeout(timer))
    })
    effect(() => {
      const [id, active] = [this.openId(), this.active()]
      untracked(() => this.folded.update(folded => unfoldedTo(active, folded, id)))
    })
    inject(DayService).onReload(() => this.load())
  }

  show(state: NoteState): void {
    this.state.set(state)
    this.tag.set('')
  }

  fold(row: NoteRow): void {
    this.folded.update(folded => {
      const next = new Set(folded)
      if (row.open) next.add(row.note.id)
      else next.delete(row.note.id)
      return next
    })
    writeFolded(this.folded())
  }

  async add(): Promise<void> {
    await this.run(async () => {
      const note = await this.api.create({ title: '', content: '' })
      await this.router.navigate(['/notes/page', note.id], { queryParams: { edit: 1 } })
    })
  }

  async file(note: NoteSummaryDto): Promise<void> {
    const place = await askNotePlace(this.dialog, { id: note.id, name: note.name, parentId: note.parentId, inbox: true, notes: this.active() })
    if (!place) return
    await this.run(async () => {
      const moved = await this.api.move(note.id, place.parentId)
      this.snack.open(moved.ancestors.length ? `Rangée dans « ${moved.ancestors.at(-1)!.name} »` : 'Rangée au premier niveau', undefined, { duration: 4000 })
    })
  }

  async restore(note: NoteSummaryDto): Promise<void> {
    await this.run(async () => {
      await this.api.restore(note.id)
      this.snack.open(`« ${note.name} » restaurée`, undefined, { duration: 4000 })
    })
  }

  private async load(): Promise<void> {
    await this.run(async () => this.active.set(await this.api.list('active')))
    this.loading.set(false)
    await this.search(this.query().trim(), this.state())
  }

  private async search(query: string, state: NoteState): Promise<void> {
    const asked = ++this.asked
    if (!query && state !== 'archived') { this.shown.set(null); return }
    await this.run(async () => {
      const found = await this.api.list(state, query)
      // Only the last question asked answers.
      if (asked === this.asked) this.shown.set(found)
    })
  }

  private async run(action: () => Promise<void>): Promise<void> {
    try { await action(); this.error.set('') } catch (error) { this.error.set(apiErrorMessage(error)) }
  }
}

/** The pages folded in the tree: a convenience of this device. */
function readFolded(): Set<string> {
  try { return new Set(JSON.parse(localStorage.getItem(FOLDED_KEY) ?? '[]') as string[]) } catch { return new Set() }
}

function writeFolded(folded: ReadonlySet<string>): void {
  try { localStorage.setItem(FOLDED_KEY, JSON.stringify([...folded])) } catch { /* private mode */ }
}
