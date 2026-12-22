import { NgTemplateOutlet } from '@angular/common'
import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { ListPageComponent } from '@/app/shared/ui/list-page.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { ScreenApiService } from './screen-api.service'
import type { ScreenKind, ScreenState, ScreenTitleDto } from './screen.models'
import {
  cardMeta, continuing, episodeCode, filterTitles, genresOf, isSeen, KINDS, lastSeenViewing, listMeta, missingProfiles, names, others,
  seenAction, seenByLabel, STATES, suggestedForLabel, tabCounts, tabsFor, tickProfiles, untickLoses,
  type ScreenTab,
} from './screen-rules'
import { TitleDialogComponent, type TitleDialogData, type TitleDialogResult } from './title-dialog.component'
import { TitlePosterComponent } from './title-poster.component'
import { ViewingDialogComponent, type ViewingDialogData, type ViewingDialogResult } from './viewing-dialog.component'
import { parisToday } from '@/app/core/paris-day'

const VIEW_KEY = 'lifeos.screen.view'

/**
 * The films and series library (ADR 0025): series in progress on top with their next episode and a « Vu » button;
 * tabs by the user's state (« Suggérés » holds Claude's suggestions, to accept or refuse, with the profiles they are for) and
 * « À voir enfants », the films the children have not seen yet; a search on title and genres, chips by type, cancelled
 * series and genre; posters in a grid or a list, each with « Vu par … » and a quick « Vu » tick (the user's, the children's
 * in « À voir enfants »). Filled by hand or by Claude.
 */
