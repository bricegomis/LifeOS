import { Location } from '@angular/common'
import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core'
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
import type { ScreenEpisodeDto, ScreenProfileStateDto, ScreenSeasonDto, ScreenTitleDto, ScreenViewingDto } from './screen.models'
import {
  canTick, dateLabel, episodeCode, infoLine, KINDS, lastSeenViewing, PRODUCTIONS, profileNames, publicRatingBadges, publicRatingsStatus, seasonRatingsLabel,
  seasonsLabel, shortDate, stateDetail, STATES, upToCount, viewingDates, viewingTitle, withTick,
} from './screen-rules'
import { RatingsDialogComponent, type RatingsDialogData, type RatingsDialogResult } from './ratings-dialog.component'
import { TitleDialogComponent, type TitleDialogData, type TitleDialogResult } from './title-dialog.component'
import { TitlePosterComponent } from './title-poster.component'
import { ViewingDialogComponent, type ViewingDialogData, type ViewingDialogMode, type ViewingDialogResult } from './viewing-dialog.component'
import { parisToday } from '@/app/core/paris-day'

interface Action { label: string, icon: string, main: boolean, run: () => void }

/**
 * One film or series (ADR 0025): poster, type, year, duration or production status, genres; its state with the actions
 * it allows; for a series, foldable seasons with their episodes to tick (« Vu jusqu'ici » ticks the ones before) and
 * their rating; the viewings, most recent first, with rating, review and season ratings, the last one's rating under the state; the French summary; remarks. Changes go through windows.
 */
