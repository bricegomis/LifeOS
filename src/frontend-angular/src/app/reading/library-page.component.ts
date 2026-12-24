import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { LibraryFiltersComponent } from '@/app/shared/ui/library-filters.component'
import { LibraryTabsComponent } from '@/app/shared/ui/library-tabs.component'
import { ListPageComponent } from '@/app/shared/ui/list-page.component'
import { BookCoverComponent } from './book-cover.component'
import { BookDialogComponent, type BookDialogData, type BookDialogResult } from './book-dialog.component'
import { ReadingApiService } from './reading-api.service'
import { ReadingDialogComponent, type ReadingDialogData, type ReadingDialogResult } from './reading-dialog.component'
import type { BookDto, BookFormat, BookSeriesDto, BookState } from './reading.models'
import {
  cardMeta, filterBooks, filterSeries, FORMATS, formatInfo, genresOf, type BookSort, type LibraryTab, seriesSummary, seriesTileMeta, SORTS, STATES, TABS, tabCounts, tabOf, tomeLabel,
} from './reading-rules'
import { SeriesDialogComponent, type SeriesDialogData, type SeriesDialogResult } from './series-dialog.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { SuggestionCardComponent } from '@/app/shared/ui/suggestion-card.component'
import { pager } from '@/app/shared/ui/pager'
import { ShowMoreComponent } from '@/app/shared/ui/show-more.component'
import { parisToday } from '@/app/core/paris-day'

const VIEW_KEY = 'lifeos.reading.view'

/**
 * « Livres et BD » (ADR 0022): tabs by state (« Tous » leaves the suggestions and « Pas envie » out; « Suggérés »
 * holds Claude's suggestions, to accept or refuse) and a « Séries » tab (`?tab=series`),
 * a search on title, authors, series and genres, chips by format and genre, then covers in a grid or a list. A series
 * shows its own cover, else its first tome's. Filled by hand or by Claude.
 */
