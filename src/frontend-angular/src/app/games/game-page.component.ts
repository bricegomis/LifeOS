import { Location } from '@angular/common'
import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core'
import { takeUntilDestroyed } from '@angular/core/rxjs-interop'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { RatingStarsComponent } from '@/app/shared/ui/rating-stars.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { BggDialogComponent, type BggDialogData, type BggDialogResult } from './bgg-dialog.component'
import { GameBoxComponent } from './game-box.component'
import { GameDialogComponent, type GameDialogData, type GameDialogResult } from './game-dialog.component'
import { GameStateDialogComponent, type GameStateDialogData, type GameStateDialogResult } from './game-state-dialog.component'
import { GamesApiService } from './games-api.service'
import type { BoardGameDto, GameRatingDto } from './games.models'
import { ageLabel, bggSummary, durationLabel, playersLabel, ratingLabel, stateDetail, STATES, withRating } from './games-rules'
import { RatingDialogComponent, type RatingDialogData, type RatingDialogResult } from './rating-dialog.component'

interface Action { label: string, icon: string, main: boolean, pressed?: boolean, run: () => void }

/**
 * One board game (ADR 0029): box, facts, categories and the BoardGameGeek pill; its state with the actions it allows;
 * its description; the household's ratings, a line per profile with ten stars (the same star again removes the rating; 0 and the comment in a
 * window); its extensions or its base game; notes. Changes go through windows.
 */
