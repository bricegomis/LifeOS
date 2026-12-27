import { TextFieldModule } from '@angular/cdk/text-field'
import { Component, computed, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatAutocompleteModule, type MatAutocompleteSelectedEvent } from '@angular/material/autocomplete'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSelectModule } from '@angular/material/select'
import { MatSlideToggleModule } from '@angular/material/slide-toggle'
import { firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { claudeUrl } from '@/app/shared/assistant-tips/assistant-tips'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { ExerciseImageComponent } from './exercise-image.component'
import { pickExercises, ZONES } from './exercise-muscles'
import { lastTimeText, MAX_AFTERMATH_DAYS, optionalNumber } from './session-follow-up'
import { SportsApiService } from './sports-api.service'
import type { ExerciseDto, SessionLoadDto, SportSessionDto } from './sports.models'

/** What both windows return: the session with its follow-up, and a message for the snack bar. */
export interface FollowUpResult { session: SportSessionDto, message: string }

export abstract class FollowUpDialog {
  protected readonly api = inject(SportsApiService)
  private readonly ref = inject<MatDialogRef<unknown, FollowUpResult>>(MatDialogRef)
  readonly busy = signal(false)
  readonly error = signal('')

  protected async run(call: () => Observable<SportSessionDto>, message: string): Promise<void> {
    if (this.busy()) return
    this.busy.set(true); this.error.set('')
    try { this.ref.close({ session: await firstValueFrom(call()), message }) }
    catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false) }
  }
}

interface LoadDraft { exerciseId: string, loadKg: string, sets: string, reps: string, note: string, last: SessionLoadDto | null }

/** `exercises`: every exercise the household may use; `mine`: its own and the shared ones it uses. */
export interface LoadsDialogData { session: SportSessionDto, exercises: ExerciseDto[], mine: ReadonlySet<string> }

/**
 * Loads and results of a done session (ADR 0036): each line is an exercise of the library, then load, sets, reps and a
 * note, all optional. A missing exercise is created by Claude (or in the exercises page): the library stays complete.
 */
