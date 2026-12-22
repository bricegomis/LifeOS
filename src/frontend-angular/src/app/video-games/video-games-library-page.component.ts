import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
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
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { VideoGameCoverComponent } from './video-game-cover.component'
import { VideoGameDialogComponent, type VideoGameDialogData, type VideoGameDialogResult } from './video-game-dialog.component'
import { VideoGameStateDialogComponent, type VideoGameStateDialogData, type VideoGameStateDialogResult } from './video-game-state-dialog.component'
import { VideoGamesApiService } from './video-games-api.service'
import type { VideoGameDto, VideoGameState } from './video-games.models'
import {
  cardMeta, filterGames, genresOf, infoLine, platformsOf, profilesOf, ratingLabel, STATES, TABS, tabCounts, tabOf, type VideoGameFilter, type VideoGameSort, type VideoGameTab,
} from './video-games-rules'

const VIEW_KEY = 'lifeos.video-games.view'

/**
 * The household's video game library (ADR 0042): tabs by state (« Suggérés » holds Claude's suggestions, to accept or set
 * aside), a search over titles, developers, publishers and genres, chips for platform, « Coop » and « Aimé de tous », a sort by
 * title, household mean or one profile; covers in a grid, or a table comparing the ratings.
 */
@Component({
  selector: 'app-video-games-library-page',
  standalone: true,
  imports: [LibraryFiltersComponent, LibraryTabsComponent, ListPageComponent, MatButtonModule, MatIconModule, RouterLink, SkeletonComponent, VideoGameCoverComponent],
  template: `
    <app-list-page heading="Jeux vidéo" intro="La bibliothèque de la maison, notée par chacun." addLabel="Ajouter un jeu"
      [(query)]="query" (add)="add()">

      <app-library-tabs [tabs]="tabs" [counts]="counts()" [tab]="tab()" (tabChange)="setTab($event)" />

      @if (tab() !== 'suggested') {
        <app-library-filters [active]="activeFilters()" [sorts]="sorts()" [(sort)]="sortKey" [view]="view()" (viewChange)="setView($event)"
          gridLabel="Grille de jaquettes" listLabel="Tableau des notes" listView="table">
          <div class="lo-chips" role="group" aria-label="Plateformes">
            <mat-icon svgIcon="sports_esports" class="lo-group-icon" title="Plateformes" aria-hidden="true" />
            @for (p of platforms(); track p.code) {
              <button type="button" class="lo-filter-chip" [class.is-on]="platform() === p.code" [attr.aria-pressed]="platform() === p.code"
                (click)="platform.set(platform() === p.code ? null : p.code)">{{ p.label }}</button>
            }
          </div>
          <div class="lo-chips" role="group" aria-label="Filtres">
            <button type="button" class="lo-filter-chip" [class.is-on]="coop()" [attr.aria-pressed]="coop()" (click)="coop.set(!coop())">
              <mat-icon svgIcon="groups" />Coop</button>
            <button type="button" class="lo-filter-chip" [class.is-on]="loved()" [attr.aria-pressed]="loved()" (click)="loved.set(!loved())">
              <mat-icon svgIcon="favorite" />Aimé de tous</button>
          </div>
          @if (genres().length) {
            <div class="lo-chips" role="group" aria-label="Genres">
              @for (g of genres(); track g) {
                <button type="button" class="lo-filter-chip" [class.is-on]="genre() === g" [attr.aria-pressed]="genre() === g"
                  (click)="genre.set(genre() === g ? null : g)">{{ g }}</button>
              }
            </div>
          }
        </app-library-filters>
      }

      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (loaded() && !error()) {
        @if (tab() === 'suggested') {
          <p class="lo-help sugg-intro">Claude propose ces jeux à partir des notes de chacun et de ce que le foyer a écarté. « Accepter » range le jeu dans
            les envies ; « Pas envie » l’écarte et Claude ne le reproposera pas.</p>
          @if (!shown().length) {
            <p class="lo-empty">Aucune suggestion en attente. Demande à Claude un jeu : ses idées arriveront ici.</p>
          }
          <div class="suggestions">
            @for (g of shown(); track g.id) {
              <article class="sugg">
                <a class="sugg-box" [routerLink]="['/video-games/game', g.id]" [attr.aria-label]="'Ouvrir ' + g.title">
                  <app-video-game-cover [gameId]="g.id" [hasImage]="g.hasImage" [name]="g.title" [version]="g.updatedAt" />
                </a>
                <div class="sugg-body">
                  <div class="sugg-head">
                    <a class="sugg-name" [routerLink]="['/video-games/game', g.id]">{{ g.title }}</a>
                    <span class="lo-muted sugg-meta">{{ info(g) }}</span>
                  </div>
                  @if (g.suggestionReason) { <p class="sugg-reason"><mat-icon svgIcon="smart_toy" /><span>{{ g.suggestionReason }}</span></p> }
                </div>
                <div class="sugg-actions">
                  <button mat-flat-button type="button" [disabled]="busy() === g.id" (click)="accept(g)"><mat-icon svgIcon="bookmark_add" />Accepter</button>
                  <button mat-stroked-button type="button" [disabled]="busy() === g.id" (click)="refuse(g)"><mat-icon svgIcon="do_not_disturb_on" />Pas envie</button>
                </div>
              </article>
            }
          </div>
        } @else if (!shown().length) {
          <p class="lo-empty">{{ games().length ? 'Aucun jeu ici. Change de filtre.' : 'Aucun jeu. Ajoutes-en un, ou demande à Claude de remplir ta bibliothèque.' }}</p>
        } @else if (view() === 'grid') {
          <div class="grid">
            @for (g of shown(); track g.id) {
              <a class="tile" [routerLink]="['/video-games/game', g.id]" [attr.aria-label]="tileLabel(g)">
                <span class="tile-box">
                  <app-video-game-cover [gameId]="g.id" [hasImage]="g.hasImage" [name]="g.title" [version]="g.updatedAt" />
                  @if (g.mean !== null) { <span class="lo-tile-rating">★ {{ rating(g.mean) }}</span> }
                  @if (g.veryWanted) { <span class="lo-tag badge">Très envie</span> }
                  @else if (tab() === 'all' && g.state !== 'toplay') { <span [class]="'lo-tag badge ' + state(g.state).tag">{{ state(g.state).label }}</span> }
                  @else if (g.lovedByAll) { <span class="lo-tag is-ok badge"><mat-icon svgIcon="favorite" />Aimé de tous</span> }
                  @if (g.state === 'playing' && g.progress !== null) {
                    <span class="bar" role="progressbar" [attr.aria-valuenow]="g.progress" aria-valuemin="0" aria-valuemax="100"
                      [attr.aria-label]="'Avancement ' + g.progress + ' %'"><span class="bar-fill" [style.width.%]="g.progress"></span></span>
                  }
                </span>
                <span class="tile-name">{{ g.title }}</span>
                <span class="tile-sub">{{ meta(g) }}</span>
              </a>
            }
          </div>
        } @else {
          <div class="lo-table lo-desktop-only" role="table" aria-label="Notes des jeux">
            <div class="lo-table-head" role="row" [style.grid-template-columns]="columns()">
              <span role="columnheader">Jeu</span>
              @for (p of profiles(); track p.id) { <span role="columnheader" class="num">{{ p.name }}</span> }
              <span role="columnheader" class="num">Moyenne</span>
              <span role="columnheader" class="num">IGDB</span>
            </div>
            @for (g of shown(); track g.id) {
              <a class="lo-table-row" role="row" [routerLink]="['/video-games/game', g.id]" [style.grid-template-columns]="columns()">
                <span role="cell" class="table-game">
                  <app-video-game-cover width="36px" [showName]="false" [gameId]="g.id" [hasImage]="g.hasImage" [name]="g.title" [version]="g.updatedAt" />
                  <span class="lo-row-text"><span class="lo-row-title">{{ g.title }}</span><span class="lo-row-sub">{{ meta(g) }}</span></span>
                </span>
                @for (r of g.ratings; track r.memberProfileId) {
                  <span role="cell" class="num" [attr.aria-label]="r.profileName + ' : ' + (r.rating === null ? 'non noté' : r.rating + ' sur 10')">
                    <span class="pill" [class.is-high]="r.rating !== null && r.rating >= 7" [class.is-none]="r.rating === null">{{ rating(r.rating) }}</span></span>
                }
                <span role="cell" class="num strong">{{ rating(g.mean) }}</span>
                <span role="cell" class="num lo-muted">{{ g.igdb.rating ?? '–' }}</span>
              </a>
            }
          </div>
          <div class="lo-list lo-phone-only">
            @for (g of shown(); track g.id) {
              <a class="lo-row lo-row-main phone-row" [routerLink]="['/video-games/game', g.id]">
                <app-video-game-cover width="40px" [showName]="false" [gameId]="g.id" [hasImage]="g.hasImage" [name]="g.title" [version]="g.updatedAt" />
                <span class="lo-row-text">
                  <span class="lo-row-title">{{ g.title }}</span>
                  <span class="pills">
                    @for (r of g.ratings; track r.memberProfileId) {
                      <span class="pill small" [class.is-high]="r.rating !== null && r.rating >= 7" [class.is-none]="r.rating === null"
                        [attr.aria-label]="r.profileName + ' : ' + (r.rating === null ? 'non noté' : r.rating + ' sur 10')">{{ initialOf(r.profileName) }} {{ rating(r.rating) }}</span>
                    }
                  </span>
                </span>
                <span class="phone-side"><strong>{{ rating(g.mean) }}</strong><span class="lo-muted">IGDB {{ g.igdb.rating ?? '–' }}</span></span>
              </a>
            }
          </div>
        }
      } @else if (!error()) {
        <app-skeleton />
      }
      <p class="lo-help">Pour remplir la bibliothèque, donne à Claude une liste de titres ou une plateforme : il crée les jeux, leurs genres et leurs
        jaquettes. Demande-lui aussi quoi jouer ensuite, d’après les notes du foyer.</p>
    </app-list-page>
  `,
  styles: [`
    .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); gap: 20px 16px; }
    .tile { display: flex; min-width: 0; flex-direction: column; gap: 4px; color: inherit; text-decoration: none; border-radius: 8px; }
    .tile:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 3px; }
    .tile:hover .tile-name { text-decoration: underline; }
    .tile-box { position: relative; display: block; }
    .bar { position: absolute; right: 0; bottom: 0; left: 0; height: 5px; border-radius: 0 0 8px 8px; background: var(--mat-sys-surface-container-highest); overflow: hidden; }
    .bar-fill { display: block; height: 100%; background: var(--mat-sys-primary); }
    /* Above the progress bar of a game in progress. */
    .tile-box .lo-tile-rating { bottom: 10px; }
    .badge { position: absolute; top: 6px; left: 6px; display: inline-flex; max-width: calc(100% - 12px); align-items: center; overflow: hidden; text-overflow: ellipsis; }
    .badge mat-icon { width: 14px; height: 14px; margin-right: 4px; }
    .tile-name { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; font: var(--mat-sys-title-small); }
    .tile-sub { overflow: hidden; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); text-overflow: ellipsis; white-space: nowrap; }
    .num { text-align: center; justify-self: center; }
    .strong { font: var(--mat-sys-title-small); font-weight: 700; }
    a.lo-table-row { text-decoration: none; }
    a.lo-table-row:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; }
    .table-game { display: flex; min-width: 0; align-items: center; gap: 12px; }
    .table-game .lo-row-sub { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .pill {
      display: inline-flex; min-width: 32px; height: 28px; box-sizing: border-box; align-items: center; justify-content: center; padding: 0 8px;
      border-radius: 14px; background: var(--mat-sys-surface-container-high); color: var(--mat-sys-on-surface); font: var(--mat-sys-label-large);
    }
    .pill.is-high { background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); }
    .pill.is-none { background: transparent; color: var(--mat-sys-on-surface-variant); }
    .pill.small { min-width: 0; height: 22px; padding: 0 6px; font: var(--mat-sys-label-small); }
    .pills { display: flex; flex-wrap: wrap; gap: 4px; margin-top: 2px; }
    .phone-row { color: inherit; text-decoration: none; }
    .phone-side { display: flex; flex: 0 0 auto; flex-direction: column; align-items: flex-end; margin-left: auto; font: var(--mat-sys-body-small); }
    .phone-side strong { font: var(--mat-sys-title-medium); font-weight: 700; }
    .sugg-intro { margin: 0; }
    .suggestions { display: grid; grid-template-columns: repeat(auto-fill, minmax(420px, 1fr)); gap: 12px; }
    .sugg {
      display: grid; grid-template-columns: 78px minmax(0, 1fr); grid-template-rows: auto 1fr; gap: 8px 14px; padding: 14px; border-radius: 16px;
      background: var(--mat-sys-surface-container);
    }
    .sugg-box { grid-row: 1 / span 2; align-self: start; border-radius: 8px; }
    .sugg-box:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .sugg-body { display: flex; min-width: 0; flex-direction: column; gap: 8px; }
    .sugg-head { display: flex; flex-direction: column; }
    .sugg-name { color: var(--mat-sys-on-surface); font: var(--mat-sys-title-medium); text-decoration: none; }
    .sugg-name:hover { text-decoration: underline; }
    .sugg-meta { font: var(--mat-sys-body-small); }
    .sugg-reason { display: flex; gap: 8px; margin: 0; font: var(--mat-sys-body-medium); }
    .sugg-reason mat-icon { flex: 0 0 auto; width: 20px; height: 20px; color: var(--mat-sys-primary); }
    .sugg-actions { display: flex; flex-wrap: wrap; align-self: end; gap: 8px; }
    .sugg-actions button { white-space: nowrap; }
    @media (max-width: 760px) {
      .grid { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px 12px; }
      .suggestions { grid-template-columns: minmax(0, 1fr); }
      .sugg { grid-template-columns: 64px minmax(0, 1fr); grid-template-rows: auto auto; }
      .sugg-box { grid-row: 1; }
      .sugg-actions { grid-column: 1 / -1; flex-wrap: nowrap; }
      .sugg-actions button { flex: 1 1 0; min-width: 0; }
    }
  `],
})
export class VideoGamesLibraryPageComponent implements OnInit {
  private readonly api = inject(VideoGamesApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly route = inject(ActivatedRoute)
  readonly tabs = TABS
  readonly query = signal('')
  /** ?tab=suggested opens Claude's suggestions (the bell's « À traiter », ADR 0034). */
  readonly tab = signal<VideoGameTab>(tabOf(this.route.snapshot.queryParamMap.get('tab')))
  readonly platform = signal<string | null>(null)
  readonly genre = signal<string | null>(null)
  readonly coop = signal(false)
  readonly loved = signal(false)
  /** title, mean, or a profile id. */
  readonly sortKey = signal('title')
  readonly view = signal<'grid' | 'table'>(readView())
  readonly games = signal<VideoGameDto[]>([])
  readonly loaded = signal(false)
  readonly error = signal('')
  readonly busy = signal<string | null>(null)
  readonly platforms = computed(() => platformsOf(this.games()))
  readonly genres = computed(() => genresOf(this.games()))
  readonly profiles = computed(() => profilesOf(this.games()))
  readonly sorts = computed(() => [
    { key: 'title', label: 'Titre' }, { key: 'mean', label: 'Moyenne' },
    ...this.profiles().map(p => ({ key: p.id, label: `Note de ${p.name}` })), { key: 'igdb', label: 'IGDB' },
  ])
  readonly columns = computed(() => `minmax(220px, 1fr) repeat(${this.profiles().length + 2}, 80px)`)
  private readonly filter = computed<VideoGameFilter>(() => ({ query: this.query(), platform: this.platform(), genre: this.genre(), coop: this.coop(), loved: this.loved() }))
  private readonly sort = computed<VideoGameSort>(() => {
    const key = this.sortKey()
    return key === 'title' || key === 'mean' || key === 'igdb' ? key : { profileId: key }
  })
  readonly activeFilters = computed(() => (this.platform() ? 1 : 0) + (this.genre() ? 1 : 0) + (this.coop() ? 1 : 0) + (this.loved() ? 1 : 0) + (this.sortKey() !== 'title' ? 1 : 0))
  readonly counts = computed(() => tabCounts(this.games(), this.filter()))
  readonly shown = computed(() => filterGames(this.games(), this.tab(), this.filter(), this.sort()))

  async ngOnInit(): Promise<void> {
    try { this.games.set(await firstValueFrom(this.api.games())); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loaded.set(true) }
  }

  state(state: VideoGameState) { return STATES[state] }
  meta(game: VideoGameDto): string { return cardMeta(game) }
  info(game: VideoGameDto): string { return infoLine(game) }
  rating(value: number | null): string { return ratingLabel(value) }
  initialOf(name: string): string { return name.trim().charAt(0).toLocaleUpperCase('fr') }
  tileLabel(game: VideoGameDto): string {
    return [game.title, STATES[game.state].label, game.mean !== null ? `moyenne ${ratingLabel(game.mean)} sur 10` : '', this.meta(game)]
      .filter(Boolean).join(', ')
  }

  /** The tab is kept in the address, so coming back from a card lands on it. */
  setTab(tab: VideoGameTab): void {
    this.tab.set(tab)
    void this.router.navigate([], { relativeTo: this.route, queryParams: { tab: tab === 'all' ? null : tab }, replaceUrl: true })
  }

  setView(view: 'grid' | 'table'): void {
    this.view.set(view)
    try { globalThis.localStorage?.setItem(VIEW_KEY, view) } catch { /* private mode: the grid comes back */ }
  }

  async accept(game: VideoGameDto): Promise<void> {
    if (this.busy()) return
    this.busy.set(game.id)
    try {
      this.replace(await firstValueFrom(this.api.accept(game.id)))
      this.snack.open(`« ${game.title} » rangé dans les envies`, undefined, { duration: 4000 })
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.busy.set(null)
    }
  }

  async refuse(game: VideoGameDto): Promise<void> {
    const result = await firstValueFrom(openEditor<VideoGameStateDialogComponent, VideoGameStateDialogData, VideoGameStateDialogResult>(this.dialog,
      VideoGameStateDialogComponent, { game, mode: 'notwanted' }).afterClosed())
    if (!result) return
    this.replace(result.game)
    this.snack.open(result.message, undefined, { duration: 4000 })
  }

  async add(): Promise<void> {
    const tab = this.tab()
    const state = tab === 'wanted' || tab === 'notwanted' ? tab : 'toplay'
    const result = await firstValueFrom(openEditor<VideoGameDialogComponent, VideoGameDialogData, VideoGameDialogResult>(this.dialog,
      VideoGameDialogComponent, { game: null, state }).afterClosed())
    if (result?.game) await this.router.navigate(['/video-games/game', result.game.id])
  }

  private replace(game: VideoGameDto): void {
    this.games.update(list => list.map(g => g.id === game.id ? game : g))
  }
}

function readView(): 'grid' | 'table' {
  try { return globalThis.localStorage?.getItem(VIEW_KEY) === 'table' ? 'table' : 'grid' } catch { return 'grid' }
}
