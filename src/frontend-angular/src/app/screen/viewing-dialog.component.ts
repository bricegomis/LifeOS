import { NgTemplateOutlet } from '@angular/common'
import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MatCheckboxModule } from '@angular/material/checkbox'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { ScreenApiService } from './screen-api.service'
import type { ScreenTitleDto, ScreenViewerRequest, ScreenViewingDto } from './screen.models'
import { parseWhole, profileNames } from './screen-rules'

/**
 * `finish`: seen to the end (a film gets a viewing of that day, a series closes the one in progress); `abandon`: the user
 * stopped watching; `notwanted`: set aside on purpose; `refuse`: a suggestion refused (« Pas pour moi »); `past`: a viewing
 * already over; `edit`: a viewing corrected (or removed); `rate`: a season's rating; `season`: a new season of N episodes.
 */
export type ViewingDialogMode = 'finish' | 'abandon' | 'notwanted' | 'refuse' | 'past' | 'edit' | 'rate' | 'season'
export interface ViewingDialogData {
  mode: ViewingDialogMode
  title: ScreenTitleDto
  viewing?: ScreenViewingDto
  /** For `rate`. */
  season?: number
  /** For `finish`: opened right after the last episode of a finished series was ticked. */
  afterLastEpisode?: boolean
  /** For a film: the profiles chosen when the window opens (the user by default). */
  profileIds?: string[]
  today: string
}

interface PersonDraft { rating: number | '', review: string }
export interface ViewingDialogResult { title: ScreenTitleDto, message: string }

/**
 * One window for what happens to a viewing (ADR 0025): dates, rating 0 to 10 (0 is a rating), review or reason. A film's
 * viewing names who saw it among the household's profiles (chips), each with their own rating and review; a series is
 * followed by one profile.
 */
