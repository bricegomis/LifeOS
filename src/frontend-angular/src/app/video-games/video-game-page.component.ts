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
import { IgdbDialogComponent, type IgdbDialogData, type IgdbDialogResult } from './igdb-dialog.component'
import { VideoGameCoverComponent } from './video-game-cover.component'
import { VideoGameDialogComponent, type VideoGameDialogData, type VideoGameDialogResult } from './video-game-dialog.component'
import { VideoGameProgressDialogComponent, type VideoGameProgressDialogData, type VideoGameProgressDialogResult } from './video-game-progress-dialog.component'
import { VideoGameRatingDialogComponent, type VideoGameRatingDialogData, type VideoGameRatingDialogResult } from './video-game-rating-dialog.component'
import { VideoGameStateDialogComponent, type VideoGameStateDialogData, type VideoGameStateDialogResult } from './video-game-state-dialog.component'
import { VideoGamesApiService } from './video-games-api.service'
import type { VideoGameDto, VideoGameRatingDto } from './video-games.models'
import { dateLabel, hoursLabel, igdbSummary, modeLabel, platformLabel, playersLabel, ratingLabel, stateDetail, STATES, withRating } from './video-games-rules'

interface Action { label: string, icon: string, main: boolean, pressed?: boolean, run: () => void }

/**
 * One video game (ADR 0042): cover, facts, platforms, modes and genres; its state with the actions it allows; time played and
 * progress; the household's ratings, a line per profile with ten stars (the same star again removes the rating; 0 and the comment
 * in a window); description and notes. Changes go through windows.
 */
