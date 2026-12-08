import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { ListPageComponent } from '@/app/shared/ui/list-page.component'
import { BookCoverComponent } from './book-cover.component'
import { BookDialogComponent, type BookDialogData, type BookDialogResult } from './book-dialog.component'
import { ReadingApiService } from './reading-api.service'
import type { BookDto, BookFormat, BookSeriesDto, BookState } from './reading.models'
import {
  cardMeta, filterBooks, filterSeries, FORMATS, formatInfo, genresOf, type LibraryTab, seriesSummary, seriesTileMeta, STATES, TABS, tabCounts, tabOf, tomeLabel,
} from './reading-rules'
import { SeriesDialogComponent, type SeriesDialogData, type SeriesDialogResult } from './series-dialog.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'

const VIEW_KEY = 'lifeos.reading.view'

/**
 * « Livres et BD » (ADR 0022): tabs by state (« Tous » leaves « Pas envie » out) and a « Séries » tab (`?tab=series`),
 * a search on title, authors, series and genres, chips by format and genre, then covers in a grid or a list. A series
 * shows its own cover, else its first tome's. Filled by hand or by Claude.
 */
@Component({
  selector: 'app-library-page',
  standalone: true,
  imports: [SkeletonComponent, BookCoverComponent, ListPageComponent, MatButtonToggleModule, MatIconModule, RouterLink],
  template: `
    <app-list-page heading="Livres et BD" intro="Les livres et BD lus, en cours, à lire ou écartés, et leurs séries."
      [addLabel]="tab() === 'series' ? 'Nouvelle série' : 'Ajouter un livre'" [(query)]="query" (add)="add()">
      <div class="tabs" role="group" aria-label="État">
        @for (t of tabs; track t.value) {
          <button type="button" class="tab" [class.is-on]="tab() === t.value" [attr.aria-pressed]="tab() === t.value" (click)="setTab(t.value)">
            {{ t.label }} <span class="tab-count">{{ counts()[t.value] }}</span>
          </button>
        }
      </div>

      <div class="chips">
        @if (tab() !== 'series') {
          <div class="lo-chips" role="group" aria-label="Format">
            @for (f of formats; track f.value) {
              <button type="button" class="lo-filter-chip" [class.is-on]="format() === f.value" [attr.aria-pressed]="format() === f.value"
                (click)="format.set(format() === f.value ? null : f.value)"><mat-icon [svgIcon]="f.icon" />{{ f.label }}</button>
            }
          </div>
          @if (genres().length) {
            <div class="lo-chips" role="group" aria-label="Genre">
              @for (g of genres(); track g) {
                <button type="button" class="lo-filter-chip" [class.is-on]="genre() === g" [attr.aria-pressed]="genre() === g"
                  (click)="genre.set(genre() === g ? null : g)">{{ g }}</button>
              }
            </div>
          }
        }
        <mat-button-toggle-group class="view" [value]="view()" (change)="setView($event.value)" aria-label="Affichage" hideSingleSelectionIndicator>
          <mat-button-toggle value="grid" aria-label="Grille de couvertures" title="Grille de couvertures"><mat-icon svgIcon="grid_view" /></mat-button-toggle>
          <mat-button-toggle value="list" aria-label="Liste" title="Liste"><mat-icon svgIcon="view_list" /></mat-button-toggle>
        </mat-button-toggle-group>
      </div>

      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (loaded() && tab() === 'series') {
        @if (!shownSeries().length) {
          <p class="lo-empty">{{ series().length ? 'Aucune série ne correspond.' : 'Aucune série. Ajoute par exemple « Dune » avec ses 6 tomes.' }}</p>
        } @else if (view() === 'grid') {
          <div class="grid">
            @for (s of shownSeries(); track s.id) {
              <a class="tile" [routerLink]="['/reading/series', s.id]" [attr.aria-label]="'Série ' + s.name">
                <span class="tile-cover">
                  <app-book-cover [seriesId]="s.hasImage ? s.id : ''" [bookId]="s.coverBookId ?? ''" [hasImage]="s.hasImage || !!s.coverBookId"
                    [title]="s.name" [version]="s.updatedAt" />
                </span>
                <span class="tile-title">{{ s.name }}</span>
                <span class="tile-sub">{{ seriesTile(s) }}</span>
              </a>
            }
          </div>
        } @else {
          <div class="lo-list">
            @for (s of shownSeries(); track s.id) {
              <a class="lo-row row" [routerLink]="['/reading/series', s.id]">
                <span class="lo-row-main">
                  <app-book-cover width="40px" [showTitle]="false" [seriesId]="s.hasImage ? s.id : ''" [bookId]="s.coverBookId ?? ''"
                    [hasImage]="s.hasImage || !!s.coverBookId" [title]="s.name" [version]="s.updatedAt" />
                  <span class="lo-row-text">
                    <span class="lo-row-title">{{ s.name }}</span>
                    <span class="lo-row-sub">{{ seriesSub(s) }}</span>
                  </span>
                </span>
              </a>
            }
          </div>
        }
      } @else if (loaded()) {
        @if (!shown().length) {
          <p class="lo-empty">{{ books().length ? 'Aucun livre ici. Change de filtre.' : 'Aucun livre. Ajoutes-en un, ou demande à Claude d’importer ta liste.' }}</p>
        } @else if (view() === 'grid') {
          <div class="grid">
            @for (b of shown(); track b.id) {
              <a class="tile" [routerLink]="['/reading/book', b.id]" [attr.aria-label]="b.title + ', ' + state(b.state).label">
                <span class="tile-cover">
                  <app-book-cover [bookId]="b.id" [hasImage]="b.hasImage" [title]="b.title" [version]="b.updatedAt" />
                  @if (b.state !== 'toread') { <span class="lo-tag badge" [class]="'lo-tag badge ' + state(b.state).tag">{{ state(b.state).label }}</span> }
                </span>
                <span class="tile-title">{{ b.title }}</span>
                @if (b.authors) { <span class="tile-sub">{{ b.authors }}</span> }
                <span class="tile-sub">{{ meta(b) }}</span>
              </a>
            }
          </div>
        } @else {
          <div class="lo-list">
            @for (b of shown(); track b.id) {
              <a class="lo-row row" [routerLink]="['/reading/book', b.id]">
                <span class="lo-row-main">
                  <app-book-cover width="40px" [showTitle]="false" [bookId]="b.id" [hasImage]="b.hasImage" [title]="b.title" [version]="b.updatedAt" />
                  <span class="lo-row-text">
                    <span class="lo-row-title">{{ b.title }}</span>
                    <span class="lo-row-sub">{{ listSub(b) }}</span>
                  </span>
                </span>
                <span class="row-side">
                  <span class="lo-tag" [class]="'lo-tag ' + state(b.state).tag">{{ state(b.state).label }}</span>
                  @if (b.lastRating !== null) { <span class="lo-muted">{{ b.lastRating }}/10</span> }
                </span>
              </a>
            }
          </div>
        }
      } @else if (!error()) {
        <app-skeleton />
      }
    </app-list-page>
  `,
  styles: [`
    .tabs { display: flex; gap: 4px; overflow-x: auto; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .tab {
      flex: 0 0 auto; min-height: 48px; padding: 0 14px; border: 0; border-bottom: 3px solid transparent; background: transparent;
      color: var(--mat-sys-on-surface); font: var(--mat-sys-title-small); cursor: pointer; white-space: nowrap;
    }
    .tab.is-on { border-bottom-color: var(--mat-sys-primary); color: var(--mat-sys-primary); }
    .tab:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; }
    .tab-count { color: var(--mat-sys-on-surface-variant); font-weight: 400; }
    .chips { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; }
    .view { margin-left: auto; }
    .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); gap: 20px 16px; }
    .tile { display: flex; min-width: 0; flex-direction: column; gap: 4px; color: inherit; text-decoration: none; border-radius: 8px; }
    .tile:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 3px; }
    .tile:hover .tile-title { text-decoration: underline; }
    .tile-cover { position: relative; display: block; }
    .badge { position: absolute; top: 6px; left: 6px; }
    .tile-title { overflow: hidden; font: var(--mat-sys-title-small); text-overflow: ellipsis; white-space: nowrap; }
    .tile-sub { overflow: hidden; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); text-overflow: ellipsis; white-space: nowrap; }
    .row { color: inherit; text-decoration: none; }
    .row-side { display: flex; flex: 0 0 auto; flex-direction: column; align-items: flex-end; gap: 4px; }
    @media (max-width: 600px) { .grid { grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 16px 10px; } .view { margin-left: 0; } }
  `],
})
export class LibraryPageComponent implements OnInit {
  private readonly api = inject(ReadingApiService)
  private readonly dialog = inject(MatDialog)
  private readonly router = inject(Router)
  private readonly route = inject(ActivatedRoute)
  readonly tabs = TABS
  readonly formats = FORMATS
  readonly query = signal('')
  readonly tab = signal<LibraryTab>(tabOf(this.route.snapshot.queryParamMap.get('tab')))
  readonly format = signal<BookFormat | null>(null)
  readonly genre = signal<string | null>(null)
  readonly view = signal<'grid' | 'list'>(readView())
  readonly books = signal<BookDto[]>([])
  readonly series = signal<BookSeriesDto[]>([])
  readonly loaded = signal(false)
  readonly error = signal('')
  readonly genres = computed(() => genresOf(this.books()))
  private readonly filter = computed(() => ({ query: this.query(), format: this.format(), genre: this.genre() }))
  readonly shownSeries = computed(() => filterSeries(this.series(), this.query()))
  readonly counts = computed(() => ({ ...tabCounts(this.books(), this.filter()), series: this.shownSeries().length }))
  readonly shown = computed(() => { const tab = this.tab(); return tab === 'series' ? [] : filterBooks(this.books(), { ...this.filter(), tab }) })

