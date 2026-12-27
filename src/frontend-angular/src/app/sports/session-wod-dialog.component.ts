import { TextFieldModule } from '@angular/cdk/text-field'
import { Component, computed, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatAutocompleteModule, type MatAutocompleteSelectedEvent } from '@angular/material/autocomplete'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { claudeUrl } from '@/app/shared/assistant-tips/assistant-tips'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { ExerciseImageComponent } from './exercise-image.component'
import { pickExercises } from './exercise-muscles'
import { FollowUpDialog, type LoadsDialogData } from './session-follow-up-dialogs.component'
import { emptyWodDraft, formatInfo, WOD_FORMATS, wodDraftOf, wodRequest, type ScoreField } from './wod-rules'
import type { WodFormat } from './sports.models'

/** Same data as the loads window: the session and the exercises the household may use. */
export type WodDialogData = LoadsDialogData

/**
 * The WOD of a CrossFit session (ADR 0040, lot 2): name, format, time cap, movements from the library (searched by name or
 * acronym) with reps, load and Rx or scaled, then the score the format asks for. The board photo is read by Claude, not by
 * the app: « Demander à Claude » gives the request to send with the photo.
 */
@Component({
  selector: 'app-session-wod-dialog',
  standalone: true,
  imports: [EditorFrameComponent, ExerciseImageComponent, FormsModule, MatAutocompleteModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, TextFieldModule],
  template: `
    <app-editor-frame heading="WOD" formId="wod-form" saveLabel="Enregistrer" [busy]="busy()" [dirty]="dirty()" [error]="error()"
      [dangerLabel]="data.session.wod ? 'Retirer le WOD' : ''" (danger)="remove()">
      <form id="wod-form" class="lo-form" (ngSubmit)="save()">
        <div class="two">
          <mat-form-field appearance="outline">
            <mat-label>Nom du WOD</mat-label>
            <input matInput name="name" maxlength="60" placeholder="Fran, Cindy, WOD du jour…" [(ngModel)]="draft.name" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Time cap (min)</mat-label>
            <input matInput name="cap" inputmode="numeric" placeholder="10" [(ngModel)]="draft.timeCap" />
          </mat-form-field>
        </div>
        <div class="lo-field-group" role="group" aria-label="Format">
          <span class="lo-field-label">Format</span>
          <div class="lo-chips">
            @for (f of formats; track f.value) {
              <button type="button" class="lo-chip" [class.is-on]="draft.format === f.value" [attr.aria-pressed]="draft.format === f.value"
                (click)="draft.format = f.value">{{ f.label }}</button>
            }
          </div>
          <span class="lo-help">{{ info().hint }}</span>
        </div>

        <div class="lo-field-group" role="group" aria-label="Mouvements">
          <span class="lo-field-label">Mouvements</span>
          @for (m of draft.movements; track $index; let index = $index) {
            <div class="movement">
              <div class="head">
                @if (exerciseOf(m.exerciseId); as exercise) { <app-exercise-image [exerciseId]="exercise.id" [hasImage]="exercise.hasImage" [size]="40" /> }
                <strong class="name">{{ m.name }}@if (m.aliases.length) { <span class="acr"> {{ m.aliases[0] }}</span> }</strong>
                <button mat-icon-button type="button" (click)="move(index, -1)" [disabled]="index === 0" aria-label="Monter"><mat-icon svgIcon="arrow_upward" /></button>
                <button mat-icon-button type="button" class="remove" (click)="draft.movements.splice(index, 1)" [attr.aria-label]="'Retirer ' + m.name"><mat-icon svgIcon="delete" /></button>
              </div>
              <div class="values">
                <mat-form-field appearance="outline" subscriptSizing="dynamic">
                  <mat-label>Répétitions</mat-label>
                  <input matInput [name]="'reps' + index" maxlength="40" placeholder="21-15-9" [(ngModel)]="m.reps" />
                </mat-form-field>
                <mat-form-field appearance="outline" subscriptSizing="dynamic">
                  <mat-label>Charge (kg)</mat-label>
                  <input matInput inputmode="decimal" [name]="'kg' + index" placeholder="43" [(ngModel)]="m.loadKg" />
                </mat-form-field>
                <button type="button" class="lo-chip rx" [class.is-on]="!m.scaled" [attr.aria-pressed]="!m.scaled" (click)="m.scaled = !m.scaled"
                  [attr.aria-label]="m.name + ' : ' + (m.scaled ? 'scaled' : 'Rx') + ', toucher pour changer'">{{ m.scaled ? 'Scaled' : 'Rx' }}</button>
              </div>
            </div>
          }
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Ajouter un mouvement</mat-label>
            <mat-icon matPrefix svgIcon="search" />
            <input matInput name="add" autocomplete="off" placeholder="Nom ou acronyme : thruster, T2B…" [ngModel]="query()"
              (ngModelChange)="query.set($event)" [matAutocomplete]="pick" />
            <mat-autocomplete #pick="matAutocomplete" (optionSelected)="add($event)">
              @for (exercise of addable(); track exercise.id) {
                <mat-option [value]="exercise.id">
                  <span class="option"><app-exercise-image [exerciseId]="exercise.id" [hasImage]="exercise.hasImage" [size]="32" />{{ exercise.name }}
                    @if (exercise.aliases?.length) { <span class="acr">{{ exercise.aliases!.join(' · ') }}</span> }</span>
                </mat-option>
              }
            </mat-autocomplete>
          </mat-form-field>
          <div class="missing">
            <span class="lo-help">Il en manque un ? Claude le crée dans ta bibliothèque.</span>
            <a mat-button [href]="askUrl" target="_blank" rel="noopener"><mat-icon svgIcon="star_shine" />Demander à Claude</a>
          </div>
        </div>

        <div class="lo-field-group" role="group" aria-label="Score">
          <span class="lo-field-label">Score</span>
          <div class="score">
            @if (has('time')) {
              <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Temps (m:ss)</mat-label>
                <input matInput name="time" placeholder="5:12" [(ngModel)]="draft.time" /></mat-form-field>
            }
            @if (has('rounds')) {
              <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Tours complets</mat-label>
                <input matInput name="rounds" inputmode="numeric" placeholder="18" [(ngModel)]="draft.rounds" /></mat-form-field>
            }
            @if (has('minutes')) {
              <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Minutes réussies</mat-label>
                <input matInput name="minutes" inputmode="numeric" placeholder="18" [(ngModel)]="draft.minutes" /></mat-form-field>
            }
            @if (has('load')) {
              <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Charge max (kg)</mat-label>
                <input matInput name="load" inputmode="decimal" placeholder="100" [(ngModel)]="draft.load" /></mat-form-field>
            }
            @if (has('reps')) {
              <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>{{ draft.format === 'amrap' ? '+ répétitions' : draft.format === 'tabata' ? 'Répétitions du pire tour' : 'Répétitions' }}</mat-label>
                <input matInput name="reps" inputmode="numeric" placeholder="5" [(ngModel)]="draft.reps" /></mat-form-field>
            }
            @if (has('text')) {
              <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Résultat</mat-label>
                <input matInput name="text" maxlength="200" [(ngModel)]="draft.text" /></mat-form-field>
            }
          </div>
          <span class="lo-help">Tout est facultatif : laisse vide un score que tu n’as pas.</span>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Note</mat-label>
          <textarea matInput name="note" cdkTextareaAutosize cdkAutosizeMinRows="2" cdkAutosizeMaxRows="20" maxlength="500" placeholder="Sensations, ce qui a coincé…" [(ngModel)]="draft.note"></textarea>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .two { display: grid; grid-template-columns: minmax(0, 2fr) minmax(0, 1fr); gap: 8px; }
    .movement { display: flex; flex-direction: column; gap: 8px; padding: 12px; border: 1px solid var(--mat-sys-outline-variant); border-radius: 12px; }
    .head { display: flex; align-items: center; gap: 8px; }
    .name { flex: 1 1 auto; min-width: 0; }
    .acr { color: var(--mat-sys-primary); font-weight: 500; }
    .remove { color: var(--mat-sys-error); }
    .values { display: grid; grid-template-columns: minmax(0, 1.4fr) minmax(0, 1fr) auto; gap: 8px; align-items: center; }
    .rx { min-width: 72px; justify-content: center; }
    .score { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: 8px; }
    .option { display: inline-flex; align-items: center; gap: 8px; }
    .missing { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px; }
  `],
})
export class SessionWodDialogComponent extends FollowUpDialog {
  private readonly confirm = inject(ConfirmService)
  readonly data = inject<WodDialogData>(MAT_DIALOG_DATA)
  readonly formats = WOD_FORMATS
  readonly draft = this.data.session.wod ? wodDraftOf(this.data.session.wod) : emptyWodDraft()
  private readonly initial = formSnapshot(this.draft)
  readonly query = signal('')
  readonly addable = computed(() => pickExercises(this.data.exercises, this.query(), this.data.mine, new Set()))
  readonly askUrl = claudeUrl(`Ajoute le mouvement CrossFit suivant à ma bibliothèque d'exercices : `)