@Component({
  selector: 'app-video-game-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RatingStarsComponent, SkeletonComponent, VideoGameCoverComponent],
  template: `
    <div class="lo-page game-page">
      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (game(); as g) {
        <header class="head">
          <button mat-icon-button class="lo-back-link" type="button" (click)="back()" aria-label="Retour"><mat-icon svgIcon="arrow_back" /></button>
          <h1 class="lo-bar-title head-title">Jeu vidéo</h1>
          <button mat-flat-button type="button" class="lo-desktop-only" (click)="edit(g)"><mat-icon svgIcon="edit" />Modifier</button>
          <button mat-icon-button type="button" class="lo-phone-only" (click)="edit(g)" aria-label="Modifier la fiche" title="Modifier la fiche">
            <mat-icon svgIcon="edit" /></button>
        </header>

        <div class="layout">
          <div class="side">
            <app-video-game-cover class="cover" [gameId]="g.id" [hasImage]="g.hasImage" [name]="g.title" [version]="g.updatedAt"
              [alt]="g.hasImage ? 'Jaquette : ' + g.title : ''" [zoomable]="true" />
            <div class="facts">
              <h2 class="name lo-phone-only">{{ g.title }}</h2>
              @if (facts().length) {
                <ul class="fact-list">
                  @for (f of facts(); track f.icon) { <li><mat-icon [svgIcon]="f.icon" aria-hidden="true" /><span>{{ f.text }}</span></li> }
                </ul>
              }
              @if (g.genres.length) {
                <span class="lo-chips">@for (c of g.genres; track c) { <span class="lo-chip">{{ c }}</span> }</span>
              }
              <div class="igdb">
                @if (g.igdb.url) {
                  <a class="igdb-pill" [href]="g.igdb.url" target="_blank" rel="noopener" [attr.aria-label]="'IGDB : ' + igdb().value + ' sur 100, ' + igdb().detail + ' (ouvre le site)'">
                    <span class="igdb-value">{{ igdb().value }}</span>
                    <span class="igdb-text"><span class="igdb-site">IGDB</span><span class="igdb-detail">{{ igdb().detail }}</span></span>
                    <mat-icon svgIcon="open_in_new" aria-hidden="true" />
                  </a>
                } @else {
                  <span class="igdb-pill">
                    <span class="igdb-value">{{ igdb().value }}</span>
                    <span class="igdb-text"><span class="igdb-site">IGDB</span><span class="igdb-detail">{{ igdb().detail }}</span></span>
                  </span>
                }
                <button mat-icon-button type="button" class="igdb-edit" (click)="openIgdb(g)"
                  aria-label="Mettre à jour les données IGDB ou corriger le jeu trouvé" title="Mettre à jour ou corriger"><mat-icon svgIcon="sync" /></button>
              </div>
            </div>
          </div>

          <div class="main">
            <div class="title-block lo-desktop-only"><h2 class="name">{{ g.title }}</h2></div>
            <section class="lo-panel" aria-label="État">
              <div class="state">
                <span [class]="'lo-tag ' + state().tag"><mat-icon [svgIcon]="state().icon" />{{ state().label }}</span>
                @if (detail()) { <span class="lo-muted">{{ detail() }}</span> }
              </div>
              @if (g.suggestionReason) {
                <p class="reason"><mat-icon svgIcon="smart_toy" />
                  <span><strong>{{ g.state === 'suggested' ? 'Pourquoi Claude le propose' : 'Proposé par Claude' }} :</strong> {{ g.suggestionReason }}</span></p>
              }
              @if (actions().length) {
                <div class="actions">
                  @for (a of actions(); track a.label) {
                    @if (a.main) {
                      <button mat-flat-button type="button" [disabled]="busy()" (click)="a.run()"><mat-icon [svgIcon]="a.icon" />{{ a.label }}</button>
                    } @else {
                      <button mat-stroked-button type="button" [disabled]="busy()" [attr.aria-pressed]="a.pressed ?? null" [class.is-pressed]="a.pressed"
                        (click)="a.run()"><mat-icon [svgIcon]="a.icon" />{{ a.label }}</button>
                    }
                  }
                </div>
              }
            </section>

            @if (owned()) {
              <section class="lo-section" aria-labelledby="vg-progress">
                <div class="lo-section-head">
                  <h2 id="vg-progress">Temps de jeu</h2>
                  <button mat-button type="button" (click)="openProgress(g)"><mat-icon svgIcon="edit" />Mettre à jour</button>
                </div>
                <div class="stats">
                  <span class="stat"><strong>{{ hours() }}</strong><span class="lo-muted">jouées</span></span>
                  <span class="stat"><strong>{{ g.progress === null ? '–' : g.progress + ' %' }}</strong><span class="lo-muted">terminé</span></span>
                  <span class="stat"><strong>{{ g.lastPlayedOn ? date(g.lastPlayedOn) : '–' }}</strong><span class="lo-muted">dernière partie</span></span>
                </div>
                @if (g.progress !== null) {
                  <span class="meter" role="progressbar" aria-label="Avancement" aria-valuemin="0" aria-valuemax="100" [attr.aria-valuenow]="g.progress">
                    <span class="meter-fill" [style.width.%]="g.progress"></span></span>
                }
                @if (g.finishedOn.length) {
                  <p class="lo-help">Terminé {{ g.finishedOn.length > 1 ? g.finishedOn.length + ' fois : ' : 'le ' }}{{ finished() }}.</p>
                }
              </section>
            }

            <section class="lo-section" aria-labelledby="vg-ratings">
              <div class="lo-section-head">
                <h2 id="vg-ratings">Notes du foyer</h2>
                @if (g.mean !== null) {
                  <span class="mean">Moyenne <strong>{{ ratingLabel(g.mean) }}</strong>/10
                    @if (g.lovedByAll) { <span class="lo-tag is-ok loved"><mat-icon svgIcon="favorite" />Aimé de tous</span> }</span>
                }
              </div>
              @if (g.state === 'suggested') {
                <p class="lo-help">Accepte la suggestion pour noter le jeu.</p>
              } @else {
                <div class="lo-list">
                  @for (r of g.ratings; track r.memberProfileId) {
                    <div class="rate-row">
                      <span class="rate-who">
                        <span class="rate-name">{{ r.profileName }}</span>
                        @if (r.comment) {
                          <button mat-button type="button" class="rate-comment" (click)="openRating(g, r)"
                            [attr.aria-label]="'Commentaire de ' + r.profileName + ' : ' + r.comment + '. Modifier'">
                            <span class="comment-text">« {{ r.comment }} »</span></button>
                        } @else {
                          <button mat-button type="button" class="rate-comment" (click)="openRating(g, r)"
                            [attr.aria-label]="'Commentaire et note de ' + r.profileName">
                            <mat-icon svgIcon="rate_review" />{{ r.rating === 0 ? 'Noté 0 · commenter' : 'Commenter, noter 0' }}</button>
                        }
                      </span>
                      <app-rating-stars [value]="r.rating" [disabled]="pending() === r.memberProfileId" (rate)="rate(g, r, $event)" />
                    </div>
                  }
                </div>
              }
            </section>

            <section class="lo-section" aria-labelledby="vg-description">
              <h2 id="vg-description">Description</h2>
              @if (g.description) { <p class="notes">{{ g.description }}</p> }
              @else { <p class="lo-help">Univers, principe du jeu… <button mat-button type="button" (click)="edit(g)">Ajouter</button></p> }
            </section>

            <section class="lo-section" aria-labelledby="vg-notes">
              <h2 id="vg-notes">Notes</h2>
              @if (g.notes) { <p class="notes">{{ g.notes }}</p> }
              @else { <p class="lo-help">Où vous en êtes, astuces, DLC… <button mat-button type="button" (click)="edit(g)">Ajouter</button></p> }
            </section>
          </div>
        </div>
      } @else if (!error()) {
        <app-skeleton variant="page" />
      }
    </div>
  `,
  styles: [`
    .game-page { max-width: 1040px; }
    .head { display: flex; align-items: center; gap: 8px; }
    .head-title { flex: 1 1 auto; margin: 0; }
    .layout { display: flex; flex-wrap: wrap; align-items: flex-start; gap: 24px; }
    .side { display: flex; flex: 0 1 220px; min-width: 0; flex-direction: column; gap: 16px; }
    .main { display: flex; flex: 999 1 420px; min-width: 0; flex-direction: column; gap: 20px; }
    .cover { width: 100%; }
    .facts { display: flex; min-width: 0; flex-direction: column; gap: 12px; }
    .name { margin: 0; font: var(--mat-sys-headline-small); }
    .fact-list { display: flex; flex-direction: column; gap: 6px; margin: 0; padding: 0; list-style: none; }
    .fact-list li { display: flex; align-items: flex-start; gap: 8px; }
    .fact-list mat-icon { flex: 0 0 auto; width: 20px; height: 20px; color: var(--mat-sys-on-surface-variant); }
    .igdb { display: flex; align-items: center; gap: 4px; }
    .igdb-pill {
      display: inline-flex; min-width: 0; align-items: center; gap: 10px; padding: 6px 12px 6px 8px; border: 1px solid var(--mat-sys-outline-variant);
      border-radius: 12px; background: var(--mat-sys-surface-container); color: var(--mat-sys-on-surface); text-decoration: none;
    }
    a.igdb-pill:hover { background: var(--mat-sys-surface-container-high); }
    a.igdb-pill:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .igdb-pill mat-icon { flex: 0 0 auto; width: 18px; height: 18px; color: var(--mat-sys-on-surface-variant); }
    .igdb-value {
      display: inline-flex; min-width: 40px; height: 40px; align-items: center; justify-content: center; border-radius: 8px;
      background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); font: var(--mat-sys-title-medium); font-weight: 700;
    }
    .igdb-text { display: flex; min-width: 0; flex-direction: column; }
    .igdb-site { font: var(--mat-sys-label-large); }
    .igdb-detail { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .igdb-edit { color: var(--mat-sys-on-surface-variant); }
    .lo-tag mat-icon { width: 16px; height: 16px; margin-right: 4px; }
    .state { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
    .reason { display: flex; gap: 8px; margin: 0; padding: 12px; border-radius: 12px; background: var(--mat-sys-surface); }
    .reason mat-icon { flex: 0 0 auto; width: 20px; height: 20px; color: var(--mat-sys-primary); }
    .reason strong { font-weight: 600; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .actions button { white-space: nowrap; }
    .actions .is-pressed { background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .stats { display: flex; flex-wrap: wrap; gap: 12px 32px; }
    .stat { display: flex; flex-direction: column; }
    .stat strong { font: var(--mat-sys-title-large); font-weight: 700; }
    .meter { display: block; height: 8px; overflow: hidden; border-radius: 4px; background: var(--mat-sys-surface-container-highest); }
    .meter-fill { display: block; height: 100%; background: var(--mat-sys-primary); }
    .mean { display: inline-flex; flex-wrap: wrap; align-items: center; gap: 8px; color: var(--mat-sys-on-surface-variant); }
    .mean strong { color: var(--mat-sys-on-surface); font: var(--mat-sys-title-medium); font-weight: 700; }
    .loved { display: inline-flex; align-items: center; }
    .rate-row { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 12px; padding: 8px 12px 8px 16px; }
    .rate-row + .rate-row { border-top: 1px solid var(--mat-sys-outline-variant); }
    .rate-who { display: flex; min-width: 0; flex: 1 1 140px; flex-direction: column; align-items: flex-start; }
    .rate-name { font: var(--mat-sys-title-small); }
    .rate-comment { max-width: 100%; height: auto; min-height: 32px; margin-left: -12px; color: var(--mat-sys-on-surface-variant); text-align: left; }
    .comment-text { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; font-style: italic; white-space: normal; }
    .notes { margin: 0; white-space: pre-line; }
    @media (max-width: 760px) {
      .side { flex: 1 1 100%; flex-direction: row; align-items: flex-start; }
      .cover { width: 96px; }
      .name { font: var(--mat-sys-title-large); }
      .rate-row { padding-left: 12px; }
    }
  `],
})
export class VideoGamePageComponent implements OnInit {
  private readonly api = inject(VideoGamesApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly route = inject(ActivatedRoute)
  private readonly router = inject(Router)
  private readonly location = inject(Location)
  private readonly destroyRef = inject(DestroyRef)
  readonly game = signal<VideoGameDto | null>(null)
  readonly error = signal('')
  readonly busy = signal(false)
  /** The profile whose star waits for the API. */
  readonly pending = signal<string | null>(null)
  readonly state = computed(() => STATES[this.game()?.state ?? 'toplay'])
  readonly detail = computed(() => { const g = this.game(); return g ? stateDetail(g) : '' })
  readonly igdb = computed(() => { const g = this.game(); return g ? igdbSummary(g.igdb) : { value: '–', detail: '' } })
  readonly owned = computed(() => ['toplay', 'playing', 'done', 'dropped'].includes(this.game()?.state ?? ''))
  readonly hours = computed(() => hoursLabel(this.game()?.hoursPlayed ?? null) || '–')
  readonly finished = computed(() => (this.game()?.finishedOn ?? []).map(dateLabel).join(', '))
  readonly facts = computed(() => {
    const g = this.game()
    if (!g) return []
    return [
      { icon: 'sports_esports', text: g.platforms.map(platformLabel).join(', ') },
      { icon: 'groups', text: [g.modes.map(modeLabel).join(', '), playersLabel(g.minPlayers, g.maxPlayers)].filter(Boolean).join(' · ') },
      { icon: 'child_care', text: g.pegi === null ? '' : `PEGI ${g.pegi}` },
      { icon: 'person', text: [g.developer, g.publisher, g.year].filter(Boolean).join(' · ') },
    ].filter(f => f.text)
  })
  readonly actions = computed<Action[]>(() => {
    const g = this.game()
    if (!g) return []
    const finish: Action = { label: 'Terminé', icon: 'check_circle', main: false, run: () => this.run(this.api.finish(g.id), `« ${g.title} » terminé`) }
    switch (g.state) {
      case 'suggested': return [
        { label: 'Accepter', icon: 'bookmark_add', main: true, run: () => this.run(this.api.accept(g.id), `« ${g.title} » rangé dans les envies`) },
        { label: 'Pas envie', icon: 'do_not_disturb_on', main: false, run: () => this.openState(g, 'notwanted') },
      ]
      case 'wanted': return [
        { label: 'Je l’ai', icon: 'sports_esports', main: true, run: () => this.run(this.api.toPlay(g.id), `« ${g.title} » est à jouer`) },
        { label: 'Très envie', icon: 'favorite', main: false, pressed: g.veryWanted,
          run: () => this.run(this.api.veryWanted(g.id, !g.veryWanted), g.veryWanted ? 'Plus en tête des envies' : 'En tête des envies') },
        { label: 'Pas envie', icon: 'do_not_disturb_on', main: false, run: () => this.openState(g, 'notwanted') },
      ]
      case 'toplay': return [
        { label: 'Commencer', icon: 'play_arrow', main: true, run: () => this.run(this.api.start(g.id), `« ${g.title} » commencé`) }, finish,
      ]
      case 'playing': return [
        finish, { label: 'Abandonner', icon: 'pause_circle', main: false, run: () => this.openState(g, 'dropped') },
      ]
      case 'done': return [
        { label: 'Rejouer', icon: 'replay', main: false, run: () => this.run(this.api.start(g.id), `« ${g.title} » rejoué depuis le début`) },
      ]
      case 'dropped': return [
        { label: 'Reprendre', icon: 'play_arrow', main: true, run: () => this.run(this.api.start(g.id), `« ${g.title} » repris`) }, finish,
        { label: 'Remettre à jouer', icon: 'sports_esports', main: false, run: () => this.run(this.api.toPlay(g.id), `« ${g.title} » est à jouer`) },
      ]
      case 'notwanted': return [
        { label: 'Envie finalement', icon: 'bookmark_add', main: false, run: () => this.run(this.api.wanted(g.id), `« ${g.title} » rangé dans les envies`) },
      ]
    }
  })

  ngOnInit(): void {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      this.game.set(null)
      void this.load(params.get('id') ?? '')
    })
  }

  ratingLabel(value: number | null): string { return ratingLabel(value) }
  date(iso: string): string { return dateLabel(iso) }

  back(): void {
    if (globalThis.history?.length > 1) this.location.back()
    else void this.router.navigate(['/video-games'])
  }

  /** One click on a star: shown at once, saved with the comment kept. */
  async rate(game: VideoGameDto, rating: VideoGameRatingDto, value: number | null): Promise<void> {
    if (this.pending()) return
    this.pending.set(rating.memberProfileId)
    this.game.set(withRating(game, rating.memberProfileId, value))
    try {
      this.game.set(await firstValueFrom(this.api.rate(game.id, rating.memberProfileId, value, rating.comment)))
    } catch (error) {
      this.game.set(game)
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.pending.set(null)
    }
  }

  async openRating(game: VideoGameDto, rating: VideoGameRatingDto): Promise<void> {
    this.apply(await firstValueFrom(openEditor<VideoGameRatingDialogComponent, VideoGameRatingDialogData, VideoGameRatingDialogResult>(this.dialog,
      VideoGameRatingDialogComponent, { game, rating }).afterClosed()))
  }

  async openIgdb(game: VideoGameDto): Promise<void> {
    this.apply(await firstValueFrom(openEditor<IgdbDialogComponent, IgdbDialogData, IgdbDialogResult>(this.dialog,
      IgdbDialogComponent, { game }).afterClosed()))
  }

  async openProgress(game: VideoGameDto): Promise<void> {
    this.apply(await firstValueFrom(openEditor<VideoGameProgressDialogComponent, VideoGameProgressDialogData, VideoGameProgressDialogResult>(this.dialog,
      VideoGameProgressDialogComponent, { game }).afterClosed()))
  }

  async edit(game: VideoGameDto): Promise<void> {
    const result = await firstValueFrom(openEditor<VideoGameDialogComponent, VideoGameDialogData, VideoGameDialogResult>(this.dialog,
      VideoGameDialogComponent, { game }).afterClosed())
    if (!result) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    if (!result.game) { await this.router.navigate(['/video-games']); return }
    this.game.set(result.game)
  }

  private async openState(game: VideoGameDto, mode: VideoGameStateDialogData['mode']): Promise<void> {
    this.apply(await firstValueFrom(openEditor<VideoGameStateDialogComponent, VideoGameStateDialogData, VideoGameStateDialogResult>(this.dialog,
      VideoGameStateDialogComponent, { game, mode }).afterClosed()))
  }

  private apply(result: { game: VideoGameDto, message: string } | undefined): void {
    if (!result) return
    this.game.set(result.game)
    this.snack.open(result.message, undefined, { duration: 4000 })
  }

  private async run(request: Observable<VideoGameDto>, message: string): Promise<void> {
    if (this.busy()) return
    this.busy.set(true)
    try {
      this.game.set(await firstValueFrom(request))
      this.snack.open(message, undefined, { duration: 4000 })
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.busy.set(false)
    }
  }

  private async load(id: string): Promise<void> {
    try { this.game.set(await firstValueFrom(this.api.game(id))); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
  }
}