@Component({
  selector: 'app-viewing-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonToggleModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, NgTemplateOutlet],
  template: `
    <app-editor-frame [heading]="heading" formId="viewing-form" [saveLabel]="saveLabel" [busy]="busy()" [dirty]="dirty()" [error]="error()"
      [cancelLabel]="data.afterLastEpisode ? 'Plus tard' : 'Annuler'"
      [dangerLabel]="mode === 'edit' ? 'Retirer ce visionnage' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="viewing-form" class="lo-form" (ngSubmit)="save()">
        @if (intro) { <p class="lo-help">{{ intro }}</p> }
        @if (mode === 'season') {
          <mat-form-field appearance="outline" class="day">
            <mat-label>Nombre d’épisodes</mat-label>
            <input matInput name="count" required inputmode="numeric" maxlength="3" [(ngModel)]="draft.count" />
          </mat-form-field>
        }
        @if (mode === 'past') {
          <div class="lo-field-group">
            <span class="lo-field-label" id="viewing-outcome">Issue</span>
            <mat-button-toggle-group name="outcome" aria-labelledby="viewing-outcome" [(ngModel)]="draft.outcome" hideSingleSelectionIndicator>
              <mat-button-toggle value="watched">Vu</mat-button-toggle>
              <mat-button-toggle value="abandoned">Abandonné</mat-button-toggle>
            </mat-button-toggle-group>
          </div>
        }
        @if (mode === 'past' || mode === 'edit') {
          <div class="lo-form-row">
            <mat-form-field appearance="outline" subscriptSizing="dynamic" class="day">
              <mat-label>Commencé le</mat-label>
              <input matInput type="date" name="startedOn" [max]="today" [required]="outcome() === 'watching'" [(ngModel)]="draft.startedOn" />
            </mat-form-field>
            @if (outcome() !== 'watching') {
              <mat-form-field appearance="outline" subscriptSizing="dynamic" class="day">
                <mat-label>{{ outcome() === 'watched' ? 'Fini le' : 'Abandonné le' }}</mat-label>
                <input matInput type="date" name="finishedOn" [max]="today" [(ngModel)]="draft.finishedOn" />
              </mat-form-field>
            }
          </div>
          <span class="lo-help">Dates facultatives pour un titre vu il y a longtemps.</span>
          @if (mode === 'past' && series && data.title.episodesTotal) {
            <mat-checkbox name="allEpisodes" [(ngModel)]="draft.allEpisodes">Cocher les {{ data.title.episodesTotal }} épisodes</mat-checkbox>
          }
        }
        @if (mode === 'finish' || mode === 'abandon') {
          <mat-form-field appearance="outline" subscriptSizing="dynamic" class="day">
            <mat-label>{{ mode === 'finish' ? 'Vu le' : 'Abandonné le' }}</mat-label>
            <input matInput type="date" name="day" required [max]="today" [(ngModel)]="draft.finishedOn" />
          </mat-form-field>
        }
        @if (choosesWho) {
          <div class="lo-field-group">
            <span class="lo-field-label" id="viewing-who">{{ outcome() === 'abandoned' ? 'Abandonné par' : 'Vu par' }}</span>
            <div class="lo-chips" role="group" aria-labelledby="viewing-who">
              @for (p of data.title.profiles; track p.memberProfileId) {
                <button type="button" class="lo-filter-chip who" [class.is-on]="chosen(p.memberProfileId)" [attr.aria-pressed]="chosen(p.memberProfileId)"
                  (click)="toggleWho(p.memberProfileId)"><mat-icon svgIcon="person" />{{ p.name }}</button>
              }
            </div>
          </div>
        }
        @if (mode === 'rate') {
          <ng-container *ngTemplateOutlet="ratingChips; context: { $implicit: draft.season, label: 'Note sur 10', id: 'viewing-rating' }" />
        }
        @if (outcome() === 'watched' && mode !== 'rate') {
          @for (id of who(); track id) {
            @if (choosesWho) { <h3 class="person">{{ nameOf(id) }}</h3> }
            <ng-container *ngTemplateOutlet="ratingChips; context: { $implicit: draft.people[id], label: choosesWho ? 'Note de ' + nameOf(id) + ' sur 10 (facultative)' : 'Note sur 10 (facultative)', id: 'viewing-rating-' + id }" />
            <mat-form-field appearance="outline">
              <mat-label>{{ choosesWho ? 'Avis de ' + nameOf(id) + ' (facultatif)' : 'Avis (facultatif)' }}</mat-label>
              <textarea matInput [name]="'review-' + id" rows="3" maxlength="4000" [(ngModel)]="draft.people[id]!.review"></textarea>
            </mat-form-field>
          }
        }
        <ng-template #ratingChips let-target let-label="label" let-id="id">
          <div class="lo-field-group">
            <span class="lo-field-label" [id]="id">{{ label }}</span>
            <div class="rating" role="group" [attr.aria-labelledby]="id">
              @for (n of ratings; track n) {
                <button type="button" class="lo-filter-chip" [class.is-on]="target.rating === n" [attr.aria-pressed]="target.rating === n"
                  (click)="target.rating = n">{{ n }}</button>
              }
              <button type="button" class="lo-filter-chip" [class.is-on]="target.rating === ''" [attr.aria-pressed]="target.rating === ''"
                aria-label="Sans note" (click)="target.rating = ''">—</button>
            </div>
          </div>
        </ng-template>
        @if (outcome() === 'abandoned' || mode === 'notwanted' || mode === 'refuse') {
          <mat-form-field appearance="outline">
            <mat-label>Raison (facultative)</mat-label>
            <input matInput name="reason" maxlength="300" [placeholder]="mode === 'abandon' || outcome() === 'abandoned' ? 'Ex. trop lent' : 'Ex. pas mon genre'"
              [(ngModel)]="draft.reason" />
          </mat-form-field>
        }
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .day { width: 100%; max-width: 240px; }
    .lo-form-row .day { flex: 1 1 200px; }
    .rating { display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 6px; max-width: 360px; }
    .rating .lo-filter-chip { justify-content: center; min-height: 40px; padding: 0; cursor: pointer; }
    .rating .lo-filter-chip:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .who { cursor: pointer; }
    .person { margin: 8px 0 0; font: var(--mat-sys-title-small); }
  `],
})
export class ViewingDialogComponent {
  private readonly api = inject(ScreenApiService)
  private readonly ref = inject<MatDialogRef<ViewingDialogComponent, ViewingDialogResult>>(MatDialogRef)
  readonly data = inject<ViewingDialogData>(MAT_DIALOG_DATA)
  readonly mode = this.data.mode
  readonly today = this.data.today
  readonly series = this.data.title.kind === 'series'
  readonly ratings = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10]
  readonly busy = signal(false)
  readonly error = signal('')
  private readonly viewing = this.data.viewing
  private readonly film = !this.series
  readonly heading = {
    finish: this.film ? (this.data.title.watchCount ? 'Revu' : 'Film vu') : 'Visionnage terminé',
    abandon: 'Abandonner', notwanted: 'Pas pour moi', refuse: 'Refuser la suggestion', past: 'Ajouter un visionnage passé',
    edit: 'Modifier le visionnage', rate: `Noter la saison ${this.data.season ?? ''}`, season: `Ajouter la saison ${nextSeason(this.data.title)}`,
  }[this.mode]
  readonly saveLabel = {
    finish: 'Enregistrer', abandon: 'Abandonner', notwanted: 'Ranger', refuse: 'Pas pour moi', past: 'Ajouter', edit: 'Enregistrer',
    rate: 'Enregistrer', season: 'Ajouter',
  }[this.mode]
  readonly intro = {
    finish: this.data.afterLastEpisode
      ? (this.data.title.production === 'cancelled'
        ? 'Dernier épisode coché : la série a été annulée, il n’y aura pas de suite. Note le visionnage, ou garde-le en cours.'
        : 'Dernier épisode coché : la série est terminée. Note le visionnage, ou garde-le en cours.')
      : '',
    abandon: this.film ? 'Le film passe dans « Abandonné ». Tu pourras le marquer vu en entier plus tard.'
      : 'Tu arrêtes de regarder : la série passe dans « Abandonné ». « Reprendre » gardera les épisodes cochés.',
    notwanted: 'Le titre passe dans « Pas pour moi ». Claude ne le proposera plus.',
    refuse: 'Le titre passe dans « Pas pour moi ». Ta raison aide Claude à mieux viser la prochaine fois.',
    past: '', edit: '',
    rate: 'La note de la saison appartient à ce visionnage : si tu revois la série, tu pourras la noter à nouveau.',
    season: 'Les épisodes sont créés numérotés, sans titre. Claude peut ajouter les titres et les dates de diffusion.',
  }[this.mode]
  /** A film of a household with several profiles chooses who saw it; a series is followed by one profile. */
  readonly choosesWho = this.film && this.data.title.profiles.length > 1 && ['finish', 'abandon', 'past', 'edit'].includes(this.mode)
  readonly draft = {
    outcome: 'watched' as 'watched' | 'abandoned',
    startedOn: this.viewing?.startedOn ?? '',
    finishedOn: this.viewing?.finishedOn ?? (this.mode === 'finish' || this.mode === 'abandon' ? this.today : ''),
    season: { rating: this.mode === 'rate' ? currentSeasonRating(this.data.title, this.data.season) : '' } as PersonDraft,
    who: defaultWho(this.data),
    people: people(this.data.title, this.viewing),
    reason: this.viewing?.abandonReason ?? '',
    allEpisodes: true,
    count: '8',
  }
  private readonly initial = formSnapshot(this.draft)

  /** The profiles chosen, in the household's order. */
  who(): string[] {
    const order = this.data.title.profiles.map(p => p.memberProfileId)
    const rank = (id: string) => order.includes(id) ? order.indexOf(id) : order.length
    return [...this.draft.who].sort((a, b) => rank(a) - rank(b))
  }
  chosen(id: string): boolean { return this.draft.who.includes(id) }
  toggleWho(id: string): void {
    this.draft.who = this.chosen(id) ? this.draft.who.filter(x => x !== id) : [...this.draft.who, id]
  }
  nameOf(id: string): string { return profileNames(this.data.title, [id]) }
  person(id: string): PersonDraft { return this.draft.people[id]! }

  private viewers(withRatings: boolean): ScreenViewerRequest[] {
    return this.who().map(id => {
      const p = this.person(id)
      return {
        memberProfileId: id,
        rating: withRatings && p.rating !== '' ? Number(p.rating) : null,
        review: withRatings ? p.review.trim() || null : null,
      }
    })
  }

  /** What the viewing is (or becomes): it decides which fields show. */
  outcome(): 'watching' | 'watched' | 'abandoned' | 'none' {
    if (this.mode === 'finish') return 'watched'
    if (this.mode === 'abandon') return 'abandoned'
    if (this.mode === 'past') return this.draft.outcome
    if (this.mode === 'edit') return this.viewing?.outcome ?? 'watched'
    return 'none'
  }

  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  async save(): Promise<void> {
    if (this.busy()) return
    const d = this.draft
    const rating = d.season.rating === '' ? null : Number(d.season.rating)
    const reason = d.reason.trim() || null
    const id = this.data.title.id
    if (this.choosesWho && !this.who().length) { this.error.set('Choisis au moins un profil.'); return }
    let request: Observable<ScreenTitleDto>
    let message: string
    switch (this.mode) {
      case 'finish':
        request = this.api.finish(id, { day: d.finishedOn || null, viewers: this.viewers(true) })
        message = this.film ? (this.choosesWho ? `Vu par ${profileNames(this.data.title, this.who())}` : 'Film vu') : 'Visionnage terminé'
        break
      case 'abandon':
        request = this.api.abandon(id, { day: d.finishedOn || null, reason, profileIds: this.film ? this.who() : null })
        message = 'Rangé dans « Abandonné »'
        break
      case 'notwanted':
      case 'refuse':
        request = this.api.notWanted(id, reason); message = 'Rangé dans « Pas pour moi »'; break
      case 'past':
        request = this.api.addPastViewing(id, {
          outcome: d.outcome, startedOn: d.startedOn || null, finishedOn: d.finishedOn || null,
          reason: d.outcome === 'abandoned' ? reason : null, allEpisodes: this.series && d.allEpisodes && this.data.title.episodesTotal > 0,
          viewers: this.viewers(d.outcome === 'watched'),
        })
        message = 'Visionnage ajouté'
        break
      case 'edit': {
        const outcome = this.outcome()
        request = this.api.updateViewing(id, this.viewing!.id, {
          startedOn: d.startedOn || null, finishedOn: outcome === 'watching' ? null : d.finishedOn || null,
          reason: outcome === 'abandoned' ? reason : null, viewers: this.viewers(outcome === 'watched'),
        })
        message = 'Visionnage enregistré'
        break
      }
      case 'rate':
        request = this.api.rateSeason(id, this.data.season!, rating)
        message = rating === null ? 'Note de la saison retirée' : `Saison ${this.data.season} notée ${rating}/10`
        break
      case 'season': {
        const count = parseWhole(d.count)
        if (count === null || count > 200) { this.error.set('Une saison a de 1 à 200 épisodes.'); return }
        request = this.api.addSeason(id, count)
        message = `Saison ${nextSeason(this.data.title)} ajoutée (${count} épisode${count > 1 ? 's' : ''})`
        break
      }
    }
    await this.run(request, message)
  }

  remove(): Promise<void> {
    return this.run(this.api.removeViewing(this.data.title.id, this.viewing!.id), 'Visionnage retiré')
  }

  private async run(request: Observable<ScreenTitleDto>, message: string): Promise<void> {
    if (this.busy()) return
    this.busy.set(true); this.error.set('')
    try {
      this.ref.close({ title: await firstValueFrom(request), message })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }
}