@Component({
  selector: 'app-title-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RatingStarsComponent, SkeletonComponent, TitlePosterComponent],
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
              <div class="public" aria-label="Notes du public">
                <span class="public-head">
                  <span class="lo-muted">Notes du public</span>
                  <button mat-icon-button type="button" class="public-edit" (click)="openRatings(t)"
                    aria-label="Mettre à jour les notes du public ou corriger le titre trouvé" title="Mettre à jour ou corriger">
                    <mat-icon svgIcon="sync" /></button>
                </span>
                @if (badges().length) {
                  <span class="badges">
                    @for (b of badges(); track b.site) {
                      @if (b.url) {
                        <a class="badge" [href]="b.url" target="_blank" rel="noopener" [attr.aria-label]="b.label + ' (ouvre le site)'" [title]="b.label">
                          <span class="badge-site">{{ b.site }}</span><span class="badge-value">{{ b.value }}</span></a>
                      } @else {
                        <span class="badge" [attr.aria-label]="b.label" [title]="b.label">
                          <span class="badge-site">{{ b.site }}</span><span class="badge-value">{{ b.value }}</span></span>
                      }
                    }
                  </span>
                } @else {
                  <span class="lo-help">{{ ratingsStatus() }}</span>
                }
              </div>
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
              <section class="lo-section" aria-labelledby="title-seasons">
                <div class="lo-section-head">
                  <h2 id="title-seasons">Saisons</h2>
                  <button mat-button type="button" class="head-add" (click)="openViewing('season')"><mat-icon svgIcon="add" />Ajouter une saison</button>
                </div>
                @if (readOnlyHint(); as hint) { <p class="lo-help hint">{{ hint }}</p> }
                @if (t.seasons.length) {
                  <div class="lo-list seasons">
                    @for (s of t.seasons; track s.number) {
                      <div class="season">
                        <div class="season-head">
                          <button type="button" class="season-toggle" [attr.aria-expanded]="isOpen(s)" (click)="toggle(s)">
                            <mat-icon [svgIcon]="isOpen(s) ? 'keyboard_arrow_up' : 'keyboard_arrow_down'" />
                            <span class="season-text">
                              <span class="season-line"><span class="season-name">Saison {{ s.number }}</span>
                                <span class="lo-muted">{{ s.seen }}/{{ s.episodeCount }} vus</span></span>
                              <span class="mini-bar" aria-hidden="true"><span [style.width.%]="percent(s)"></span></span>
                            </span>
                          </button>
                          @if (s.rating !== null) {
                            <button mat-button type="button" class="season-rating" [disabled]="!canRate()" (click)="rate(s)"
                              [attr.aria-label]="'Saison ' + s.number + ' notée ' + s.rating + ' sur 10, changer la note'">
                              <span class="rating-value">{{ s.rating }}</span><span class="lo-muted">/10</span></button>
                          } @else if (canRate()) {
                            <button mat-button type="button" class="season-rate" (click)="rate(s)" [attr.aria-label]="'Noter la saison ' + s.number">
                              <mat-icon svgIcon="star" />Noter</button>
                          }
                        </div>
                        @if (isOpen(s)) {
                          <ul class="episodes">
                            @for (e of s.episodes; track e.id) {
                              <li class="episode" [class.is-next]="isNext(e)">
                                <button mat-icon-button type="button" class="check" [class.is-on]="e.seen" [disabled]="!tickable() || pending() === e.id"
                                  [attr.aria-label]="(e.seen ? 'Décocher ' : 'Marquer vu ') + 'S' + e.season + ' É' + e.number"
                                  [attr.aria-pressed]="e.seen" (click)="toggleTick(e)">
                                  <mat-icon [svgIcon]="e.seen ? 'check_circle' : 'radio_button_unchecked'" />
                                </button>
                                <span class="ep-text">
                                  <span class="ep-title">{{ epTitle(e) }}</span>
                                  @if (epSub(e); as sub) { <span class="ep-sub">{{ sub }}</span> }
                                </span>
                                @if (tickable() && !e.seen && upTo(e) > 1) {
                                  <button mat-icon-button type="button" class="up-to" [disabled]="pending() !== null" (click)="tickUpTo(e)"
                                    [attr.aria-label]="'Vu jusqu’ici : S' + e.season + ' É' + e.number + ' et les ' + (upTo(e) - 1) + ' d’avant'"
                                    [attr.title]="'Vu jusqu’ici (' + upTo(e) + ' épisodes)'"><mat-icon svgIcon="done_all" /></button>
                                }
                              </li>
                            }
                          </ul>
                        }
                      </div>
                    }
                  </div>
                  <p class="lo-help"><mat-icon svgIcon="done_all" class="inline-icon" /> « Vu jusqu’ici » coche un épisode et tous ceux d’avant.
                    Claude remplit les saisons, les titres et les dates.</p>
                } @else {
                  <p class="lo-muted">Aucune saison. Ajoutes-en une, ou demande à Claude de les remplir.</p>
                }
              </section>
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
    .bar, .mini-bar { display: block; overflow: hidden; border-radius: 4px; background: var(--mat-sys-surface-container-highest); }
    .bar { height: 8px; }
    .mini-bar { height: 4px; }
    .bar span, .mini-bar span { display: block; height: 100%; background: var(--mat-sys-primary); }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .actions button { white-space: nowrap; }
    .head-add { margin-left: auto; }
    .hint { margin: 0; }
    .season + .season { border-top: 1px solid var(--mat-sys-outline-variant); }
    .season-head { display: flex; align-items: center; gap: 4px; padding-right: 8px; }
    .season-toggle {
      display: flex; min-width: 0; min-height: 64px; flex: 1 1 auto; align-items: center; gap: 12px; padding: 8px 12px 8px 16px; border: 0;
      background: transparent; color: var(--mat-sys-on-surface); font: inherit; text-align: left; cursor: pointer;
    }
    .season-toggle:hover { background: color-mix(in srgb, var(--mat-sys-on-surface) 6%, transparent); }
    .season-toggle:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; }
    .season-toggle mat-icon { flex: 0 0 auto; color: var(--mat-sys-on-surface-variant); }
    .season-text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; gap: 6px; }
    .season-line { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 10px; }
    .season-name { font: var(--mat-sys-title-small); }
    .season-rating, .season-rate { flex: 0 0 auto; white-space: nowrap; }
    .rating-value { font: var(--mat-sys-title-medium); font-weight: 700; }
    .episodes { margin: 0; padding: 0 0 8px; list-style: none; }
    .episode { display: flex; min-height: 52px; align-items: center; gap: 4px; padding: 0 8px 0 8px; }
    .episode.is-next { background: color-mix(in srgb, var(--mat-sys-primary) 10%, transparent); }
    .check { flex: 0 0 auto; color: var(--mat-sys-on-surface-variant); }
    .check.is-on { color: var(--mat-sys-primary); }
    .ep-text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; }
    .ep-title { overflow: hidden; font: var(--mat-sys-body-medium); text-overflow: ellipsis; white-space: nowrap; }
    .episode.is-next .ep-title { font-weight: 600; }
    .ep-sub { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .up-to { flex: 0 0 auto; color: var(--mat-sys-primary); }
    .inline-icon { width: 16px; height: 16px; vertical-align: -3px; }
    .who .lo-row-main { padding-right: 8px; }
    .who .lo-lead-icon.is-seen { color: var(--mat-sys-primary); }
    .viewing { width: 100%; border: 0; background: transparent; color: inherit; font: inherit; text-align: left; cursor: pointer; }
    .viewing:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; }
    .text { white-space: pre-line; }
    .rating { flex: 0 0 auto; font: var(--mat-sys-title-large); font-weight: 700; }
    .rating .lo-muted { font: var(--mat-sys-label-medium); }
    .notes { margin: 0; white-space: pre-line; }
    .summary { margin: 0; white-space: pre-line; line-height: 1.5; }
    .public { display: flex; flex-direction: column; gap: 4px; }
    .public-head { display: flex; align-items: center; justify-content: space-between; gap: 4px; font: var(--mat-sys-label-large); }
    .public-edit { color: var(--mat-sys-on-surface-variant); }
    .badges { display: flex; flex-wrap: wrap; gap: 6px; }
    .badge {
      display: inline-flex; flex-direction: column; min-width: 64px; padding: 6px 10px; border: 1px solid var(--mat-sys-outline-variant);
      border-radius: 12px; background: var(--mat-sys-surface-container); color: var(--mat-sys-on-surface); text-decoration: none;
    }
    a.badge:hover { background: var(--mat-sys-surface-container-high); }
    a.badge:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .badge-site { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-small); }
    .badge-value { font: var(--mat-sys-title-medium); font-weight: 700; }
    @media (max-width: 600px) {
      .side { flex: 1 1 100%; flex-direction: row; }
      .poster { width: 112px; }
      .title { font: var(--mat-sys-title-large); }
      .season-toggle { padding-left: 12px; }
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
  private readonly today = parisToday()
  readonly title = signal<ScreenTitleDto | null>(null)
  readonly error = signal('')
  readonly busy = signal(false)
  /** The episode whose tick waits for the API. */
  readonly pending = signal<string | null>(null)
  /** Open seasons: the one of the next episode (or the only one) when the page loads, then as the user folds them. */
  private readonly opened = signal<Record<number, boolean>>({})
  readonly state = computed(() => STATES[this.title()?.state ?? 'towatch'])
  readonly kind = computed(() => KINDS[this.title()?.kind ?? 'film'])
  readonly info = computed(() => { const t = this.title(); return t ? infoLine(t) : '' })
  readonly seasonsText = computed(() => { const t = this.title(); return t ? seasonsLabel(t) : '' })
  readonly detail = computed(() => { const t = this.title(); return t ? stateDetail(t) : '' })
  readonly production = computed(() => { const p = this.title()?.production; return p ? PRODUCTIONS[p] : null })
  readonly current = computed(() => this.title()?.viewings.find(v => v.outcome === 'watching') ?? null)
  readonly badges = computed(() => { const t = this.title(); return t ? publicRatingBadges(t.publicRatings, t.kind) : [] })
  readonly ratingsStatus = computed(() => { const t = this.title(); return t ? publicRatingsStatus(t.publicRatings) : '' })
  readonly tickable = computed(() => { const t = this.title(); return !!t && canTick(t) })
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
  readonly canRate = computed(() => (this.title()?.viewings.length ?? 0) > 0)
  readonly progress = computed(() => {
    const t = this.title()
    if (!t || t.kind !== 'series' || !(t.state === 'watching' || t.state === 'uptodate') || !t.episodesTotal) return null
    return Math.round(t.episodesSeen * 100 / t.episodesTotal)
  })
  readonly readOnlyHint = computed(() => {
    const t = this.title()
    if (!t || t.kind !== 'series' || !t.seasons.length) return ''
    switch (t.state) {
      case 'suggested': return 'Accepte la suggestion pour suivre les épisodes.'
      case 'watched': return 'Coches du dernier visionnage. « Revoir » repart de zéro et garde cet historique.'
      case 'abandoned': return 'Coches du visionnage abandonné. « Reprendre » les garde.'
      default: return ''
    }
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
    const notWanted = dialog('Pas pour moi', 'do_not_disturb_on', 'notwanted')
    const unwant = call('Remettre à voir', 'bookmark_add', () => this.api.clearNotWanted(t.id), 'Remis dans « À voir »')
    if (t.kind === 'film') {
      switch (t.state) {
        case 'suggested': return [accept, refuse]
        case 'towatch': return [dialog('Vu', 'check', 'finish', true), dialog('Abandonné en route', 'pause', 'abandon'), notWanted]
        case 'notwanted': return [unwant, dialog('Vu', 'check', 'finish')]
        case 'abandoned': return [dialog('Vu en entier', 'check', 'finish', true)]
        default: return [dialog('Revu', 'replay', 'finish', true)]
      }
    }
    const next = t.nextEpisode
    const tickNext: Action[] = next ? [{ label: `${episodeCode(next)} vu`, icon: 'check', main: true, run: () => void this.toggleTick(next) }] : []
    switch (t.state) {
      case 'suggested': return [accept, refuse]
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
      this.opened.set({})
      void this.load()
    })
  }

  back(): void {
    if (globalThis.history?.length > 1) this.location.back()
    else void this.router.navigate(['/screen'])
  }

  isOpen(season: ScreenSeasonDto): boolean { return this.opened()[season.number] ?? false }
  toggle(season: ScreenSeasonDto): void { this.opened.update(o => ({ ...o, [season.number]: !this.isOpen(season) })) }
  percent(season: ScreenSeasonDto): number { return season.episodeCount ? Math.round(season.seen * 100 / season.episodeCount) : 0 }
  isNext(episode: ScreenEpisodeDto): boolean { return this.tickable() && this.title()?.nextEpisode?.id === episode.id }
  epTitle(episode: ScreenEpisodeDto): string { return episode.title ? `${episode.number}. ${episode.title}` : `Épisode ${episode.number}` }
  epSub(episode: ScreenEpisodeDto): string {
    if (episode.seen) return episode.watchedOn ? `Vu le ${shortDate(episode.watchedOn, this.today)}` : 'Vu'
    if (this.isNext(episode)) return 'Épisode suivant'
    return episode.airedOn ? `Diffusé le ${shortDate(episode.airedOn, this.today)}` : ''
  }
  upTo(episode: ScreenEpisodeDto): number { const t = this.title(); return t ? upToCount(t, episode) : 0 }

  /** Ticks or unticks at once (optimistic); only this episode waits for the API. */
  async toggleTick(episode: ScreenEpisodeDto): Promise<void> {
    const t = this.title()
    if (!t || this.pending()) return
    const seen = !episode.seen
    this.pending.set(episode.id)
    this.title.set(withTick(t, episode.id, seen, this.today))
    try {
      const updated = await firstValueFrom(seen ? this.api.tick(t.id, episode.id) : this.api.untick(t.id, episode.id))
      this.title.set(updated)
      if (seen && !t.viewings.some(v => v.outcome === 'watching')) this.snack.open('Visionnage commencé', undefined, { duration: 4000 })
      else if (seen && updated.state === 'uptodate') this.snack.open('À jour : tous les épisodes connus sont vus', undefined, { duration: 4000 })
      if (seen && updated.state === 'watching' && !updated.nextEpisode && updated.production !== 'running') await this.openViewing('finish', undefined, true)
    } catch (error) {
      this.title.set(t)
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.pending.set(null)
    }
  }

  async tickUpTo(episode: ScreenEpisodeDto): Promise<void> {
    const t = this.title()
    if (!t || this.pending()) return
    this.pending.set(episode.id)
    try {
      const updated = await firstValueFrom(this.api.tick(t.id, episode.id, true))
      this.title.set(updated)
      this.snack.open(`${updated.episodesSeen - t.episodesSeen} épisodes cochés`, undefined, { duration: 4000 })
      if (updated.state === 'watching' && !updated.nextEpisode && updated.production !== 'running') await this.openViewing('finish', undefined, true)
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.pending.set(null)
    }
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

  rate(season: ScreenSeasonDto): void {
    void this.openViewing('rate', undefined, false, season.number)
  }

  async edit(title: ScreenTitleDto): Promise<void> {
    const result = await firstValueFrom(openEditor<TitleDialogComponent, TitleDialogData, TitleDialogResult>(this.dialog, TitleDialogComponent, { title }).afterClosed())
    if (!result) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    if (result.title) this.title.set(result.title)
    else await this.router.navigate(['/screen'])
  }

  async openRatings(title: ScreenTitleDto): Promise<void> {
    const result = await firstValueFrom(openEditor<RatingsDialogComponent, RatingsDialogData, RatingsDialogResult>(this.dialog, RatingsDialogComponent,
      { title }).afterClosed())
    if (!result) return
    this.title.set(result.title)
    this.snack.open(result.message, undefined, { duration: 4000 })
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
      if (added) this.opened.update(o => ({ ...o, [added]: true }))
    }
    this.snack.open(result.message, undefined, { duration: 4000 })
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
      const title = await firstValueFrom(this.api.title(this.id))
      this.title.set(title)
      const first = title.nextEpisode?.season ?? (title.seasons.length === 1 ? title.seasons[0]!.number : null)
      this.opened.set(first === null ? {} : { [first]: true })
      this.error.set('')
    }
    catch (error) { this.error.set(apiErrorMessage(error)) }
  }
}
