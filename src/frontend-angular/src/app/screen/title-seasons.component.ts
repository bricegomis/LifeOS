import { Component, computed, inject, linkedSignal, model, output, signal, untracked } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { parisToday } from '@/app/core/paris-day'
import { ScreenApiService } from './screen-api.service'
import type { ScreenEpisodeDto, ScreenSeasonDto, ScreenTitleDto } from './screen.models'
import { canTick, shortDate, upToCount, withTick } from './screen-rules'
import { plural } from '@/app/shared/plural'

/**
 * The seasons of a series (ADR 0025): foldable, with their episodes to tick at once (« Vu jusqu'ici » ticks the ones
 * before) and their rating. The windows (add a season, rate one, finish the viewing) belong to the page.
 */
@Component({
  selector: 'app-title-seasons',
  standalone: true,
  imports: [MatButtonModule, MatIconModule],
  template: `
    <section class="lo-section" aria-labelledby="title-seasons">
      <div class="lo-section-head">
        <h2 id="title-seasons">Saisons</h2>
        <button mat-button type="button" class="head-add" (click)="add.emit()"><mat-icon svgIcon="add" />Ajouter une saison</button>
      </div>
      @if (readOnlyHint(); as hint) { <p class="lo-help hint">{{ hint }}</p> }
      @if (title().seasons.length) {
        <div class="lo-list seasons">
          @for (s of title().seasons; track s.number) {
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
                  <button mat-button type="button" class="season-rating" [disabled]="!canRate()" (click)="rate.emit(s.number)"
                    [attr.aria-label]="'Saison ' + s.number + ' notée ' + s.rating + ' sur 10, changer la note'">
                    <span class="rating-value">{{ s.rating }}</span><span class="lo-muted">/10</span></button>
                } @else if (canRate()) {
                  <button mat-button type="button" class="season-rate" (click)="rate.emit(s.number)" [attr.aria-label]="'Noter la saison ' + s.number">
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
  `,
  styles: [`
    :host { display: block; }
    .head-add { margin-left: auto; }
    .mini-bar { display: block; overflow: hidden; height: 4px; border-radius: 4px; background: var(--mat-sys-surface-container-highest); }
    .mini-bar span { display: block; height: 100%; background: var(--mat-sys-primary); }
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
    @media (max-width: 600px) { .season-toggle { padding-left: 12px; } }
  `],
})
export class TitleSeasonsComponent {
  private readonly api = inject(ScreenApiService)
  private readonly snack = inject(MatSnackBar)
  private readonly today = parisToday()
  readonly title = model.required<ScreenTitleDto>()
  readonly add = output()
  /** The number of the season to rate. */
  readonly rate = output<number>()
  /** The last episode of a series that is over was just ticked: the viewing may be finished. */
  readonly lastSeen = output()
  /** The episode whose tick waits for the API. */
  readonly pending = signal<string | null>(null)
  /** Open seasons: the one of the next episode (or the only one) when the title loads, then as the user folds them. */
  private readonly opened = linkedSignal<string, Record<number, boolean>>({
    source: () => this.title().id,
    computation: () => {
      const { nextEpisode, seasons } = untracked(this.title)
      const first = nextEpisode?.season ?? (seasons.length === 1 ? seasons[0]!.number : null)
      return first === null ? {} : { [first]: true }
    },
  })
  readonly tickable = computed(() => canTick(this.title()))
  readonly canRate = computed(() => this.title().viewings.length > 0)
  readonly readOnlyHint = computed(() => {
    const t = this.title()
    if (!t.seasons.length) return ''
    switch (t.state) {
      case 'suggested': return 'Accepte la suggestion pour suivre les épisodes.'
      case 'watched': return 'Coches du dernier visionnage. « Revoir » repart de zéro et garde cet historique.'
      case 'abandoned': return 'Coches du visionnage abandonné. « Reprendre » les garde.'
      default: return ''
    }
  })

  open(season: number): void { this.opened.update(o => ({ ...o, [season]: true })) }
  isOpen(season: ScreenSeasonDto): boolean { return this.opened()[season.number] ?? false }
  toggle(season: ScreenSeasonDto): void { this.opened.update(o => ({ ...o, [season.number]: !this.isOpen(season) })) }
  percent(season: ScreenSeasonDto): number { return season.episodeCount ? Math.round(season.seen * 100 / season.episodeCount) : 0 }
  isNext(episode: ScreenEpisodeDto): boolean { return this.tickable() && this.title().nextEpisode?.id === episode.id }
  epTitle(episode: ScreenEpisodeDto): string { return episode.title ? `${episode.number}. ${episode.title}` : `Épisode ${episode.number}` }
  epSub(episode: ScreenEpisodeDto): string {
    if (episode.seen) return episode.watchedOn ? `Vu le ${shortDate(episode.watchedOn, this.today)}` : 'Vu'
    if (this.isNext(episode)) return 'Épisode suivant'
    return episode.airedOn ? `Diffusé le ${shortDate(episode.airedOn, this.today)}` : ''
  }
  upTo(episode: ScreenEpisodeDto): number { return upToCount(this.title(), episode) }

  /** Ticks or unticks at once (optimistic); only this episode waits for the API. */
  async toggleTick(episode: ScreenEpisodeDto): Promise<void> {
    const t = this.title()
    if (this.pending()) return
    const seen = !episode.seen
    this.pending.set(episode.id)
    this.title.set(withTick(t, episode.id, seen, this.today))
    try {
      const updated = await firstValueFrom(seen ? this.api.tick(t.id, episode.id) : this.api.untick(t.id, episode.id))
      this.title.set(updated)
      if (seen && !t.viewings.some(v => v.outcome === 'watching')) this.snack.open('Visionnage commencé', undefined, { duration: 4000 })
      else if (seen && updated.state === 'uptodate') this.snack.open('À jour : tous les épisodes connus sont vus', undefined, { duration: 4000 })
      if (seen && updated.state === 'watching' && !updated.nextEpisode && updated.production !== 'running') this.lastSeen.emit()
    } catch (error) {
      this.title.set(t)
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.pending.set(null)
    }
  }

  async tickUpTo(episode: ScreenEpisodeDto): Promise<void> {
    const t = this.title()
    if (this.pending()) return
    this.pending.set(episode.id)
    try {
      const updated = await firstValueFrom(this.api.tick(t.id, episode.id, true))
      this.title.set(updated)
      this.snack.open(plural(updated.episodesSeen - t.episodesSeen, 'épisode coché'), undefined, { duration: 4000 })
      if (updated.state === 'watching' && !updated.nextEpisode && updated.production !== 'running') this.lastSeen.emit()
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.pending.set(null)
    }
  }
}