@Component({
  selector: 'app-screen-library-page',
  standalone: true,
  imports: [ListPageComponent, NgTemplateOutlet, MatButtonModule, MatButtonToggleModule, MatIconModule, RouterLink, SkeletonComponent, TitlePosterComponent],
  template: `
    <app-list-page heading="Films et séries" intro="Ce que tu as vu, ce que tu regardes, ce qui t’attend." addLabel="Ajouter un titre"
      [(query)]="query" (add)="add()">

      @if (strip().length && tab() !== 'suggested' && !query()) {
        <section class="strip-section" aria-labelledby="screen-continue">
          <h2 id="screen-continue" class="strip-title">Séries en cours</h2>
          <div class="strip">
            @for (t of strip(); track t.id) {
              <div class="next-card">
                <a class="next-main" [routerLink]="['/screen/title', t.id]">
                  <app-title-poster width="44px" [showTitle]="false" [titleId]="t.id" [hasImage]="t.hasImage" [title]="t.title" [version]="t.updatedAt" />
                  <span class="next-text">
                    <span class="next-name">{{ t.title }}</span>
                    <span class="next-ep">{{ nextLabel(t) }}</span>
                    <span class="next-sub">{{ t.episodesSeen }} vus sur {{ t.episodesTotal }}</span>
                  </span>
                </a>
                <button mat-flat-button type="button" class="next-tick" [disabled]="ticking() === t.id" (click)="tickNext(t)"
                  [attr.aria-label]="code(t) + ' de ' + t.title + ' vu'"><mat-icon svgIcon="check" />Vu</button>
              </div>
            }
          </div>
        </section>
      }

      <div class="tabs" role="group" aria-label="État">
        @for (t of tabs(); track t.value) {
          <button type="button" class="tab" [class.is-on]="tab() === t.value" [attr.aria-pressed]="tab() === t.value" (click)="tab.set(t.value)">
            {{ t.label }}
            @if (t.value === 'suggested' && counts().suggested) { <span class="badge-count">{{ counts().suggested }}</span> }
            @else { <span class="tab-count">{{ counts()[t.value] }}</span> }
          </button>
        }
      </div>

      @if (tab() === 'kids') {
        <p class="lo-help kids-hint"><mat-icon svgIcon="groups" />
          <span>Les films qu’au moins un des enfants ({{ kidNames() }}) n’a pas encore vus, même si tu les as vus. Ici, la coche « Vu » les marque
            vus par eux aujourd’hui.</span></p>
      }
      @if (tab() !== 'suggested') {
        <div class="chips">
          <div class="chip-scroll">
          <div class="lo-chips" role="group" aria-label="Type">
            @for (k of kinds; track k.value) {
              <button type="button" class="lo-filter-chip" [class.is-on]="kind() === k.value" [attr.aria-pressed]="kind() === k.value"
                (click)="kind.set(kind() === k.value ? null : k.value)"><mat-icon [svgIcon]="k.icon" />{{ k.plural }}</button>
            }
            <button type="button" class="lo-filter-chip" [class.is-on]="cancelled()" [attr.aria-pressed]="cancelled()"
              (click)="cancelled.set(!cancelled())"><mat-icon svgIcon="cancel" />Séries annulées</button>
          </div>
          @if (genres().length) {
            <div class="lo-chips" role="group" aria-label="Genre">
              @for (g of genres(); track g) {
                <button type="button" class="lo-filter-chip" [class.is-on]="genre() === g" [attr.aria-pressed]="genre() === g"
                  (click)="genre.set(genre() === g ? null : g)">{{ g }}</button>
              }
            </div>
          }
          </div>
          <mat-button-toggle-group class="view" [value]="view()" (change)="setView($event.value)" aria-label="Affichage" hideSingleSelectionIndicator>
            <mat-button-toggle value="grid" aria-label="Grille d’affiches" title="Grille d’affiches"><mat-icon svgIcon="grid_view" /></mat-button-toggle>
            <mat-button-toggle value="list" aria-label="Liste" title="Liste"><mat-icon svgIcon="view_list" /></mat-button-toggle>
          </mat-button-toggle-group>
        </div>
      }

      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (loaded() && !error()) {
        @if (tab() === 'suggested') {
          <p class="lo-help sugg-intro">Claude propose ces titres à partir de tes notes, de tes avis et de ce que tu as écarté. « Accepter » range le titre
            dans « À voir » ; « Pas pour moi » l’écarte et Claude ne le reproposera pas.</p>
          @if (!shown().length) {
            <p class="lo-empty">Aucune suggestion en attente. Demande à Claude quoi regarder : ses idées arriveront ici.</p>
          }
          <div class="suggestions">
            @for (t of shown(); track t.id) {
              <article class="sugg">
                <a class="sugg-poster" [routerLink]="['/screen/title', t.id]" [attr.aria-label]="'Ouvrir ' + t.title">
                  <app-title-poster [titleId]="t.id" [hasImage]="t.hasImage" [title]="t.title" [version]="t.updatedAt" />
                </a>
                <div class="sugg-body">
                  <div class="sugg-head">
                    <a class="sugg-name" [routerLink]="['/screen/title', t.id]">{{ t.title }}</a>
                    <span class="lo-muted sugg-meta">{{ listSub(t) }}</span>
                    @if (forLabel(t); as f) { <span class="lo-tag is-done sugg-for"><mat-icon svgIcon="groups" />{{ f }}</span> }
                  </div>
                  @if (t.suggestionReason) {
                    <p class="sugg-reason"><mat-icon svgIcon="smart_toy" /><span>{{ t.suggestionReason }}</span></p>
                  }
                </div>
                <div class="sugg-actions">
                  <button mat-flat-button type="button" [disabled]="busy() === t.id" (click)="accept(t)"><mat-icon svgIcon="bookmark_add" />Accepter</button>
                  <button mat-stroked-button type="button" [disabled]="busy() === t.id" (click)="refuse(t)"><mat-icon svgIcon="do_not_disturb_on" />Pas pour moi</button>
                </div>
              </article>
            }
          </div>
        } @else if (!shown().length) {
          <p class="lo-empty">{{ titles().length ? 'Aucun titre ici. Change de filtre.' : 'Aucun film ni série. Ajoutes-en un, ou demande à Claude d’importer ta liste.' }}</p>
        } @else if (view() === 'grid') {
          <div class="grid">
            @for (t of shown(); track t.id) {
              <div class="tile">
                <a class="tile-link" [routerLink]="['/screen/title', t.id]" [attr.aria-label]="t.title + ', ' + kindLabel(t.kind) + ', ' + state(t.state).label">
                  <span class="tile-poster">
                    <app-title-poster [titleId]="t.id" [hasImage]="t.hasImage" [title]="t.title" [version]="t.updatedAt" />
                    @if (t.state !== 'towatch' && t.state !== 'watched') { <span [class]="'lo-tag badge ' + state(t.state).tag">{{ state(t.state).label }}</span> }
                  </span>
                  <span class="tile-title">{{ t.title }}</span>
                  <span class="tile-sub"><mat-icon [svgIcon]="kindIcon(t.kind)" aria-hidden="true" /><span class="tile-meta">{{ meta(t) }}</span></span>
                  @if (seenBy(t); as by) { <span class="tile-seen">{{ by }}</span> }
                </a>
                <ng-container *ngTemplateOutlet="seenTick; context: { $implicit: t, onPoster: true }" />
              </div>
            }
          </div>
        } @else {
          <div class="lo-list">
            @for (t of shown(); track t.id) {
              <div class="lo-row row">
                <ng-container *ngTemplateOutlet="seenTick; context: { $implicit: t, onPoster: false }" />
                <a class="lo-row-main row-link" [routerLink]="['/screen/title', t.id]">
                  <app-title-poster width="40px" [showTitle]="false" [titleId]="t.id" [hasImage]="t.hasImage" [title]="t.title" [version]="t.updatedAt" />
                  <span class="lo-row-text">
                    <span class="lo-row-title">{{ t.title }}</span>
                    <span class="lo-row-sub">{{ listSub(t) }}</span>
                    @if (seenBy(t); as by) { <span class="lo-row-sub">{{ by }}</span> }
                  </span>
                  <span class="row-side">
                    <span [class]="'lo-tag ' + state(t.state).tag">{{ state(t.state).label }}</span>
                    @if (side(t); as s) { <span class="lo-muted">{{ s }}</span> }
                  </span>
                </a>
              </div>
            }
          </div>
        }
      } @else if (!error()) {
        <app-skeleton />
      }
      <ng-template #seenTick let-t let-onPoster="onPoster">
        <button mat-icon-button type="button" class="seen" [class.on-poster]="onPoster" [class.is-on]="seen(t)" [disabled]="busy() === t.id"
          [attr.aria-pressed]="seen(t)" [attr.aria-label]="seenLabel(t)" [attr.title]="seen(t) ? 'Vu · décocher' : 'Marquer comme vu'" (click)="toggleSeen(t)">
          <mat-icon [svgIcon]="seen(t) ? 'check_circle' : 'radio_button_unchecked'" />
        </button>
      </ng-template>
      <p class="lo-help">Pour remplir la bibliothèque, colle une liste ou une capture (Letterboxd, SensCritique, TV Time…) dans une discussion avec Claude :
        il crée les titres, les saisons et les épisodes, et trouve les affiches.</p>
    </app-list-page>
  `,
  styles: [`
    .strip-section { display: flex; flex-direction: column; gap: 8px; }
    .strip-title { margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
    .strip { display: flex; gap: 12px; overflow-x: auto; padding-bottom: 4px; scroll-snap-type: x proximity; }
    .next-card {
      display: flex; flex: 0 0 300px; box-sizing: border-box; align-items: center; gap: 8px; padding: 10px 12px; border-radius: 16px;
      background: var(--mat-sys-surface-container); scroll-snap-align: start;
    }
    .next-main { display: flex; min-width: 0; flex: 1 1 auto; align-items: center; gap: 12px; color: inherit; text-decoration: none; border-radius: 8px; }
    .next-main:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .next-text { display: flex; min-width: 0; flex-direction: column; }
    .next-name { overflow: hidden; font: var(--mat-sys-title-small); text-overflow: ellipsis; white-space: nowrap; }
    .next-ep { overflow: hidden; color: var(--mat-sys-on-surface); font: var(--mat-sys-body-medium); text-overflow: ellipsis; white-space: nowrap; }
    .next-sub { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); white-space: nowrap; }
    .next-tick { flex: 0 0 auto; }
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
    .chips { display: flex; align-items: flex-start; gap: 12px 16px; }
    .chip-scroll { display: flex; min-width: 0; flex: 1 1 auto; flex-wrap: wrap; gap: 8px 16px; }
    .lo-filter-chip { white-space: nowrap; cursor: pointer; }
    .view { flex: 0 0 auto; margin-left: auto; }
    .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); gap: 20px 16px; }
    .tile { position: relative; min-width: 0; }
    .tile-link { display: flex; min-width: 0; flex-direction: column; gap: 4px; color: inherit; text-decoration: none; border-radius: 8px; }
    .tile-link:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 3px; }
    .tile-link:hover .tile-title { text-decoration: underline; }
    .seen { flex: 0 0 auto; color: var(--mat-sys-on-surface-variant); }
    .seen.is-on { color: var(--mat-sys-primary); }
    .seen:not(.on-poster) { margin-left: 4px; }
    .seen.on-poster {
      position: absolute; top: 2px; right: 2px; background: color-mix(in srgb, var(--mat-sys-surface) 85%, transparent);
      --mat-icon-button-state-layer-size: 40px; width: 40px; height: 40px; padding: 8px;
    }
    .seen.on-poster.is-on { background: var(--mat-sys-primary); color: var(--mat-sys-on-primary); }
    .tile-poster { position: relative; display: block; }
    .badge { position: absolute; top: 6px; left: 6px; max-width: calc(100% - 12px); overflow: hidden; text-overflow: ellipsis; }
    .tile-title { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; font: var(--mat-sys-title-small); }
    .tile-sub {
      display: flex; min-width: 0; align-items: center; gap: 4px; overflow: hidden; color: var(--mat-sys-on-surface-variant);
      font: var(--mat-sys-body-small); white-space: nowrap;
    }
    .tile-sub mat-icon { flex: 0 0 auto; width: 16px; height: 16px; }
    .tile-meta { min-width: 0; overflow: hidden; text-overflow: ellipsis; }
    .row-link { color: inherit; text-decoration: none; padding-left: 4px; }
    .row-link:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; border-radius: 8px; }
    .row .lo-row-sub { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .row-side { display: flex; flex: 0 0 auto; flex-direction: column; align-items: flex-end; gap: 4px; margin-left: auto; }
    .sugg-intro { margin: 0; }
    .suggestions { display: grid; grid-template-columns: repeat(auto-fill, minmax(420px, 1fr)); gap: 12px; }
    .sugg {
      display: grid; grid-template-columns: 88px minmax(0, 1fr); grid-template-rows: auto 1fr; gap: 8px 14px; padding: 14px; border-radius: 16px;
      background: var(--mat-sys-surface-container);
    }
    .sugg-poster { grid-row: 1 / span 2; align-self: start; border-radius: 8px; }
    .sugg-poster:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .sugg-body { display: flex; min-width: 0; flex-direction: column; gap: 8px; }
    .sugg-head { display: flex; flex-direction: column; }
    .sugg-name { color: var(--mat-sys-on-surface); font: var(--mat-sys-title-medium); text-decoration: none; }
    .sugg-name:hover { text-decoration: underline; }
    .sugg-meta { font: var(--mat-sys-body-small); }
    .sugg-for { align-self: flex-start; margin-top: 4px; }
    .sugg-for mat-icon { width: 16px; height: 16px; }
    .kids-hint { display: flex; gap: 6px; margin: 0; }
    .kids-hint mat-icon { flex: 0 0 auto; width: 18px; height: 18px; }
    .tile-seen { overflow: hidden; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); text-overflow: ellipsis; white-space: nowrap; }
    .sugg-reason { display: flex; gap: 8px; margin: 0; font: var(--mat-sys-body-medium); }
    .sugg-reason mat-icon { flex: 0 0 auto; width: 20px; height: 20px; color: var(--mat-sys-primary); }
    .sugg-actions { display: flex; flex-wrap: wrap; align-self: end; gap: 8px; }
    .sugg-actions button { white-space: nowrap; }
    @media (max-width: 600px) {
      .grid { grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 16px 10px; }
      .chips { align-items: center; }
      .chip-scroll { flex-wrap: nowrap; overflow-x: auto; scrollbar-width: none; margin-left: -16px; padding-left: 16px; }
      .chip-scroll .lo-chips { flex-wrap: nowrap; }
      .next-card { flex-basis: min(320px, 100%); }
      .suggestions { grid-template-columns: minmax(0, 1fr); }
      .sugg { grid-template-columns: 72px minmax(0, 1fr); grid-template-rows: auto auto; }
      .sugg-poster { grid-row: 1; }
      .sugg-actions { grid-column: 1 / -1; flex-wrap: nowrap; }
      .sugg-actions button { flex: 1 1 0; min-width: 0; }
    }
  `],
})
export class ScreenLibraryPageComponent implements OnInit {
  private readonly api = inject(ScreenApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly confirm = inject(ConfirmService)
  readonly kinds = (Object.keys(KINDS) as ScreenKind[]).map(value => ({ value, ...KINDS[value] }))
  readonly query = signal('')
  /** ?tab=suggested opens Claude's suggestions (the bell's « À traiter », ADR 0034). */
  readonly tab = signal<ScreenTab>(inject(ActivatedRoute).snapshot.queryParamMap.get('tab') === 'suggested' ? 'suggested' : 'all')
  readonly kind = signal<ScreenKind | null>(null)
  readonly cancelled = signal(false)
  readonly genre = signal<string | null>(null)
  readonly view = signal<'grid' | 'list'>(readView())
  readonly titles = signal<ScreenTitleDto[]>([])
  readonly loaded = signal(false)
  readonly error = signal('')
  readonly busy = signal<string | null>(null)
  readonly ticking = signal<string | null>(null)
  readonly genres = computed(() => genresOf(this.titles()))
  readonly tabs = computed(() => tabsFor(this.titles()))
  readonly kidNames = computed(() => {
    const first = this.titles().find(t => t.profiles.length > 1)
    return first ? names(others(first).map(p => p.name)) : ''
  })
  private readonly filter = computed(() => ({ query: this.query(), kind: this.kind(), cancelled: this.cancelled(), genre: this.genre() }))
  readonly counts = computed(() => tabCounts(this.titles(), this.filter()))
  readonly shown = computed(() => {
    const tab = this.tab()
    const filter = tab === 'suggested' ? { query: this.query(), kind: null, cancelled: false, genre: null } : this.filter()
    return filterTitles(this.titles(), { ...filter, tab })
  })
  readonly strip = computed(() => this.kind() === 'film' ? [] : continuing(this.titles()))

  async ngOnInit(): Promise<void> {
    try { this.titles.set(await firstValueFrom(this.api.titles())); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loaded.set(true) }
  }

  state(state: ScreenState) { return STATES[state] }
  kindLabel(kind: ScreenKind): string { return KINDS[kind].label }
  kindIcon(kind: ScreenKind): string { return KINDS[kind].icon }
  meta(title: ScreenTitleDto): string { return cardMeta(title) }
  listSub(title: ScreenTitleDto): string { return listMeta(title) }
  seenBy(title: ScreenTitleDto): string { return seenByLabel(title) }
  forLabel(title: ScreenTitleDto): string { return suggestedForLabel(title) }
  side(title: ScreenTitleDto): string {
    if (title.state === 'watching' && title.nextEpisode) return episodeCode(title.nextEpisode)
    return title.lastRating !== null ? `${title.lastRating}/10` : ''
  }
  code(title: ScreenTitleDto): string { return title.nextEpisode ? episodeCode(title.nextEpisode) : '' }
  /** "Prochain : S2 É7", with the episode's title when it has one. */
  nextLabel(title: ScreenTitleDto): string {
    const next = title.nextEpisode
    if (!next) return ''
    return next.title ? `${episodeCode(next)} · ${next.title}` : `Prochain : ${episodeCode(next)}`
  }

  setView(view: 'grid' | 'list'): void {
    this.view.set(view)
    try { globalThis.localStorage?.setItem(VIEW_KEY, view) } catch { /* private mode: the grid comes back */ }
  }

  async tickNext(title: ScreenTitleDto): Promise<void> {
    const next = title.nextEpisode
    if (!next || this.ticking()) return
    this.ticking.set(title.id)
    try {
      const updated = await firstValueFrom(this.api.tick(title.id, next.id))
      this.replace(updated)
      const message = updated.nextEpisode ? `${episodeCode(next)} vu · prochain ${episodeCode(updated.nextEpisode)}` : `${episodeCode(next)} vu`
      this.snack.open(message, undefined, { duration: 4000 })
      if (!updated.nextEpisode && updated.production !== 'running' && updated.state === 'watching') await this.finishAfterLast(updated)
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.ticking.set(null)
    }
  }

  seen(title: ScreenTitleDto): boolean { return isSeen(title, this.tab()) }

  seenLabel(title: ScreenTitleDto): string {
    const kids = this.tab() === 'kids' && title.kind === 'film'
    if (this.seen(title)) return `Décocher « Vu » pour « ${title.title} »${kids ? ` (${names(others(title).map(p => p.name))})` : ''}`
    return `Marquer « ${title.title} » comme vu${kids ? ` par ${names(missingProfiles(title, 'kids').map(p => p.name))}` : ''}`
  }

  /**
   * The quick « Vu » tick: a film is marked seen today by the profiles of the tick who had not seen it (the user, or the
   * children in « À voir enfants »), or they leave their last viewing; a series gets or loses a viewing.
   */
  async toggleSeen(title: ScreenTitleDto): Promise<void> {
    if (this.busy()) return
    if (title.kind === 'film') return this.toggleFilm(title)
    if (!isSeen(title)) {
      const request = seenAction(title) === 'finish'
        ? this.api.finish(title.id, { day: null, viewers: [] })
        : this.api.addPastViewing(title.id, {
          outcome: 'watched', startedOn: null, finishedOn: parisToday(), reason: null, allEpisodes: true, viewers: [],
        })
      const updated = await this.call(title, request)
      if (!updated) return
      this.snack.open(`« ${title.title} » vu`, 'Annuler', { duration: 5000 }).onAction().subscribe(() => {
        const current = this.titles().find(t => t.id === updated.id)
        const added = current && lastSeenViewing(current)
        if (current && added) void this.removeSeen(current, added.id, `« ${title.title} » n’est plus marqué vu`)
      })
      return
    }
    const viewing = lastSeenViewing(title)
    if (!viewing) return
    const lost = untickLoses(title, viewing.viewers.map(v => v.memberProfileId))
    if (lost && !await this.confirm.ask({
      message: `Retirer ce visionnage de « ${title.title} » ? Tu perdras ${lost}.`, confirmLabel: 'Retirer', danger: true,
    })) return
    await this.removeSeen(title, viewing.id, `« ${title.title} » n’est plus marqué vu`)
  }

  private async toggleFilm(title: ScreenTitleDto): Promise<void> {
    const tab = this.tab()
    if (!isSeen(title, tab)) {
      const ids = missingProfiles(title, tab).map(p => p.memberProfileId)
      const who = names(missingProfiles(title, tab).map(p => p.name))
      const updated = await this.call(title, this.api.markSeen(title.id, ids))
      if (!updated) return
      const message = tab === 'kids' ? `« ${title.title} » vu par ${who}` : `« ${title.title} » vu`
      this.snack.open(message, 'Annuler', { duration: 5000 }).onAction().subscribe(() => {
        const current = this.titles().find(t => t.id === updated.id)
        if (current) void this.unmark(current, ids, `« ${title.title} » n’est plus marqué vu`)
      })
      return
    }
    const ids = tickProfiles(title, tab).filter(p => p.seen).map(p => p.memberProfileId)
    const lost = untickLoses(title, ids)
    if (lost && !await this.confirm.ask({
      message: `Retirer « Vu » pour « ${title.title} » ? Tu perdras ${lost}.`, confirmLabel: 'Retirer', danger: true,
    })) return
    await this.unmark(title, ids, `« ${title.title} » n’est plus marqué vu`)
  }

  private async unmark(title: ScreenTitleDto, profileIds: string[], message: string): Promise<void> {
    if (await this.call(title, this.api.unmarkSeen(title.id, profileIds))) this.snack.open(message, undefined, { duration: 4000 })
  }

  private async removeSeen(title: ScreenTitleDto, viewingId: string, message: string): Promise<void> {
    if (await this.call(title, this.api.removeViewing(title.id, viewingId))) this.snack.open(message, undefined, { duration: 4000 })
  }

  private async call(title: ScreenTitleDto, request: Observable<ScreenTitleDto>): Promise<ScreenTitleDto | null> {
    this.busy.set(title.id)
    try {
      const updated = await firstValueFrom(request)
      this.replace(updated)
      return updated
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
      return null
    } finally {
      this.busy.set(null)
    }
  }

  accept(title: ScreenTitleDto): Promise<void> {
    return this.run(title, this.api.accept(title.id), `« ${title.title} » rangé dans « À voir »`)
  }

  async refuse(title: ScreenTitleDto): Promise<void> {
    const result = await firstValueFrom(openEditor<ViewingDialogComponent, ViewingDialogData, ViewingDialogResult>(this.dialog, ViewingDialogComponent,
      { mode: 'refuse', title, today: parisToday() }).afterClosed())
    if (!result) return
    this.replace(result.title)
    this.snack.open(result.message, undefined, { duration: 4000 })
  }

  async add(): Promise<void> {
    const result = await firstValueFrom(openEditor<TitleDialogComponent, TitleDialogData, TitleDialogResult>(this.dialog, TitleDialogComponent, { title: null }).afterClosed())
    if (result?.title) await this.router.navigate(['/screen/title', result.title.id])
  }

  private async finishAfterLast(title: ScreenTitleDto): Promise<void> {
    const result = await firstValueFrom(openEditor<ViewingDialogComponent, ViewingDialogData, ViewingDialogResult>(this.dialog, ViewingDialogComponent,
      { mode: 'finish', title, afterLastEpisode: true, today: parisToday() }).afterClosed())
    if (!result) return
    this.replace(result.title)
    this.snack.open(result.message, undefined, { duration: 4000 })
  }

  private async run(title: ScreenTitleDto, request: Observable<ScreenTitleDto>, message: string): Promise<void> {
    if (await this.call(title, request)) this.snack.open(message, undefined, { duration: 4000 })
  }

  private replace(title: ScreenTitleDto): void {
    this.titles.update(list => list.map(t => t.id === title.id ? title : t))
  }
}

function readView(): 'grid' | 'list' {
  try { return globalThis.localStorage?.getItem(VIEW_KEY) === 'list' ? 'list' : 'grid' } catch { return 'grid' }
}