@Component({
  selector: 'app-session-loads-dialog',
  standalone: true,
  imports: [EditorFrameComponent, ExerciseImageComponent, FormsModule, MatAutocompleteModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, TextFieldModule],
  template: `
    <app-editor-frame heading="Charges et résultats" formId="loads-form" saveLabel="Enregistrer" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="loads-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-help">Tout est facultatif sauf l’exercice : note ce dont tu te souviens. Chaque ligne alimente « dernière fois » la prochaine fois.</p>
        @for (line of lines; track $index; let index = $index) {
          <div class="line">
            <div class="line-head">
              @if (exerciseOf(line.exerciseId); as exercise) {
                <app-exercise-image [exerciseId]="exercise.id" [hasImage]="exercise.hasImage" [size]="40" />
                <strong class="name">{{ exercise.name }}</strong>
              } @else {
                <strong class="name">{{ line.last?.exerciseName }}</strong>
              }
              <button mat-icon-button type="button" class="remove" (click)="lines.splice(index, 1)" aria-label="Supprimer la ligne"><mat-icon svgIcon="delete" /></button>
            </div>
            <div class="values">
              <mat-form-field appearance="outline" subscriptSizing="dynamic">
                <mat-label>Charge (kg)</mat-label>
                <input matInput inputmode="decimal" [name]="'kg' + index" [(ngModel)]="line.loadKg" placeholder="40" />
              </mat-form-field>
              <mat-form-field appearance="outline" subscriptSizing="dynamic">
                <mat-label>Séries</mat-label>
                <input matInput inputmode="numeric" [name]="'sets' + index" [(ngModel)]="line.sets" placeholder="5" />
              </mat-form-field>
              <mat-form-field appearance="outline" subscriptSizing="dynamic">
                <mat-label>Reps</mat-label>
                <input matInput inputmode="numeric" [name]="'reps' + index" [(ngModel)]="line.reps" placeholder="8" />
              </mat-form-field>
            </div>
            <mat-form-field appearance="outline" subscriptSizing="dynamic">
              <mat-label>Note</mat-label>
              <textarea matInput maxlength="200" [name]="'note' + index" placeholder="3 tours en 12:30, élastique vert…" cdkTextareaAutosize cdkAutosizeMinRows="1" cdkAutosizeMaxRows="8"
                [(ngModel)]="line.note"></textarea>
            </mat-form-field>
            @if (line.last && lastTimeText(line.last)) { <span class="lo-help">{{ lastTimeText(line.last) }}</span> }
          </div>
        }
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Ajouter un exercice</mat-label>
          <mat-icon matPrefix svgIcon="search" />
          <input matInput name="add" autocomplete="off" placeholder="Tape un nom : squat, thruster…" [ngModel]="query()"
            (ngModelChange)="query.set($event)" [matAutocomplete]="pick" />
          <mat-autocomplete #pick="matAutocomplete" (optionSelected)="add($event)">
            @for (exercise of addable(); track exercise.id) {
              <mat-option [value]="exercise.id">
                <span class="option"><app-exercise-image [exerciseId]="exercise.id" [hasImage]="exercise.hasImage" [size]="32" />{{ exercise.name }}</span>
              </mat-option>
            }
          </mat-autocomplete>
        </mat-form-field>
        <div class="missing">
          <span class="lo-help">Il en manque un ? Claude le crée dans ta bibliothèque, puis remplit la ligne.</span>
          <a mat-button [href]="askUrl" target="_blank" rel="noopener"><mat-icon svgIcon="star_shine" />Demander à Claude</a>
        </div>
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .line { display: flex; flex-direction: column; gap: 8px; padding: 12px; border: 1px solid var(--mat-sys-outline-variant); border-radius: 12px; }
    .line-head { display: flex; align-items: center; gap: 12px; }
    .name { flex: 1 1 auto; min-width: 0; }
    .remove { color: var(--mat-sys-error); }
    .values { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
    .option { display: inline-flex; align-items: center; gap: 8px; }
    .missing { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px; }
  `],
})
export class SessionLoadsDialogComponent extends FollowUpDialog {
  readonly data = inject<LoadsDialogData>(MAT_DIALOG_DATA)
  readonly lines: LoadDraft[] = (this.data.session.loads ?? []).map(load => ({
    exerciseId: load.exerciseId, loadKg: load.loadKg?.toString().replace('.', ',') ?? '', sets: load.sets?.toString() ?? '',
    reps: load.reps?.toString() ?? '', note: load.note ?? '', last: load,
  }))
  private readonly initial = formSnapshot(this.lines)
  readonly query = signal('')
  readonly addable = computed(() => pickExercises(this.data.exercises, this.query(), this.data.mine, new Set()))
  readonly askUrl = claudeUrl(`Ajoute à ma séance du ${this.data.session.date} les charges : `)
  readonly lastTimeText = lastTimeText

  dirty(): boolean { return hasChanges(this.initial, this.lines) }

  exerciseOf(id: string): ExerciseDto | undefined { return this.data.exercises.find(exercise => exercise.id === id) }

  add(event: MatAutocompleteSelectedEvent): void {
    this.lines.push({ exerciseId: event.option.value as string, loadKg: '', sets: '', reps: '', note: '', last: null })
    this.query.set('')
  }

  save(): Promise<void> {
    const loads = this.lines.map(line => ({
      exerciseId: line.exerciseId, loadKg: optionalNumber(line.loadKg), sets: optionalNumber(line.sets), reps: optionalNumber(line.reps),
      note: line.note.trim() || null,
    }))
    if (loads.some(l => [l.loadKg, l.sets, l.reps].some(v => v !== null && (Number.isNaN(v) || v < 0)))) {
      this.error.set('Charge, séries et reps : des nombres.')
      return Promise.resolve()
    }
    return this.run(() => this.api.setSessionLoads(this.data.session.id, loads), loads.length ? 'Charges et résultats enregistrés' : 'Charges retirées')
  }
}

/**
 * « Suites de la séance » (ADR 0036): one sheet per session, no daily journal. Claude reads it to space the sessions and
 * place the next WOD of the same kind; its days show in pink in the Semainier.
 */