@Component({
  selector: 'app-library-page',
  standalone: true,
  imports: [ShowMoreComponent, SkeletonComponent, BookCoverComponent, LibraryFiltersComponent, LibraryTabsComponent, ListPageComponent, MatIconModule, RouterLink, SuggestionCardComponent],
  template: `
    <app-list-page heading="Livres et BD" intro="Les livres et BD lus, en cours, à lire ou écartés, et leurs séries."
      [addLabel]="tab() === 'series' ? 'Ajouter une série' : 'Ajouter un livre'" [(query)]="query" (add)="add()">
      <app-library-tabs [tabs]="tabs" [counts]="counts()" [tab]="tab()" (tabChange)="setTab($event)" />

      @if (tab() !== 'suggested') {
        <app-library-filters [active]="activeFilters()" [sorts]="tab() === 'series' ? [] : sorts" [(sort)]="sort" [view]="view()" (viewChange)="setView($event)"
          gridLabel="Grille de couvertures">
            <div class="lo-chips" role="group" aria-label="Format">
              @for (f of formats; track f.value) {
                <button type="button" class="lo-filter-chip" [class.is-on]="format() === f.value" [attr.aria-pressed]="format() === f.value"
                  (click)="format.set(format() === f.value ? null : f.value)"><mat-icon [svgIcon]="f.icon" />{{ f.label }}</button>
              }
              <button type="button" class="lo-filter-chip" [class.is-on]="loved()" [attr.aria-pressed]="loved()" title="Noté 7 ou plus" (click)="loved.set(!loved())">
                <mat-icon svgIcon="favorite" />Aimé</button>
            </div>
            @if (genres().length) {
              <div class="lo-chips" role="group" aria-label="Genre">
                @for (g of genres(); track g) {
                  <button type="button" class="lo-filter-chip" [class.is-on]="genre() === g" [attr.aria-pressed]="genre() === g"
                    (click)="genre.set(genre() === g ? null : g)">{{ g }}</button>
                }
              </div>
            }
        </app-library-filters>
      }

      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (loaded() && tab() === 'series') {
        @if (!shownSeries().length) {
          <p class="lo-empty">{{ series().length ? 'Aucune série ne correspond.' : 'Aucune série. Ajoute par exemple « Dune » avec ses 6 tomes.' }}</p>
        } @else if (view() === 'grid') {
          <div class="grid">
            @for (s of seriesPage.items(); track s.id) {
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
            @for (s of seriesPage.items(); track s.id) {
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
        <app-show-more [pager]="seriesPage" />
      } @else if (loaded() && tab() === 'suggested') {
        <p class="lo-help sugg-intro">Claude propose ces livres à partir de tes notes, de tes avis et de ce que tu as écarté. « Accepter » range le livre
          dans « À lire » ; « Pas envie » l’écarte et Claude ne le reproposera pas.</p>
        @if (!shown().length && !error()) {
          <p class="lo-empty">Aucune suggestion en attente. Demande à Claude quoi lire : ses idées arriveront ici.</p>
        }
        <div class="suggestions">
          @for (b of page.items(); track b.id) {
            <app-suggestion-card [link]="['/reading/book', b.id]" [name]="b.title" [meta]="listSub(b)" [reason]="b.suggestionReason" [busy]="busy() === b.id"
              (accept)="accept(b)" (refuse)="refuse(b)">
              <app-book-cover [showTitle]="false" [bookId]="b.id" [hasImage]="b.hasImage" [title]="b.title" [version]="b.updatedAt" />
            </app-suggestion-card>
          }
        </div>
        <app-show-more [pager]="page" />
      } @else if (loaded()) {
        @if (!shown().length) {
          <p class="lo-empty">{{ books().length ? 'Aucun livre ici. Change de filtre.' : 'Aucun livre. Ajoutes-en un, ou demande à Claude d’importer ta liste.' }}</p>
        } @else if (view() === 'grid') {
          <div class="grid">
            @for (b of page.items(); track b.id) {
              <a class="tile" [routerLink]="['/reading/book', b.id]" [attr.aria-label]="b.title + ', ' + state(b.state).label + (b.lastRating !== null ? ', noté ' + b.lastRating + ' sur 10' : '')">
                <span class="tile-cover">
                  <app-book-cover [bookId]="b.id" [hasImage]="b.hasImage" [title]="b.title" [version]="b.updatedAt" />
                  @if (b.lastRating !== null) { <span class="lo-tile-rating">★ {{ b.lastRating }}</span> }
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
            @for (b of page.items(); track b.id) {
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
        <app-show-more [pager]="page" />
      } @else if (!error()) {
        <app-skeleton />
      }
    </app-list-page>
  `,
  styles: [`
    .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); gap: 20px 16px; }
    .tile { display: flex; min-width: 0; flex-direction: column; gap: 4px; color: inherit; text-decoration: none; border-radius: 8px; }
    .tile:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 3px; }
    .tile:hover .tile-title { text-decoration: underline; }
    .tile-cover { position: relative; display: block; }
    .badge { position: absolute; top: 6px; left: 6px; }
    .tile-title { overflow: hidden; font: var(--mat-sys-title-small); text-overflow: ellipsis; white-space: nowrap; }
    .tile-sub { overflow: hidden; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); text-overflow: ellipsis; white-space: nowrap; }
    .sugg-intro { margin: 0; }
    .suggestions { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(420px, 100%), 1fr)); gap: 12px; }
    .row { color: inherit; text-decoration: none; }
    .row-side { display: flex; flex: 0 0 auto; flex-direction: column; align-items: flex-end; gap: 4px; }
    @media (max-width: 600px) { .grid { grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 16px 10px; } }
  `],
})
export class LibraryPageComponent implements OnInit {
  private readonly api = inject(ReadingApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly route = inject(ActivatedRoute)
  readonly tabs = TABS
  readonly formats = FORMATS
  readonly query = signal('')
  readonly tab = signal<LibraryTab>(tabOf(this.route.snapshot.queryParamMap.get('tab')))
  readonly format = signal<BookFormat | null>(null)
  readonly genre = signal<string | null>(null)
  readonly loved = signal(false)
  readonly sorts = SORTS
  readonly sort = signal<string>('title')
  readonly view = signal<'grid' | 'list'>(readView())
  readonly books = signal<BookDto[]>([])
  readonly series = signal<BookSeriesDto[]>([])
  readonly loaded = signal(false)
  readonly error = signal('')
  /** The suggestion being accepted. */
  readonly busy = signal<string | null>(null)
  readonly genres = computed(() => genresOf(this.books()))
  private readonly filter = computed(() => ({ query: this.query(), format: this.format(), genre: this.genre(), loved: this.loved() }))
  readonly activeFilters = computed(() => (this.format() ? 1 : 0) + (this.genre() ? 1 : 0) + (this.loved() ? 1 : 0) + (this.sort() !== 'title' ? 1 : 0))
  readonly shownSeries = computed(() => filterSeries(this.series(), this.query()))
  readonly counts = computed(() => ({ ...tabCounts(this.books(), this.filter()), series: this.shownSeries().length }))
  readonly shown = computed(() => { const tab = this.tab(); return tab === 'series' ? [] : filterBooks(this.books(), { ...this.filter(), tab }, this.sort() as BookSort) })
  readonly page = pager(() => this.shown(), () => [this.tab(), this.filter(), this.sort()])
  readonly seriesPage = pager(() => this.shownSeries(), () => this.query())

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

  async accept(book: BookDto): Promise<void> {
    if (this.busy()) return
    this.busy.set(book.id)
    try {
      this.replace(await firstValueFrom(this.api.accept(book.id)))
      this.snack.open(`« ${book.title} » rangé dans « À lire »`, undefined, { duration: 4000 })
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.busy.set(null)
    }
  }

  async refuse(book: BookDto): Promise<void> {
    const result = await firstValueFrom(openEditor<ReadingDialogComponent, ReadingDialogData, ReadingDialogResult>(this.dialog, ReadingDialogComponent,
      { mode: 'notwanted', book, today: parisToday() }).afterClosed())
    if (!result) return
    this.replace(result.book)
    this.snack.open(result.message, undefined, { duration: 4000 })
  }

  /** The tab is kept in the address, so coming back from a series lands on « Séries ». */
  setTab(tab: LibraryTab): void {
    this.tab.set(tab)
    void this.router.navigate([], { relativeTo: this.route, queryParams: { tab: tab === 'all' ? null : tab }, replaceUrl: true })
  }

  setView(view: 'grid' | 'list'): void {
    this.view.set(view)
    try { globalThis.localStorage?.setItem(VIEW_KEY, view) } catch { /* private mode: the grid comes back */ }
  }

  private replace(book: BookDto): void { this.books.update(list => list.map(b => b.id === book.id ? book : b)) }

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