  info() { return formatInfo(this.draft.format as WodFormat) }
  has(field: ScoreField): boolean { return this.info().fields.includes(field) }
  dirty(): boolean { return hasChanges(this.initial, this.draft) }
  exerciseOf(id: string) { return this.data.exercises.find(exercise => exercise.id === id) }

  add(event: MatAutocompleteSelectedEvent): void {
    const exercise = this.exerciseOf(event.option.value as string)
    if (exercise) this.draft.movements.push({ exerciseId: exercise.id, name: exercise.name, aliases: exercise.aliases ?? [], reps: '', loadKg: '', scaled: false })
    this.query.set('')
  }

  move(index: number, by: number): void {
    const list = this.draft.movements, target = index + by
    if (target < 0 || target >= list.length) return
    const [moved] = list.splice(index, 1)
    if (moved) list.splice(target, 0, moved)
  }

  save(): Promise<void> {
    const request = wodRequest(this.draft)
    if (typeof request === 'string') { this.error.set(request); return Promise.resolve() }
    return this.run(() => this.api.setSessionWod(this.data.session.id, request), 'WOD enregistré')
  }

  async remove(): Promise<void> {
    if (!await this.confirm.ask({ message: 'Retirer le WOD et ses mouvements de cette séance ?', confirmLabel: 'Retirer', danger: true })) return
    await this.run(() => this.api.clearSessionWod(this.data.session.id), 'WOD retiré')
  }
}

