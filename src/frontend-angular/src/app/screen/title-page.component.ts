import { Location } from '@angular/common'
import { Component, computed, DestroyRef, inject, OnInit, signal, viewChild } from '@angular/core'
import { takeUntilDestroyed } from '@angular/core/rxjs-interop'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router } from '@angular/router'
import { firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { RatingStarsComponent } from '@/app/shared/ui/rating-stars.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { ScreenApiService } from './screen-api.service'
import type { ScreenProfileStateDto, ScreenTitleDto, ScreenViewingDto } from './screen.models'
import { dateLabel } from '@/app/shared/ui/library-rules'
import {
  alreadySeenMessage, alreadySeenRequest, episodeCode, infoLine, KINDS, lastSeenViewing, PRODUCTIONS, profileNames, seasonRatingsLabel, seasonsLabel, stateDetail, STATES, viewingDates, viewingTitle,
} from './screen-rules'
import { PublicRatingsComponent } from './public-ratings.component'
import { TitleDialogComponent, type TitleDialogData, type TitleDialogResult } from './title-dialog.component'
import { TitlePosterComponent } from './title-poster.component'
import { TitleSeasonsComponent } from './title-seasons.component'
import { ViewingDialogComponent, type ViewingDialogData, type ViewingDialogMode, type ViewingDialogResult } from './viewing-dialog.component'
import { parisToday } from '@/app/core/paris-day'

interface Action { label: string, icon: string, main: boolean, run: () => void }

/**
 * One film or series (ADR 0025): poster, type, year, duration or production status, genres; its state with the actions
 * it allows; for a series, foldable seasons with their episodes to tick (`app-title-seasons`); the viewings, most
 * recent first, with rating, review and season ratings, the last one's rating under the state; the French summary; remarks. Changes go through windows.
 */
@Component({
  selector: 'app-title-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, PublicRatingsComponent, RatingStarsComponent, SkeletonComponent, TitlePosterComponent, TitleSeasonsComponent],
  template: `
    <div class="lo-page title-page">
      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (title(); as t) {
        <header class="head">
          <button mat-icon-button class="lo-back-link" type="button" (click)="back()" aria-label="Retour"><mat-icon svgIcon="arrow_back" /></button>
          <h1 class="lo-bar-title head-title">{{ kind().label }}</h1>
          <button mat-flat-button type="button" class="lo-desktop-only" (click)="edit(t)"><mat-icon svgIcon="edit" />Modifier</button>
          <button mat-icon-button type="button" class="lo-phone-only" (click)="edit(t)" aria-label="Modifier la fiche" title="Modifier la fiche">
            <mat-icon svgIcon="edit" /></button>
        </header>

        <div class="layout">
          <div class="side">
            <app-title-poster class="poster" [titleId]="t.id" [hasImage]="t.hasImage" [title]="t.title" [version]="t.updatedAt"
              [alt]="t.hasImage ? 'Affiche : ' + t.title : ''" [zoomable]="true" />
            <div class="facts">
              <h2 class="title">{{ t.title }}</h2>
              <span class="info"><mat-icon [svgIcon]="kind().icon" />{{ info() }}</span>
              @if (t.kind === 'series') { <span class="lo-muted seasons-line">{{ seasonsText() }}</span> }
              @if (production(); as p) {
                <span class="production">
                  <span [class]="'lo-tag ' + p.tag"><mat-icon [svgIcon]="p.icon" />{{ p.label }}</span>
                  <span class="lo-muted">{{ p.help }}</span>
                </span>
              }
              @if (t.genres.length) {
                <span class="lo-chips">@for (g of t.genres; track g) { <span class="lo-chip">{{ g }}</span> }</span>
              }
              <app-public-ratings [title]="t" (titleChange)="title.set($event)" />
            </div>
          </div>

          <div class="main">
            <section class="lo-panel" aria-label="État">
              <div class="state">
                <span [class]="'lo-tag ' + state().tag"><mat-icon [svgIcon]="state().icon" />{{ state().label }}</span>
                <span class="lo-muted">{{ detail() }}</span>
              </div>
              @if (lastWatched(); as v) {
                <div class="my-rating">
                  <span class="lo-muted">Ma note</span>
                  <app-rating-stars [value]="myRating()" [disabled]="busy()" (rate)="rateLast(v, $event)" />
                </div>
              }
              @if (t.suggestionReason) {
                <p class="reason"><mat-icon svgIcon="smart_toy" />
                  <span><strong>{{ t.state === 'suggested' ? 'Pourquoi Claude le propose' : 'Proposé par Claude' }} :</strong> {{ t.suggestionReason }}</span></p>
              }
              @if (progress() !== null) {
                <div class="bar" role="progressbar" aria-label="Épisodes vus" aria-valuemin="0" [attr.aria-valuemax]="t.episodesTotal"
                  [attr.aria-valuenow]="t.episodesSeen"><span [style.width.%]="progress()"></span></div>
              }
              @if (actions().length) {
                <div class="actions">
                  @for (a of actions(); track a.label) {
                    @if (a.main) {
                      <button mat-flat-button type="button" [disabled]="busy()" (click)="a.run()"><mat-icon [svgIcon]="a.icon" />{{ a.label }}</button>
                    } @else {
                      <button mat-stroked-button type="button" [disabled]="busy()" (click)="a.run()"><mat-icon [svgIcon]="a.icon" />{{ a.label }}</button>
                    }
                  }
                </div>
              }
            </section>

            <section class="lo-section" aria-labelledby="title-summary">
              <div class="lo-section-head"><h2 id="title-summary">Résumé</h2></div>
              @if (t.summary) {
                <p class="summary">{{ t.summary }}</p>
                @if (t.summaryFromTmdb) { <span class="lo-help">Synopsis TMDB.</span> }
              } @else {
                <p class="lo-muted summary">Pas de résumé en français pour l’instant : TMDB n’en a pas, ou ses notes ne sont pas encore récupérées.
                  Tu peux en écrire un avec « Modifier ».</p>
              }
            </section>

            @if (who().length) {
              <section class="lo-section" aria-labelledby="title-who">
                <div class="lo-section-head"><h2 id="title-who">Qui l’a vu</h2></div>
                <div class="lo-list">
                  @for (w of who(); track w.profile.memberProfileId) {
                    <div class="lo-row who">
                      <span class="lo-row-main">
                        <mat-icon class="lo-lead-icon" [class.is-seen]="w.profile.seen" [svgIcon]="w.icon" />
                        <span class="lo-row-text">
                          <span class="lo-row-title">{{ w.profile.name }}</span>
                          <span class="lo-row-sub">{{ w.detail }}</span>
                        </span>
                        @if (w.profile.seen && w.profile.lastRating !== null) {
                          <span class="rating">{{ w.profile.lastRating }}<span class="lo-muted">/10</span></span>
                        }
                        @if (w.canMark) {
                          <button mat-stroked-button type="button" [disabled]="busy()" (click)="markSeenBy(w.profile)"
                            [attr.aria-label]="'Vu par ' + w.profile.name"><mat-icon svgIcon="check" />Vu</button>
                        }
                      </span>
                    </div>
                  }
                </div>
              </section>
            }

            @if (t.kind === 'series') {
              <app-title-seasons [title]="t" (titleChange)="title.set($event)" (add)="openViewing('season')" (rate)="openViewing('rate', undefined, false, $event)"
                (lastSeen)="openViewing('finish', undefined, true)" />
            }

            <section class="lo-section" aria-labelledby="title-viewings">
              <div class="lo-section-head">
                <h2 id="title-viewings">Visionnages</h2>
                @if (!current()) {
                  <button mat-button type="button" class="head-add" (click)="openViewing('past')"><mat-icon svgIcon="add" />Visionnage passé</button>
                }
              </div>
              @if (viewings().length) {
                <div class="lo-list">
                  @for (v of viewings(); track v.viewing.id) {
                    <button type="button" class="lo-row viewing" (click)="openViewing('edit', v.viewing)" [attr.aria-label]="'Modifier : ' + v.title">
                      <span class="lo-row-main">
                        <mat-icon class="lo-lead-icon" [svgIcon]="v.icon" />
                        <span class="lo-row-text">
                          <span class="lo-row-title">{{ v.title }}</span>
                          <span class="lo-row-sub">{{ v.dates }}</span>
                          @if (v.seasons) { <span class="lo-row-sub">{{ v.seasons }}</span> }
                          @if (v.people) { <span class="lo-row-sub">{{ v.people }}</span> }
                          @for (line of v.texts; track $index) { <span class="text">{{ line }}</span> }
                        </span>
                        @if (v.rating !== null) { <span class="rating">{{ v.rating }}<span class="lo-muted">/10</span></span> }
                      </span>
                    </button>
                  }
                </div>
              } @else {
                <p class="lo-muted">Pas encore vu.</p>
              }
            </section>

            <section class="lo-section" aria-labelledby="title-notes">
              <div class="lo-section-head"><h2 id="title-notes">Remarques</h2></div>
              <p class="notes" [class.lo-muted]="!t.notes">{{ t.notes || 'Aucune remarque.' }}</p>
            </section>
          </div>
        </div>
      } @else if (!error()) {
        <app-skeleton variant="page" />
      }
    </div>
  `,
  styles: [`
    .title-page { max-width: 1040px; }
    .head { display: flex; align-items: center; gap: 8px; }
    .head-title { flex: 1 1 auto; margin: 0; }
    .layout { display: flex; flex-wrap: wrap; align-items: flex-start; gap: 24px; }
    .side { display: flex; flex: 0 1 220px; min-width: 0; flex-direction: column; gap: 16px; }
    .main { display: flex; flex: 999 1 420px; min-width: 0; flex-direction: column; gap: 20px; }
    .poster { width: 100%; }
    .facts { display: flex; min-width: 0; flex-direction: column; gap: 8px; }
    .title { margin: 0; font: var(--mat-sys-headline-small); }
    .info { display: inline-flex; align-items: center; gap: 6px; color: var(--mat-sys-on-surface-variant); }
    .seasons-line { font: var(--mat-sys-body-medium); }
    .info mat-icon { flex: 0 0 auto; width: 18px; height: 18px; }
    .production { display: flex; flex-direction: column; align-items: flex-start; gap: 2px; }
    .production .lo-muted { font: var(--mat-sys-body-small); }
    .lo-tag mat-icon { width: 16px; height: 16px; margin-right: 4px; }
    .state { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
    .my-rating { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; }
    .reason { display: flex; gap: 8px; margin: 0; padding: 12px; border-radius: 12px; background: var(--mat-sys-surface); }
    .reason mat-icon { flex: 0 0 auto; width: 20px; height: 20px; color: var(--mat-sys-primary); }
    .reason strong { font-weight: 600; }
    .bar { display: block; overflow: hidden; border-radius: 4px; background: var(--mat-sys-surface-container-highest); }
    .bar { height: 8px; }
    .bar span { display: block; height: 100%; background: var(--mat-sys-primary); }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .actions button { white-space: nowrap; }
    .head-add { margin-left: auto; }
    .who .lo-row-main { padding-right: 8px; }
    .who .lo-lead-icon.is-seen { color: var(--mat-sys-primary); }
    .viewing { width: 100%; border: 0; background: transparent; color: inherit; font: inherit; text-align: left; cursor: pointer; }
    .viewing:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; }
    .text { white-space: pre-line; }
    .rating { flex: 0 0 auto; font: var(--mat-sys-title-large); font-weight: 700; }
    .rating .lo-muted { font: var(--mat-sys-label-medium); }
    .notes { margin: 0; white-space: pre-line; }
    .summary { margin: 0; white-space: pre-line; line-height: 1.5; }
    @media (max-width: 600px) {
      .side { flex: 1 1 100%; flex-direction: row; }
      .poster { width: 112px; }
      .title { font: var(--mat-sys-title-large); }
    }
  `],
})
export class TitlePageComponent implements OnInit {
  private readonly api = inject(ScreenApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly route = inject(ActivatedRoute)
  private readonly router = inject(Router)
  private readonly location = inject(Location)
  private readonly destroyRef = inject(DestroyRef)
  private id = ''
  readonly title = signal<ScreenTitleDto | null>(null)
  readonly error = signal('')
  readonly busy = signal(false)
  private readonly seasons = viewChild(TitleSeasonsComponent)
  readonly state = computed(() => STATES[this.title()?.state ?? 'towatch'])
  readonly kind = computed(() => KINDS[this.title()?.kind ?? 'film'])
  readonly info = computed(() => { const t = this.title(); return t ? infoLine(t) : '' })
  readonly seasonsText = computed(() => { const t = this.title(); return t ? seasonsLabel(t) : '' })
  readonly detail = computed(() => { const t = this.title(); return t ? stateDetail(t) : '' })
  readonly production = computed(() => { const p = this.title()?.production; return p ? PRODUCTIONS[p] : null })
  readonly current = computed(() => this.title()?.viewings.find(v => v.outcome === 'watching') ?? null)
  /** The user's (main profile's) id. */
  private readonly me = computed(() => this.title()?.profiles[0]?.memberProfileId ?? '')
  /** The user's last viewing seen to the end: their rating shows (and is changed) right under the state. */
  readonly lastWatched = computed(() => {
    const t = this.title()
    if (!t) return null
    const last = lastSeenViewing(t, this.me())
    return last && (t.kind === 'film' || last === lastSeenViewing(t)) ? last : null
  })
  readonly myRating = computed(() => this.lastWatched()?.viewers.find(v => v.memberProfileId === this.me())?.rating ?? null)
  /** « Qui l'a vu »: a film of a household with several profiles, one row per profile. */
  readonly who = computed(() => {
    const t = this.title()
    if (!t || t.kind !== 'film' || t.profiles.length < 2) return []
    return t.profiles.map(profile => {
      const last = [...t.viewings].reverse().find(v => v.viewers.some(r => r.memberProfileId === profile.memberProfileId))
      let detail = 'Pas encore vu'
      if (profile.seen) {
        detail = profile.lastFinishedOn ? `Vu le ${dateLabel(profile.lastFinishedOn)}` : 'Vu, date inconnue'
        if (profile.watchCount > 1) detail += ` · ${profile.watchCount} fois`
      } else if (last?.outcome === 'abandoned') {
        detail = last.finishedOn ? `Abandonné en route le ${dateLabel(last.finishedOn)}` : 'Abandonné en route'
      }
      const icon = profile.seen ? 'check_circle' : last?.outcome === 'abandoned' ? 'pause_circle' : 'radio_button_unchecked'
      return { profile, detail, icon, canMark: !profile.seen && t.state !== 'suggested' }
    })
  })
  readonly progress = computed(() => {
    const t = this.title()
    if (!t || t.kind !== 'series' || !(t.state === 'watching' || t.state === 'uptodate') || !t.episodesTotal) return null
    return Math.round(t.episodesSeen * 100 / t.episodesTotal)
  })
  /** Most recent first. */
  readonly viewings = computed(() => {
    const t = this.title()
    const list = t?.viewings ?? []
    const household = !!t && t.profiles.length > 1
    return list.map((viewing, index) => {
      const many = household && t!.kind === 'film'
      const name = (id: string) => profileNames(t!, [id]) || 'Profil retiré'
      const single = viewing.viewers.length === 1 ? viewing.viewers[0]! : null
      const reviews = viewing.viewers.filter(v => v.review).map(v => many ? `${name(v.memberProfileId)} : ${v.review}` : v.review!)
      return {
        viewing,
        title: viewingTitle(viewing, index, list.length),
        dates: viewingDates(viewing, t!.kind) + (many ? ` · ${profileNames(t!, viewing.viewers.map(v => v.memberProfileId))}` : ''),
        seasons: seasonRatingsLabel(viewing) ? `Saisons : ${seasonRatingsLabel(viewing)}` : '',
        people: many && viewing.viewers.length > 1 && viewing.viewers.some(v => v.rating !== null)
          ? viewing.viewers.map(v => `${name(v.memberProfileId)} ${v.rating === null ? '—' : `${v.rating}/10`}`).join(' · ') : '',
        texts: viewing.outcome === 'abandoned' ? (viewing.abandonReason ? [viewing.abandonReason] : []) : reviews,
        rating: single && (!many || viewing.viewers.length === 1) ? single.rating : null,
        icon: STATES[viewing.outcome].icon,
      }
    }).reverse()
  })
  readonly actions = computed<Action[]>(() => {
    const t = this.title()
    if (!t) return []
    const dialog = (label: string, icon: string, mode: ViewingDialogMode, main = false): Action => ({ label, icon, main, run: () => void this.openViewing(mode) })
    const call = (label: string, icon: string, request: () => Observable<ScreenTitleDto>, message: string, main = true): Action =>
      ({ label, icon, main, run: () => void this.run(request(), message) })
    const accept = call('Accepter', 'bookmark_add', () => this.api.accept(t.id), 'Rangé dans « À voir »')
    const refuse = dialog('Pas pour moi', 'do_not_disturb_on', 'refuse')
    const seen: Action = { label: 'Déjà vu', icon: 'check', main: false, run: () => void this.alreadySeen(t) }
    const notWanted = dialog('Pas pour moi', 'do_not_disturb_on', 'notwanted')
    const unwant = call('Remettre à voir', 'bookmark_add', () => this.api.clearNotWanted(t.id), 'Remis dans « À voir »')
    if (t.kind === 'film') {
      switch (t.state) {
        case 'suggested': return [accept, seen, refuse]
        case 'towatch': return [dialog('Vu', 'check', 'finish', true), dialog('Abandonné en route', 'pause', 'abandon'), notWanted]
        case 'notwanted': return [unwant, dialog('Vu', 'check', 'finish')]
        case 'abandoned': return [dialog('Vu en entier', 'check', 'finish', true)]
        default: return [dialog('Revu', 'replay', 'finish', true)]
      }
    }
    const next = t.nextEpisode
    const tickNext: Action[] = next ? [{ label: `${episodeCode(next)} vu`, icon: 'check', main: true, run: () => void this.seasons()?.toggleTick(next) }] : []
    switch (t.state) {
      case 'suggested': return [accept, seen, refuse]
      case 'towatch': return [...tickNext, notWanted]
      case 'notwanted': return [unwant, ...tickNext.map(a => ({ ...a, main: false }))]
      case 'watching': return [...tickNext, dialog('Terminer', 'flag', 'finish', !next), dialog('Abandonner', 'pause', 'abandon')]
      case 'uptodate': return [dialog('Terminer', 'flag', 'finish'), dialog('Abandonner', 'pause', 'abandon')]
      case 'watched': return [call('Revoir', 'replay', () => this.api.rewatch(t.id), 'Nouveau visionnage : les coches repartent de zéro')]
      case 'abandoned': return [call('Reprendre', 'play_arrow', () => this.api.resume(t.id), 'Visionnage repris, les épisodes cochés sont gardés')]
    }
  })

  ngOnInit(): void {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      this.id = params.get('id') ?? ''
      void this.load()
    })
  }

  back(): void {
    if (globalThis.history?.length > 1) this.location.back()
    else void this.router.navigate(['/screen'])
  }

  /**
   * Rates the user's last viewing in one click (optimistic): the stars change at once, a failure puts them back. The other
   * viewers keep their ratings.
   */
  async rateLast(viewing: ScreenViewingDto, rating: number | null): Promise<void> {
    const t = this.title()
    if (!t || this.busy()) return
    this.busy.set(true)
    const viewers = viewing.viewers.map(v => v.memberProfileId === this.me() ? { ...v, rating } : v)
    this.title.set({ ...t, viewings: t.viewings.map(v => v.id === viewing.id ? { ...v, viewers } : v) })
    try {
      this.title.set(await firstValueFrom(this.api.updateViewing(t.id, viewing.id, {
        startedOn: viewing.startedOn, finishedOn: viewing.finishedOn, reason: null, viewers,
      })))
      this.snack.open(rating === null ? 'Note retirée' : `Noté ${rating}/10`, undefined, { duration: 3000 })
    } catch (error) {
      this.title.set(t)
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.busy.set(false)
    }
  }

  async edit(title: ScreenTitleDto): Promise<void> {
    const result = await firstValueFrom(openEditor<TitleDialogComponent, TitleDialogData, TitleDialogResult>(this.dialog, TitleDialogComponent, { title }).afterClosed())
    if (!result) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    if (result.title) this.title.set(result.title)
    else await this.router.navigate(['/screen'])
  }

  /** « Vu » on a row of « Qui l'a vu »: the window opens for that profile, with their rating and review. */
  markSeenBy(profile: ScreenProfileStateDto): void {
    void this.openViewing('finish', undefined, false, undefined, [profile.memberProfileId])
  }

  async openViewing(mode: ViewingDialogMode, viewing?: ScreenViewingDto, afterLastEpisode = false, season?: number, profileIds?: string[]): Promise<void> {
    const title = this.title()
    if (!title) return
    const result = await firstValueFrom(openEditor<ViewingDialogComponent, ViewingDialogData, ViewingDialogResult>(this.dialog, ViewingDialogComponent,
      { mode, title, viewing, afterLastEpisode, season, profileIds, today: parisToday() }).afterClosed())
    if (!result) return
    this.title.set(result.title)
    if (mode === 'season') {
      const added = result.title.seasons.at(-1)?.number
      if (added) this.seasons()?.open(added)
    }
    this.snack.open(result.message, undefined, { duration: 4000 })
  }

  private async alreadySeen(title: ScreenTitleDto): Promise<void> {
    this.busy.set(true)
    try {
      const updated = await firstValueFrom(this.api.addPastViewing(title.id, alreadySeenRequest(title)))
      this.title.set(updated)
      const added = lastSeenViewing(updated)
      if (!added) return
      this.snack.open(alreadySeenMessage(title), 'Annuler', { duration: 5000 }).onAction()
        .subscribe(() => void this.run(this.api.undoAlreadySeen(title, added.id), 'De retour dans les suggestions'))
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.busy.set(false)
    }
  }

  private async run(request: Observable<ScreenTitleDto>, message: string): Promise<void> {
    this.busy.set(true)
    try {
      this.title.set(await firstValueFrom(request))
      this.snack.open(message, undefined, { duration: 4000 })
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.busy.set(false)
    }
  }

  private async load(): Promise<void> {
    try {
      this.title.set(await firstValueFrom(this.api.title(this.id)))
      this.error.set('')
    }
    catch (error) { this.error.set(apiErrorMessage(error)) }
  }
}