@Component({
  selector: 'app-session-aftermath-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule, MatSlideToggleModule, TextFieldModule],
  template: `
    <app-editor-frame heading="Suites de la séance" formId="aftermath-form" saveLabel="Enregistrer" [busy]="busy()" [dirty]="dirty()" [error]="error()"
      [dangerLabel]="session.aftermath ? 'Supprimer' : ''" (danger)="remove()">
      <form id="aftermath-form" class="lo-form" (ngSubmit)="save()">
        <mat-form-field appearance="outline" class="narrow">
          <mat-label>Combien de jours ça a gêné</mat-label>
          <mat-select name="days" [(ngModel)]="draft.days">
            @for (day of dayOptions; track day) { <mat-option [value]="day">{{ day }} jour{{ day > 1 ? 's' : '' }}</mat-option> }
          </mat-select>
        </mat-form-field>
        <div class="lo-field-group" role="group" aria-label="Où ça a tiré">
          <span class="lo-field-label">Où ça a tiré</span>
          <div class="lo-chips">
            @for (zone of zones; track zone.code) {
              <button type="button" class="lo-chip" [class.is-on]="has(zone.code)" [attr.aria-pressed]="has(zone.code)" (click)="toggle(zone.code)">
                @if (has(zone.code)) { <mat-icon svgIcon="check" /> }{{ zone.name }}</button>
            }
          </div>
        </div>
        <div class="lo-field-group" role="group" aria-label="Intensité maximale">
          <span class="lo-field-label">Intensité maximale (1 à 10)</span>
          <div class="lo-chips">
            @for (level of levels; track level) {
              <button type="button" class="lo-chip level" [class.is-on]="draft.maxIntensity === level" [attr.aria-pressed]="draft.maxIntensity === level"
                [attr.aria-label]="'Intensité ' + level" (click)="draft.maxIntensity = level">{{ level }}</button>
            }
          </div>
        </div>
        <mat-slide-toggle name="prevented" [(ngModel)]="draft.preventedTraining">M’a empêché de m’entraîner</mat-slide-toggle>
        <mat-form-field appearance="outline">
          <mat-label>Note</mat-label>
          <textarea matInput name="note" maxlength="500" placeholder="impossible de monter les escaliers" cdkTextareaAutosize cdkAutosizeMinRows="2" cdkAutosizeMaxRows="20"
                [(ngModel)]="draft.note"></textarea>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
  styles: [`.narrow { max-width: 320px; } .level { min-width: 40px; justify-content: center; }`],
})
export class SessionAftermathDialogComponent extends FollowUpDialog {
  readonly session = inject<SportSessionDto>(MAT_DIALOG_DATA)
  readonly zones = ZONES
  readonly levels = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]
  readonly dayOptions = Array.from({ length: MAX_AFTERMATH_DAYS }, (_, i) => i + 1)
  readonly draft = this.session.aftermath
    ? { zones: [...this.session.aftermath.zones], maxIntensity: this.session.aftermath.maxIntensity, days: this.session.aftermath.days,
      preventedTraining: this.session.aftermath.preventedTraining, note: this.session.aftermath.note ?? '' }
    : { zones: [] as string[], maxIntensity: 5, days: 2, preventedTraining: false, note: '' }
  private readonly initial = formSnapshot(this.draft)

  dirty(): boolean { return hasChanges(this.initial, this.draft) }
  has(zone: string): boolean { return this.draft.zones.includes(zone) }
  toggle(zone: string): void { this.draft.zones = this.has(zone) ? this.draft.zones.filter(z => z !== zone) : [...this.draft.zones, zone] }

  save(): Promise<void> {
    if (!this.draft.zones.length) { this.error.set('Choisis au moins une zone.'); return Promise.resolve() }
    return this.run(() => this.api.setSessionAftermath(this.session.id, { ...this.draft, note: this.draft.note.trim() || null }),
      'Suites enregistrées : Claude les lira avant de proposer la prochaine séance')
  }

  remove(): Promise<void> { return this.run(() => this.api.clearSessionAftermath(this.session.id), 'Suites supprimées') }
}