/** Who the window starts with: the viewing's viewers, the profiles asked, a series' own follower, else the user. */
function defaultWho(data: ViewingDialogData): string[] {
  if (data.viewing) return data.viewing.viewers.map(v => v.memberProfileId)
  if (data.profileIds?.length) return data.profileIds
  const current = data.title.viewings.find(v => v.outcome === 'watching')
  if (current?.viewers.length) return current.viewers.map(v => v.memberProfileId)
  return data.title.profiles.slice(0, 1).map(p => p.memberProfileId)
}

/** A rating and review for every profile (and for a viewer no longer in the household), filled from the viewing. */
function people(title: ScreenTitleDto, viewing: ScreenViewingDto | undefined): Record<string, PersonDraft> {
  const all: Record<string, PersonDraft> = {}
  for (const p of title.profiles) all[p.memberProfileId] = { rating: '', review: '' }
  for (const v of viewing?.viewers ?? []) all[v.memberProfileId] = { rating: v.rating ?? '', review: v.review ?? '' }
  return all
}

function nextSeason(title: ScreenTitleDto): number {
  return title.seasons.reduce((max, s) => Math.max(max, s.number), 0) + 1
}

function currentSeasonRating(title: ScreenTitleDto, season: number | undefined): number | '' {
  return title.seasons.find(s => s.number === season)?.rating ?? ''
}