  async ngOnInit(): Promise<void> {
    try {
      const [books, series] = await Promise.all([firstValueFrom(this.api.books('any')), firstValueFrom(this.api.seriesList())])
      this.books.set(books)
      this.series.set(series)
      this.error.set('')
    }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loaded.set(true) }
  }

  state(state: BookState) { return STATES[state] }
  meta(book: BookDto): string { return cardMeta(book) }
  listSub(book: BookDto): string {
    const bits = [book.authors, formatInfo(book.format).label]
    if (book.seriesName) bits.push(book.tome !== null ? `${book.seriesName} ${tomeLabel(book.tome)}` : book.seriesName)
    return bits.filter(Boolean).join(' · ')
  }

  seriesSub(series: BookSeriesDto): string { return seriesSummary(series) }
  seriesTile(series: BookSeriesDto): string { return seriesTileMeta(series) }

  /** The tab is kept in the address, so coming back from a series lands on « Séries ». */
  setTab(tab: LibraryTab): void {
    this.tab.set(tab)
    void this.router.navigate([], { relativeTo: this.route, queryParams: { tab: tab === 'all' ? null : tab }, replaceUrl: true })
  }

  setView(view: 'grid' | 'list'): void {
    this.view.set(view)
    try { globalThis.localStorage?.setItem(VIEW_KEY, view) } catch { /* private mode: the grid comes back */ }
  }

  async add(): Promise<void> {
    if (this.tab() === 'series') {
      const created = await firstValueFrom(openEditor<SeriesDialogComponent, SeriesDialogData, SeriesDialogResult>(this.dialog, SeriesDialogComponent,
        { series: null }).afterClosed())
      if (created?.detail) await this.router.navigate(['/reading/series', created.detail.series.id])
      return
    }
    const result = await firstValueFrom(openEditor<BookDialogComponent, BookDialogData, BookDialogResult>(this.dialog, BookDialogComponent, { book: null }).afterClosed())
    if (result?.book) await this.router.navigate(['/reading/book', result.book.id])
  }
}

function readView(): 'grid' | 'list' {
  try { return globalThis.localStorage?.getItem(VIEW_KEY) === 'list' ? 'list' : 'grid' } catch { return 'grid' }
}
