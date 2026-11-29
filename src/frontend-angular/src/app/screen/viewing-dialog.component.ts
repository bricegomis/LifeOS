import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MatCheckboxModule } from '@angular/material/checkbox'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { ScreenApiService } from './screen-api.service'
import type { ScreenTitleDto, ScreenViewingDto } from './screen.models'
import { parseWhole } from './screen-rules'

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
  today: string
}
export interface ViewingDialogResult { title: ScreenTitleDto, message: string }

/** One window for what happens to a viewing (ADR 0025): dates, rating 0 to 10 (0 is a rating), review or reason. */
@Component({
  selector: 'app-viewing-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonToggleModule, MatCheckboxModule, MatFormFieldModule, MatInputModule],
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
        @if (outcome() === 'watched' || mode === 'rate') {
          <div class="lo-field-group">
            <span class="lo-field-label" id="viewing-rating">Note sur 10{{ mode === 'rate' ? '' : ' (facultative)' }}</span>
            <div class="rating" role="group" aria-labelledby="viewing-rating">
              @for (n of ratings; track n) {
                <button type="button" class="lo-filter-chip" [class.is-on]="draft.rating === n" [attr.aria-pressed]="draft.rating === n"
                  (click)="draft.rating = n">{{ n }}</button>
              }
              <button type="button" class="lo-filter-chip" [class.is-on]="draft.rating === ''" [attr.aria-pressed]="draft.rating === ''"
                aria-label="Sans note" (click)="draft.rating = ''">—</button>
            </div>
          </div>
        }
        @if (outcome() === 'watched' && mode !== 'rate') {
          <mat-form-field appearance="outline">
            <mat-label>Avis (facultatif)</mat-label>
            <textarea matInput name="review" rows="3" maxlength="4000" [(ngModel)]="draft.review"></textarea>
          </mat-form-field>
        }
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
  readonly draft = {
    outcome: 'watched' as 'watched' | 'abandoned',
    startedOn: this.viewing?.startedOn ?? '',
    finishedOn: this.viewing?.finishedOn ?? (this.mode === 'finish' || this.mode === 'abandon' ? this.today : ''),
    rating: (this.mode === 'rate' ? currentSeasonRating(this.data.title, this.data.season) : this.viewing?.rating ?? '') as number | '',
    review: this.viewing?.review ?? '',
    reason: this.viewing?.abandonReason ?? '',
    allEpisodes: true,
    count: '8',
  }
  private readonly initial = formSnapshot(this.draft)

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
    const rating = d.rating === '' ? null : Number(d.rating)
    const review = d.review.trim() || null
    const reason = d.reason.trim() || null
    const id = this.data.title.id
    let request: Observable<ScreenTitleDto>
    let message: string
    switch (this.mode) {
      case 'finish':
        request = this.api.finish(id, { day: d.finishedOn || null, rating, review }); message = this.film ? 'Film vu' : 'Visionnage terminé'; break
      case 'abandon':
        request = this.api.abandon(id, { day: d.finishedOn || null, reason }); message = 'Rangé dans « Abandonné »'; break
      case 'notwanted':
      case 'refuse':
        request = this.api.notWanted(id, reason); message = 'Rangé dans « Pas pour moi »'; break
      case 'past':
        request = this.api.addPastViewing(id, {
          outcome: d.outcome, startedOn: d.startedOn || null, finishedOn: d.finishedOn || null,
          rating: d.outcome === 'watched' ? rating : null, review: d.outcome === 'watched' ? review : null,
          reason: d.outcome === 'abandoned' ? reason : null, allEpisodes: this.series && d.allEpisodes && this.data.title.episodesTotal > 0,
        })
        message = 'Visionnage ajouté'
        break
      case 'edit': {
        const outcome = this.outcome()
        request = this.api.updateViewing(id, this.viewing!.id, {
          startedOn: d.startedOn || null, finishedOn: outcome === 'watching' ? null : d.finishedOn || null,
          rating: outcome === 'watched' ? rating : null, review: outcome === 'watched' ? review : null, reason: outcome === 'abandoned' ? reason : null,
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

function nextSeason(title: ScreenTitleDto): number {
  return title.seasons.reduce((max, s) => Math.max(max, s.number), 0) + 1
}

function currentSeasonRating(title: ScreenTitleDto, season: number | undefined): number | '' {
  return title.seasons.find(s => s.number === season)?.rating ?? ''
}