@Component({
  selector: 'app-game-page',
  standalone: true,
  imports: [GameBoxComponent, MatButtonModule, MatIconModule, RatingStarsComponent, RouterLink, SkeletonComponent],
  template: `
    <div class="lo-page game-page">
      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (game(); as g) {
        <header class="head">
          <button mat-icon-button class="lo-back-link" type="button" (click)="back()" aria-label="Retour"><mat-icon svgIcon="arrow_back" /></button>
          <h1 class="lo-bar-title head-title">{{ g.baseGameId ? 'Extension' : 'Jeu de société' }}</h1>
          <button mat-flat-button type="button" class="lo-desktop-only" (click)="edit(g)"><mat-icon svgIcon="edit" />Modifier</button>
          <button mat-icon-button type="button" class="lo-phone-only" (click)="edit(g)" aria-label="Modifier la fiche" title="Modifier la fiche">
            <mat-icon svgIcon="edit" /></button>
        </header>

        <div class="layout">
          <div class="side">
            <app-game-box class="box" [gameId]="g.id" [hasImage]="g.hasImage" [name]="g.name" [version]="g.updatedAt"
              [alt]="g.hasImage ? 'Boîte : ' + g.name : ''" [zoomable]="true" />
            <div class="facts">
              <h2 class="name lo-phone-only">{{ g.name }}</h2>
              @if (facts().length) {
                <ul class="fact-list">
                  @for (f of facts(); track f.icon) { <li><mat-icon [svgIcon]="f.icon" aria-hidden="true" /><span>{{ f.text }}</span></li> }
                </ul>
              }
              @if (g.categories.length) {
                <span class="lo-chips">@for (c of g.categories; track c) { <span class="lo-chip">{{ c }}</span> }</span>
              }
              <div class="bgg">
                @if (g.bgg.url) {
                  <a class="bgg-pill" [href]="g.bgg.url" target="_blank" rel="noopener" [attr.aria-label]="'BoardGameGeek : ' + bgg().value + ' sur 10, ' + bgg().detail + ' (ouvre le site)'">
                    <span class="bgg-value">{{ bgg().value }}</span>
                    <span class="bgg-text"><span class="bgg-site">BoardGameGeek</span><span class="bgg-detail">{{ bgg().detail }}</span></span>
                    <mat-icon svgIcon="open_in_new" aria-hidden="true" />
                  </a>
                } @else {
                  <span class="bgg-pill">
                    <span class="bgg-value">{{ bgg().value }}</span>
                    <span class="bgg-text"><span class="bgg-site">BoardGameGeek</span><span class="bgg-detail">{{ bgg().detail }}</span></span>
                  </span>
                }
                <button mat-icon-button type="button" class="bgg-edit" (click)="openBgg(g)"
                  aria-label="Mettre à jour la note BoardGameGeek ou corriger le jeu trouvé" title="Mettre à jour ou corriger"><mat-icon svgIcon="sync" /></button>
              </div>
            </div>
          </div>

          <div class="main">
            <div class="title-block lo-desktop-only">
              <h2 class="name">{{ g.name }}</h2>
            </div>
            @if (g.baseGameId) {
              <p class="base">Extension de <a [routerLink]="['/games/game', g.baseGameId]">{{ g.baseGameName }}</a></p>
            }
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

            <section class="lo-section" aria-labelledby="game-description">
              <h2 id="game-description">Description</h2>
              @if (g.description) { <p class="notes">{{ g.description }}</p> }
              @else { <p class="lo-help">Thème, but du jeu, déroulement d’une partie… <button mat-button type="button" (click)="edit(g)">Ajouter</button></p> }
            </section>

            <section class="lo-section" aria-labelledby="game-ratings">
              <div class="lo-section-head">
                <h2 id="game-ratings">Notes du foyer</h2>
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

            @if (!g.baseGameId) {
              <section class="lo-section" aria-labelledby="game-extensions">
                <div class="lo-section-head">
                  <h2 id="game-extensions">Extensions</h2>
                  <button mat-button type="button" (click)="addExtension(g)"><mat-icon svgIcon="add" />Ajouter une extension</button>
                </div>
                @if (g.extensions.length) {
                  <div class="lo-list">
                    @for (x of g.extensions; track x.id) {
                      <a class="lo-row lo-row-main ext" [routerLink]="['/games/game', x.id]">
                        <app-game-box width="44px" [showName]="false" [gameId]="x.id" [hasImage]="x.hasImage" [name]="x.name" />
                        <span class="lo-row-text">
                          <span class="lo-row-title">{{ x.name }}</span>
                          <span class="lo-row-sub">{{ x.mean !== null ? 'Moyenne ' + ratingLabel(x.mean) + '/10' : 'Pas encore noté' }}</span>
                        </span>
                        <span [class]="'lo-tag ' + stateOf(x.state).tag">{{ stateOf(x.state).label }}{{ x.veryWanted ? ' · très envie' : '' }}</span>
                      </a>
                    }
                  </div>
                } @else {
                  <p class="lo-help">Aucune extension.</p>
                }
              </section>
            }

            <section class="lo-section" aria-labelledby="game-notes">
              <h2 id="game-notes">Notes</h2>
              @if (g.notes) { <p class="notes">{{ g.notes }}</p> }
              @else { <p class="lo-help">Règles maison, pièces manquantes… <button mat-button type="button" (click)="edit(g)">Ajouter</button></p> }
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
    .side { display: flex; flex: 0 1 240px; min-width: 0; flex-direction: column; gap: 16px; }
    .main { display: flex; flex: 999 1 420px; min-width: 0; flex-direction: column; gap: 20px; }
    .box { width: 100%; }
    .facts { display: flex; min-width: 0; flex-direction: column; gap: 12px; }
    .name { margin: 0; font: var(--mat-sys-headline-small); }
    .base { margin: -12px 0 0; color: var(--mat-sys-on-surface-variant); }
    .base a { color: var(--mat-sys-primary); font-weight: 600; }
    .fact-list { display: flex; flex-direction: column; gap: 6px; margin: 0; padding: 0; list-style: none; }
    .fact-list li { display: flex; align-items: flex-start; gap: 8px; }
    .fact-list mat-icon { flex: 0 0 auto; width: 20px; height: 20px; color: var(--mat-sys-on-surface-variant); }
    .bgg { display: flex; align-items: center; gap: 4px; }
    .bgg-pill {
      display: inline-flex; min-width: 0; align-items: center; gap: 10px; padding: 6px 12px 6px 8px; border: 1px solid var(--mat-sys-outline-variant);
      border-radius: 12px; background: var(--mat-sys-surface-container); color: var(--mat-sys-on-surface); text-decoration: none;
    }
    a.bgg-pill:hover { background: var(--mat-sys-surface-container-high); }
    a.bgg-pill:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .bgg-pill mat-icon { flex: 0 0 auto; width: 18px; height: 18px; color: var(--mat-sys-on-surface-variant); }
    .bgg-value {
      display: inline-flex; min-width: 40px; height: 40px; align-items: center; justify-content: center; border-radius: 8px;
      background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); font: var(--mat-sys-title-medium); font-weight: 700;
    }
    .bgg-text { display: flex; min-width: 0; flex-direction: column; }
    .bgg-site { font: var(--mat-sys-label-large); }
    .bgg-detail { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .bgg-edit { color: var(--mat-sys-on-surface-variant); }
    .lo-tag mat-icon { width: 16px; height: 16px; margin-right: 4px; }
    .state { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
    .reason { display: flex; gap: 8px; margin: 0; padding: 12px; border-radius: 12px; background: var(--mat-sys-surface); }
    .reason mat-icon { flex: 0 0 auto; width: 20px; height: 20px; color: var(--mat-sys-primary); }
    .reason strong { font-weight: 600; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .actions button { white-space: nowrap; }
    .actions .is-pressed { background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .mean { display: inline-flex; flex-wrap: wrap; align-items: center; gap: 8px; color: var(--mat-sys-on-surface-variant); }
    .mean strong { color: var(--mat-sys-on-surface); font: var(--mat-sys-title-medium); font-weight: 700; }
    .loved { display: inline-flex; align-items: center; }
    .rate-row { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 12px; padding: 8px 12px 8px 16px; }
    .rate-row + .rate-row { border-top: 1px solid var(--mat-sys-outline-variant); }
    .rate-who { display: flex; min-width: 0; flex: 1 1 140px; flex-direction: column; align-items: flex-start; }
    .rate-name { font: var(--mat-sys-title-small); }
    .rate-comment { max-width: 100%; height: auto; min-height: 32px; margin-left: -12px; color: var(--mat-sys-on-surface-variant); text-align: left; }
    .comment-text { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; font-style: italic; white-space: normal; }
    .ext { color: inherit; text-decoration: none; }
    .ext:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; border-radius: 8px; }
    .notes { margin: 0; white-space: pre-line; }
    @media (max-width: 760px) {
      .side { flex: 1 1 100%; flex-direction: row; align-items: flex-start; }
      .box { width: 112px; }
      .name { font: var(--mat-sys-title-large); }
      .rate-row { padding-left: 12px; }
    }
  `],
})
export class GamePageComponent implements OnInit {
  private readonly api = inject(GamesApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly route = inject(ActivatedRoute)
  private readonly router = inject(Router)
  private readonly location = inject(Location)
  private readonly destroyRef = inject(DestroyRef)
  readonly game = signal<BoardGameDto | null>(null)
  readonly error = signal('')
  readonly busy = signal(false)
  /** The profile whose star waits for the API. */
  readonly pending = signal<string | null>(null)
  readonly state = computed(() => STATES[this.game()?.state ?? 'home'])
  readonly detail = computed(() => { const g = this.game(); return g ? stateDetail(g) : '' })
  readonly bgg = computed(() => { const g = this.game(); return g ? bggSummary(g.bgg) : { value: '–', detail: '' } })
  readonly facts = computed(() => {
    const g = this.game()
    if (!g) return []
    return [
      { icon: 'groups', text: playersLabel(g.minPlayers, g.maxPlayers) },
      { icon: 'schedule', text: durationLabel(g.minMinutes, g.maxMinutes) },
      { icon: 'child_care', text: ageLabel(g.minAge) },
      { icon: 'person', text: [g.authors, g.publisher, g.year].filter(Boolean).join(' · ') },
    ].filter(f => f.text)
  })
  readonly actions = computed<Action[]>(() => {
    const g = this.game()
    if (!g) return []
    switch (g.state) {
      case 'suggested': return [
        { label: 'Accepter', icon: 'bookmark_add', main: true, run: () => this.run(this.api.accept(g.id), `« ${g.name} » rangé dans les envies`) },
        { label: 'Pas envie', icon: 'do_not_disturb_on', main: false, run: () => this.openState(g, 'notwanted') },
      ]
      case 'wanted': return [
        { label: 'Je l’ai', icon: 'home', main: true, run: () => this.run(this.api.home(g.id), `« ${g.name} » est à la maison`) },
        { label: 'Très envie', icon: 'favorite', main: false, pressed: g.veryWanted,
          run: () => this.run(this.api.veryWanted(g.id, !g.veryWanted), g.veryWanted ? 'Plus en tête des envies' : 'En tête des envies') },
        { label: 'Pas envie', icon: 'do_not_disturb_on', main: false, run: () => this.openState(g, 'notwanted') },
      ]
      case 'home': return [
        { label: 'Plus à la maison', icon: 'logout', main: false, run: () => this.openState(g, 'gone') },
      ]
      case 'gone': return [
        { label: 'Remettre à la maison', icon: 'home', main: true, run: () => this.run(this.api.home(g.id), `« ${g.name} » est de retour à la maison`) },
      ]
      case 'notwanted': return [
        { label: 'Envie finalement', icon: 'bookmark_add', main: false, run: () => this.run(this.api.wanted(g.id), `« ${g.name} » rangé dans les envies`) },
      ]
    }
  })

  ngOnInit(): void {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      this.game.set(null)
      void this.load(params.get('id') ?? '')
    })
  }

  stateOf(state: BoardGameDto['state']) { return STATES[state] }
  ratingLabel(value: number | null): string { return ratingLabel(value) }

  back(): void {
    if (globalThis.history?.length > 1) this.location.back()
    else void this.router.navigate(['/games'])
  }

  /** One click on a star: shown at once, saved with the comment kept. */
  async rate(game: BoardGameDto, rating: GameRatingDto, value: number | null): Promise<void> {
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

  async openRating(game: BoardGameDto, rating: GameRatingDto): Promise<void> {
    const result = await firstValueFrom(openEditor<RatingDialogComponent, RatingDialogData, RatingDialogResult>(this.dialog, RatingDialogComponent,
      { game, rating }).afterClosed())
    this.apply(result)
  }

  async openBgg(game: BoardGameDto): Promise<void> {
    const result = await firstValueFrom(openEditor<BggDialogComponent, BggDialogData, BggDialogResult>(this.dialog, BggDialogComponent, { game }).afterClosed())
    this.apply(result)
  }

  async edit(game: BoardGameDto): Promise<void> {
    const result = await firstValueFrom(openEditor<GameDialogComponent, GameDialogData, GameDialogResult>(this.dialog, GameDialogComponent, { game }).afterClosed())
    if (!result) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    if (!result.game) { await this.router.navigate(game.baseGameId ? ['/games/game', game.baseGameId] : ['/games']); return }
    this.game.set(result.game)
  }

  async addExtension(game: BoardGameDto): Promise<void> {
    const result = await firstValueFrom(openEditor<GameDialogComponent, GameDialogData, GameDialogResult>(this.dialog, GameDialogComponent,
      { game: null, baseGame: { id: game.id, name: game.name }, state: game.state === 'home' ? 'home' : 'wanted' }).afterClosed())
    if (!result?.game) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    await this.load(game.id)
  }

  private async openState(game: BoardGameDto, mode: GameStateDialogData['mode']): Promise<void> {
    const result = await firstValueFrom(openEditor<GameStateDialogComponent, GameStateDialogData, GameStateDialogResult>(this.dialog,
      GameStateDialogComponent, { game, mode }).afterClosed())
    this.apply(result)
  }

  private apply(result: { game: BoardGameDto, message: string } | undefined): void {
    if (!result) return
    this.game.set(result.game)
    this.snack.open(result.message, undefined, { duration: 4000 })
  }

  private async run(request: Observable<BoardGameDto>, message: string): Promise<void> {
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
