import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { ListPageComponent } from '@/app/shared/ui/list-page.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { GameBoxComponent } from './game-box.component'
import { GameDialogComponent, type GameDialogData, type GameDialogResult } from './game-dialog.component'
import { GameStateDialogComponent, type GameStateDialogData, type GameStateDialogResult } from './game-state-dialog.component'
import { GamesApiService } from './games-api.service'
import type { BoardGameDto, GameState } from './games.models'
import {
  AGE_CHIPS, cardMeta, categoriesOf, DURATION_CHIPS, filterGames, infoLine, PLAYER_CHIPS, profilesOf, ratingLabel, STATES, TABS, tabCounts,
  type GameFilter, type GameSort,
} from './games-rules'

const VIEW_KEY = 'lifeos.games.view'

/**
 * The household's board game library (ADR 0029): tabs by state (« Suggérés » holds Claude's suggestions, to accept or set
 * aside), a search over names, authors, categories and extensions, filters by players, duration, age, category and « Aimé
 * de tous », a sort by name, household mean, one profile or BGG; boxes in a grid, or a table comparing the ratings.
 */
@Component({
  selector: 'app-games-library-page',
  standalone: true,
  imports: [GameBoxComponent, ListPageComponent, MatButtonModule, MatButtonToggleModule, MatIconModule, RouterLink, SkeletonComponent],
  template: `
    <app-list-page heading="Jeux de société" intro="La ludothèque de la maison, notée par chacun." addLabel="Ajouter un jeu"
      [(query)]="query" (add)="add()">

      <div class="tabs" role="group" aria-label="État">
        @for (t of tabs; track t.value) {
          <button type="button" class="tab" [class.is-on]="tab() === t.value" [attr.aria-pressed]="tab() === t.value" (click)="tab.set(t.value)">
            {{ t.label }}
            @if (t.value === 'suggested' && counts().suggested) { <span class="badge-count">{{ counts().suggested }}</span> }
            @else { <span class="tab-count">{{ counts()[t.value] }}</span> }
          </button>
        }
      </div>

      @if (tab() !== 'suggested') {
        <div class="filters">
          <button type="button" class="lo-filter-chip filters-toggle lo-phone-only" [class.is-on]="activeFilters() > 0"
            [attr.aria-expanded]="filtersOpen()" (click)="filtersOpen.set(!filtersOpen())">
            <mat-icon svgIcon="tune" />Filtres et tri{{ activeFilters() ? ' · ' + activeFilters() : '' }}</button>
          <div class="filter-groups" [class.is-open]="filtersOpen()">
            <div class="lo-chips" role="group" aria-label="Joueurs">
              <mat-icon svgIcon="groups" class="group-icon" title="Joueurs" aria-hidden="true" />
              @for (n of playerChips; track n) {
                <button type="button" class="lo-filter-chip" [class.is-on]="players() === n" [attr.aria-pressed]="players() === n"
                  [attr.aria-label]="n === 6 ? 'Jouable à 6 et plus' : 'Jouable à ' + n" (click)="players.set(players() === n ? null : n)">{{ n === 6 ? '6+' : n }}</button>
              }
            </div>
            <div class="lo-chips" role="group" aria-label="Durée">
              <mat-icon svgIcon="schedule" class="group-icon" title="Durée" aria-hidden="true" />
              @for (d of durationChips; track d.value) {
                <button type="button" class="lo-filter-chip" [class.is-on]="maxMinutes() === d.value" [attr.aria-pressed]="maxMinutes() === d.value"
                  (click)="maxMinutes.set(maxMinutes() === d.value ? null : d.value)">{{ d.label }}</button>
              }
            </div>
            <div class="lo-chips" role="group" aria-label="Âge">
              <mat-icon svgIcon="child_care" class="group-icon" title="Âge" aria-hidden="true" />
              @for (a of ageChips; track a) {
                <button type="button" class="lo-filter-chip" [class.is-on]="age() === a" [attr.aria-pressed]="age() === a"
                  (click)="age.set(age() === a ? null : a)">Dès {{ a }} ans</button>
              }
            </div>
            <div class="lo-chips" role="group" aria-label="Catégories">
              <button type="button" class="lo-filter-chip" [class.is-on]="loved()" [attr.aria-pressed]="loved()" (click)="loved.set(!loved())">
                <mat-icon svgIcon="favorite" />Aimé de tous</button>
              @for (c of categories(); track c) {
                <button type="button" class="lo-filter-chip" [class.is-on]="category() === c" [attr.aria-pressed]="category() === c"
                  (click)="category.set(category() === c ? null : c)">{{ c }}</button>
              }
            </div>
            <div class="lo-chips" role="group" aria-label="Trier par">
              <mat-icon svgIcon="sort" class="group-icon" title="Trier par" aria-hidden="true" />
              @for (s of sorts(); track s.key) {
                <button type="button" class="lo-filter-chip" [class.is-on]="sortKey() === s.key" [attr.aria-pressed]="sortKey() === s.key"
                  (click)="sortKey.set(s.key)">{{ s.label }}</button>
              }
            </div>
          </div>
          <mat-button-toggle-group class="view" [value]="view()" (change)="setView($event.value)" aria-label="Affichage" hideSingleSelectionIndicator>
            <mat-button-toggle value="grid" aria-label="Grille de boîtes" title="Grille de boîtes"><mat-icon svgIcon="grid_view" /></mat-button-toggle>
            <mat-button-toggle value="table" aria-label="Tableau des notes" title="Tableau des notes"><mat-icon svgIcon="table_rows" /></mat-button-toggle>
          </mat-button-toggle-group>
        </div>
      }

      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (loaded() && !error()) {
        @if (tab() === 'suggested') {
          <p class="lo-help sugg-intro">Claude propose ces jeux à partir des notes de chacun et de ce que vous avez écarté. « Accepter » range le jeu dans
            les envies ; « Pas envie » l’écarte et Claude ne le reproposera pas.</p>
          @if (!shown().length) {
            <p class="lo-empty">Aucune suggestion en attente. Demande à Claude un jeu pour la famille : ses idées arriveront ici.</p>
          }
          <div class="suggestions">
            @for (g of shown(); track g.id) {
              <article class="sugg">
                <a class="sugg-box" [routerLink]="['/games/game', g.id]" [attr.aria-label]="'Ouvrir ' + g.name">
                  <app-game-box [gameId]="g.id" [hasImage]="g.hasImage" [name]="g.name" [version]="g.updatedAt" />
                </a>
                <div class="sugg-body">
                  <div class="sugg-head">
                    <a class="sugg-name" [routerLink]="['/games/game', g.id]">{{ g.name }}</a>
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
          <p class="lo-empty">{{ games().length ? 'Aucun jeu ici. Change de filtre.' : 'Aucun jeu. Ajoutes-en un, ou envoie à Claude une photo de ton étagère.' }}</p>
        } @else if (view() === 'grid') {
          <div class="grid">
            @for (g of shown(); track g.id) {
              <a class="tile" [routerLink]="['/games/game', g.id]" [attr.aria-label]="tileLabel(g)">
                <span class="tile-box">
                  <app-game-box [gameId]="g.id" [hasImage]="g.hasImage" [name]="g.name" [version]="g.updatedAt" />
                  @if (g.mean !== null) { <span class="tile-mean">{{ rating(g.mean) }}</span> }
                  @if (g.veryWanted) { <span class="lo-tag badge">Très envie</span> }
                  @else if (g.lovedByAll) { <span class="lo-tag is-ok badge"><mat-icon svgIcon="favorite" />Aimé de tous</span> }
                </span>
                <span class="tile-name">{{ g.name }}</span>
                <span class="tile-sub">{{ meta(g) }}</span>
                @if (g.baseGameName) { <span class="tile-sub"><mat-icon svgIcon="extension" />{{ g.baseGameName }}</span> }
                @else if (g.extensions.length) { <span class="tile-sub"><mat-icon svgIcon="extension" />{{ g.extensions.length }} extension{{ g.extensions.length > 1 ? 's' : '' }}</span> }
              </a>
            }
          </div>
        } @else {
          <div class="lo-table lo-desktop-only" role="table" aria-label="Notes des jeux">
            <div class="lo-table-head" role="row" [style.grid-template-columns]="columns()">
              <span role="columnheader">Jeu</span>
              @for (p of profiles(); track p.id) { <span role="columnheader" class="num">{{ p.name }}</span> }
              <span role="columnheader" class="num">Moyenne</span>
              <span role="columnheader" class="num">BGG</span>
            </div>
            @for (g of shown(); track g.id) {
              <a class="lo-table-row" role="row" [routerLink]="['/games/game', g.id]" [style.grid-template-columns]="columns()">
                <span role="cell" class="table-game">
                  <app-game-box width="40px" [showName]="false" [gameId]="g.id" [hasImage]="g.hasImage" [name]="g.name" [version]="g.updatedAt" />
                  <span class="lo-row-text"><span class="lo-row-title">{{ g.name }}</span><span class="lo-row-sub">{{ meta(g) }}</span></span>
                </span>
                @for (r of g.ratings; track r.memberProfileId) {
                  <span role="cell" class="num" [attr.aria-label]="r.profileName + ' : ' + (r.rating === null ? 'non noté' : r.rating + ' sur 10')">
                    <span class="pill" [class.is-high]="r.rating !== null && r.rating >= 7" [class.is-none]="r.rating === null">{{ rating(r.rating) }}</span></span>
                }
                <span role="cell" class="num strong">{{ rating(g.mean) }}</span>
                <span role="cell" class="num lo-muted">{{ rating(g.bgg.rating) }}</span>
              </a>
            }
          </div>
          <div class="lo-list lo-phone-only">
            @for (g of shown(); track g.id) {
              <a class="lo-row lo-row-main phone-row" [routerLink]="['/games/game', g.id]">
                <app-game-box width="44px" [showName]="false" [gameId]="g.id" [hasImage]="g.hasImage" [name]="g.name" [version]="g.updatedAt" />
                <span class="lo-row-text">
                  <span class="lo-row-title">{{ g.name }}</span>
                  <span class="pills">
                    @for (r of g.ratings; track r.memberProfileId) {
                      <span class="pill small" [class.is-high]="r.rating !== null && r.rating >= 7" [class.is-none]="r.rating === null"
                        [attr.aria-label]="r.profileName + ' : ' + (r.rating === null ? 'non noté' : r.rating + ' sur 10')">{{ initialOf(r.profileName) }} {{ rating(r.rating) }}</span>
                    }
                  </span>
                </span>
                <span class="phone-side"><strong>{{ rating(g.mean) }}</strong><span class="lo-muted">BGG {{ rating(g.bgg.rating) }}</span></span>
              </a>
            }
          </div>
        }
      } @else if (!error()) {
        <app-skeleton />
      }
      <p class="lo-help">Pour remplir la ludothèque, envoie à Claude une photo de ton étagère ou une liste de noms : il crée les jeux, leurs catégories et
        leurs boîtes ; BoardGameGeek complète joueurs, durée et âge. Demande-lui aussi quoi sortir ce soir.</p>
    </app-list-page>
  `,
  styles: [`
    .tabs { display: flex; gap: 4px; overflow-x: auto; border-bottom: 1px solid var(--mat-sys-outline-variant); scrollbar-width: none; }
    .tab {
      display: inline-flex; flex: 0 0 auto; align-items: center; gap: 6px; min-height: 48px; padding: 0 14px; border: 0;
      border-bottom: 3px solid transparent; background: transparent; color: var(--mat-sys-on-surface); font: var(--mat-sys-title-small);
      cursor: pointer; white-space: nowrap;
    }
    .tab.is-on { border-bottom-color: var(--mat-sys-primary); color: var(--mat-sys-primary); }
    .tab:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; }
    .tab-count { color: var(--mat-sys-on-surface-variant); font-weight: 400; }
    .badge-count {
      display: inline-flex; min-width: 20px; height: 20px; box-sizing: border-box; align-items: center; justify-content: center; padding: 0 6px;
      border-radius: 10px; background: var(--mat-sys-primary); color: var(--mat-sys-on-primary); font: var(--mat-sys-label-small); font-weight: 700;
    }
    .filters { display: flex; flex-wrap: wrap; align-items: flex-start; gap: 12px 16px; }
    .filter-groups { display: flex; min-width: 0; flex: 1 1 auto; flex-wrap: wrap; gap: 8px 20px; }
    .filter-groups .lo-chips { align-items: center; }
    .group-icon { width: 20px; height: 20px; color: var(--mat-sys-on-surface-variant); }
    .lo-filter-chip { white-space: nowrap; cursor: pointer; }
    .lo-filter-chip mat-icon { width: 18px; height: 18px; }
    .view { flex: 0 0 auto; margin-left: auto; }
    .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(150px, 1fr)); gap: 20px 16px; }
    .tile { display: flex; min-width: 0; flex-direction: column; gap: 4px; color: inherit; text-decoration: none; border-radius: 8px; }
    .tile:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 3px; }
    .tile:hover .tile-name { text-decoration: underline; }
    .tile-box { position: relative; display: block; }
    .tile-mean {
      position: absolute; right: 6px; bottom: 6px; display: inline-flex; min-width: 36px; height: 28px; align-items: center; justify-content: center;
      padding: 0 6px; border-radius: 14px; background: var(--mat-sys-surface); color: var(--mat-sys-on-surface); font: var(--mat-sys-label-large);
      font-weight: 700; box-shadow: var(--mat-sys-level1);
    }
    .badge { position: absolute; top: 6px; left: 6px; display: inline-flex; max-width: calc(100% - 12px); align-items: center; overflow: hidden; text-overflow: ellipsis; }
    .badge mat-icon { width: 14px; height: 14px; margin-right: 4px; }
    .tile-name { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; font: var(--mat-sys-title-small); }
    .tile-sub {
      display: flex; min-width: 0; align-items: center; gap: 4px; overflow: hidden; color: var(--mat-sys-on-surface-variant);
      font: var(--mat-sys-body-small); text-overflow: ellipsis; white-space: nowrap;
    }
    .tile-sub mat-icon { flex: 0 0 auto; width: 14px; height: 14px; }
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
      display: grid; grid-template-columns: 88px minmax(0, 1fr); grid-template-rows: auto 1fr; gap: 8px 14px; padding: 14px; border-radius: 16px;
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
      .filters { align-items: center; }
      .filter-groups { display: none; order: 3; flex-basis: 100%; flex-direction: column; gap: 10px; }
      .filter-groups.is-open { display: flex; }
      .filter-groups .lo-chips { flex-wrap: wrap; }
      .grid { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px 12px; }
      .suggestions { grid-template-columns: minmax(0, 1fr); }
      .sugg { grid-template-columns: 72px minmax(0, 1fr); grid-template-rows: auto auto; }
      .sugg-box { grid-row: 1; }
      .sugg-actions { grid-column: 1 / -1; flex-wrap: nowrap; }
      .sugg-actions button { flex: 1 1 0; min-width: 0; }
    }
  `],
})
export class GamesLibraryPageComponent implements OnInit {
  private readonly api = inject(GamesApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  readonly tabs = TABS
  readonly playerChips = PLAYER_CHIPS
  readonly durationChips = DURATION_CHIPS
  readonly ageChips = AGE_CHIPS
  readonly query = signal('')
  /** ?tab=suggested opens Claude's suggestions (the bell's « À traiter », ADR 0034). */
  readonly tab = signal<GameState>(inject(ActivatedRoute).snapshot.queryParamMap.get('tab') === 'suggested' ? 'suggested' : 'home')
  readonly players = signal<number | null>(null)
  readonly maxMinutes = signal<number | null>(null)
  readonly age = signal<number | null>(null)
  readonly category = signal<string | null>(null)
  readonly loved = signal(false)
  /** name, mean, bgg, or a profile id. */
  readonly sortKey = signal('name')
  readonly filtersOpen = signal(false)
  readonly view = signal<'grid' | 'table'>(readView())
  readonly games = signal<BoardGameDto[]>([])
  readonly loaded = signal(false)
  readonly error = signal('')
  readonly busy = signal<string | null>(null)
  readonly categories = computed(() => categoriesOf(this.games()))
  readonly profiles = computed(() => profilesOf(this.games()))
  readonly sorts = computed(() => [
    { key: 'name', label: 'Nom' }, { key: 'mean', label: 'Moyenne' },
    ...this.profiles().map(p => ({ key: p.id, label: `Note de ${p.name}` })), { key: 'bgg', label: 'BGG' },
  ])
  readonly columns = computed(() => `minmax(220px, 1fr) repeat(${this.profiles().length + 2}, 80px)`)
  private readonly filter = computed<GameFilter>(() => ({
    query: this.query(), players: this.players(), maxMinutes: this.maxMinutes(), age: this.age(), category: this.category(), loved: this.loved(),
  }))
  private readonly sort = computed<GameSort>(() => {
    const key = this.sortKey()
    return key === 'name' || key === 'mean' || key === 'bgg' ? key : { profileId: key }
  })
  readonly activeFilters = computed(() => [this.players(), this.maxMinutes(), this.age(), this.category()].filter(v => v !== null).length
    + (this.loved() ? 1 : 0) + (this.sortKey() !== 'name' ? 1 : 0))
  readonly counts = computed(() => tabCounts(this.games(), this.filter()))
  readonly shown = computed(() => filterGames(this.games(), this.tab(), this.filter(), this.sort()))

  async ngOnInit(): Promise<void> {
    try { this.games.set(await firstValueFrom(this.api.games())); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loaded.set(true) }
  }

  meta(game: BoardGameDto): string { return cardMeta(game) }
  info(game: BoardGameDto): string { return infoLine(game) }
  rating(value: number | null): string { return ratingLabel(value) }
  initialOf(name: string): string { return name.trim().charAt(0).toLocaleUpperCase('fr') }
  tileLabel(game: BoardGameDto): string {
    return [game.name, STATES[game.state].label, game.mean !== null ? `moyenne ${ratingLabel(game.mean)} sur 10` : '', this.meta(game)]
      .filter(Boolean).join(', ')
  }

  setView(view: 'grid' | 'table'): void {
    this.view.set(view)
    try { globalThis.localStorage?.setItem(VIEW_KEY, view) } catch { /* private mode: the grid comes back */ }
  }

  async accept(game: BoardGameDto): Promise<void> {
    if (this.busy()) return
    this.busy.set(game.id)
    try {
      this.replace(await firstValueFrom(this.api.accept(game.id)))
      this.snack.open(`« ${game.name} » rangé dans les envies`, undefined, { duration: 4000 })
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.busy.set(null)
    }
  }

  async refuse(game: BoardGameDto): Promise<void> {
    const result = await firstValueFrom(openEditor<GameStateDialogComponent, GameStateDialogData, GameStateDialogResult>(this.dialog,
      GameStateDialogComponent, { game, mode: 'notwanted' }).afterClosed())
    if (!result) return
    this.replace(result.game)
    this.snack.open(result.message, undefined, { duration: 4000 })
  }

  async add(): Promise<void> {
    const tab = this.tab()
    const state = tab === 'wanted' || tab === 'notwanted' ? tab : 'home'
    const result = await firstValueFrom(openEditor<GameDialogComponent, GameDialogData, GameDialogResult>(this.dialog, GameDialogComponent,
      { game: null, state }).afterClosed())
    if (result?.game) await this.router.navigate(['/games/game', result.game.id])
  }

  private replace(game: BoardGameDto): void {
    this.games.update(list => list.map(g => g.id === game.id ? game : g))
  }
}

function readView(): 'grid' | 'table' {
  try { return globalThis.localStorage?.getItem(VIEW_KEY) === 'table' ? 'table' : 'grid' } catch { return 'grid' }
}
