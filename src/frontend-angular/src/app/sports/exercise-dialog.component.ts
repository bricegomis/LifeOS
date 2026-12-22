import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MatCheckboxModule } from '@angular/material/checkbox'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSelectModule } from '@angular/material/select'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { CONTRACTIONS, cycleMuscle, EQUIPMENT, KINDS, LEVELS, MUSCLES } from './exercise-muscles'
import { MuscleMapComponent } from './muscle-map.component'
import { emptyExerciseDraft, exerciseRequest, measureLabel } from './routine-format'
import { SportsApiService } from './sports-api.service'
import type { ExerciseDto, ExerciseRequest } from './sports.models'

export interface ExerciseDialogResult { exercise: ExerciseDto, message: string }

/**
 * Creates or edits an exercise (ADR 0015) with its physiotherapist's card (ADR 0028): muscles picked on the silhouette
 * (one touch primary, two secondary, three removed), type, contraction, level, place, equipment, indications,
 * precautions, variants and video. A new exercise gets its first photo here; the gallery is managed on its page.
 */
@Component({
  selector: 'app-exercise-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonModule, MatButtonToggleModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule, MuscleMapComponent],
  template: `
    <app-editor-frame [heading]="exercise ? 'Modifier l’exercice' : 'Ajouter un exercice'" formId="exercise-form" [saveLabel]="exercise ? 'Enregistrer' : 'Ajouter'"
      [busy]="busy()" [dirty]="dirty()" [error]="error()" [dangerLabel]="exercise && !exercise.isArchived ? 'Archiver' : ''" (danger)="archive()">
      <form id="exercise-form" class="lo-form" (ngSubmit)="save()">
        @if (!exercise) {
        <div class="lo-field-group">
          <span class="lo-field-label">Photo</span>
          <div class="photo-row">
            <div class="photo">
              @if (preview(); as source) {
                <img [src]="source" alt="Nouvelle photo de l’exercice" />
              } @else {
                <span class="photo-empty"><mat-icon svgIcon="image" /><span>Pas de photo</span></span>
              }
              <label class="photo-edit" [attr.title]="hasPhoto() ? 'Changer la photo' : 'Ajouter une photo'">
                <mat-icon svgIcon="edit" /><span class="sr-only">{{ hasPhoto() ? 'Changer la photo' : 'Ajouter une photo' }}</span>
                <input class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" (change)="pick($event)" />
              </label>
            </div>
            @if (hasPhoto()) {
              <button mat-icon-button type="button" class="photo-delete" (click)="dropPhoto()" aria-label="Supprimer la photo" title="Supprimer la photo">
                <mat-icon svgIcon="delete" />
              </button>
            }
          </div>
        </div>
        }
        <mat-form-field appearance="outline">
          <mat-label>Nom</mat-label>
          <input matInput name="name" required maxlength="100" placeholder="Ex. Chaise contre le mur" [(ngModel)]="draft.name" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Consigne, une étape par ligne</mat-label>
          <textarea matInput name="instructions" rows="3" maxlength="2000" [(ngModel)]="draft.instructions"></textarea>
        </mat-form-field>
        <div class="lo-field-group">
          <span class="lo-field-label">Muscles : un appui = principal, deux = secondaire, trois = retiré</span>
          <div class="muscles">
            <app-muscle-map [primary]="draft.primaryMuscles" [secondary]="draft.secondaryMuscles" (muscle)="cycle($event)" />
            <div class="muscle-text">
              <p><i class="swatch primary"></i>Principaux<br /><strong>{{ names(draft.primaryMuscles) || 'aucun' }}</strong></p>
              <p><i class="swatch secondary"></i>Secondaires<br />{{ names(draft.secondaryMuscles) || 'aucun' }}</p>
            </div>
          </div>
        </div>
        <div class="grid">
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Type</mat-label>
            <mat-select name="kind" [(ngModel)]="draft.kind">
              <mat-option [value]="null">Non renseigné</mat-option>
              @for (o of kinds; track o.value) { <mat-option [value]="o.value">{{ o.label }}</mat-option> }
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Contraction</mat-label>
            <mat-select name="contraction" [(ngModel)]="draft.contraction">
              <mat-option [value]="null">Non renseignée</mat-option>
              @for (o of contractions; track o.value) { <mat-option [value]="o.value">{{ o.label }}</mat-option> }
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Niveau</mat-label>
            <mat-select name="level" [(ngModel)]="draft.level">
              <mat-option [value]="null">Non renseigné</mat-option>
              @for (o of levels; track o.value) { <mat-option [value]="o.value">{{ o.label }}</mat-option> }
            </mat-select>
          </mat-form-field>
        </div>
        <div class="lo-field-group">
          <span class="lo-field-label">Où</span>
          <div class="row">
            <mat-checkbox name="atHome" [(ngModel)]="draft.atHome">À la maison</mat-checkbox>
            <mat-checkbox name="atGym" [(ngModel)]="draft.atGym">En salle</mat-checkbox>
          </div>
        </div>
        <div class="lo-field-group">
          <span class="lo-field-label">Matériel</span>
          <div class="chips" role="group" aria-label="Matériel">
            @for (o of equipment; track o.value) {
              <button type="button" class="lo-filter-chip" [class.is-on]="draft.equipment.includes(o.value)" [attr.aria-pressed]="draft.equipment.includes(o.value)"
                (click)="toggleEquipment(o.value)">@if (draft.equipment.includes(o.value)) { <mat-icon svgIcon="check" /> }{{ o.label }}</button>
            }
          </div>
        </div>
        @if (draft.atGym) {
          <mat-form-field appearance="outline">
            <mat-label>Équivalent à la maison</mat-label>
            <input matInput name="homeAlternative" maxlength="500" placeholder="Ex. Élastique accroché à une porte" [(ngModel)]="draft.homeAlternative" />
          </mat-form-field>
        }
        <mat-form-field appearance="outline">
          <mat-label>Acronymes et autres noms</mat-label>
          <input matInput name="aliases" maxlength="200" placeholder="T2B, TTB" [ngModel]="aliasText" (ngModelChange)="setAliases($event)" />
          <mat-hint>Séparés par des virgules ; cherchés comme le nom.</mat-hint>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Standard Rx</mat-label>
          <input matInput name="rxStandard" maxlength="500" placeholder="Ex. 43 kg (H) / 29 kg (F)" [(ngModel)]="draft.rxStandard" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Mise à l’échelle (scaled)</mat-label>
          <input matInput name="scaling" maxlength="500" placeholder="Ex. Genoux à la poitrine" [(ngModel)]="draft.scaling" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Indications, une par ligne</mat-label>
          <textarea matInput name="indications" rows="2" maxlength="2000" placeholder="Épaule douloureuse, prévention…" [(ngModel)]="draft.indications"></textarea>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Précautions, une par ligne</mat-label>
          <textarea matInput name="precautions" rows="2" maxlength="2000" [(ngModel)]="draft.precautions"></textarea>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Vidéo (lien https)</mat-label>
          <input matInput name="videoUrl" type="url" maxlength="500" placeholder="https://youtu.be/…" [(ngModel)]="draft.videoUrl" />
          <mat-hint>Une vidéo YouTube se lit dans la fiche ; un autre lien s’ouvre à part.</mat-hint>
        </mat-form-field>
        <div class="grid two">
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Variante plus facile</mat-label>
            <mat-select name="easier" [(ngModel)]="draft.easierExerciseId">
              <mat-option [value]="null">Aucune</mat-option>
              @for (o of others(); track o.id) { <mat-option [value]="o.id">{{ o.name }}</mat-option> }
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Variante plus difficile</mat-label>
            <mat-select name="harder" [(ngModel)]="draft.harderExerciseId">
              <mat-option [value]="null">Aucune</mat-option>
              @for (o of others(); track o.id) { <mat-option [value]="o.id">{{ o.name }}</mat-option> }
            </mat-select>
          </mat-form-field>
        </div>
        <div class="lo-field-group">
          <span class="lo-field-label">Mesure</span>
          @if (exercise?.measureLocked) {
            <span>{{ measureLabel(draft.measure) }}</span>
          } @else {
            <mat-button-toggle-group name="measure" aria-label="Mesure de l’exercice" [(ngModel)]="draft.measure" hideSingleSelectionIndicator="false">
              <mat-button-toggle value="hold">Tenue (secondes)</mat-button-toggle>
              <mat-button-toggle value="reps">Répétitions</mat-button-toggle>
            </mat-button-toggle-group>
          }
        </div>
        <div class="lo-field-group">
          <mat-checkbox name="perSide" [(ngModel)]="draft.perSide">Par côté : gauche puis droite</mat-checkbox>
          <span class="lo-help">Une série couvre les deux côtés ; la cible (secondes ou répétitions) vaut pour chaque côté.</span>
        </div>
        <mat-form-field appearance="outline" subscriptSizing="dynamic" class="load-field">
          <mat-label>Charge habituelle (kg)</mat-label>
          <input matInput type="number" name="load" min="0" max="500" step="0.5" inputmode="decimal" placeholder="Poids du corps" [(ngModel)]="draft.defaultLoadKg" />
          <mat-hint>Facultative : vide ou 0 = au poids du corps. Proposée comme cible dans une routine.</mat-hint>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .photo-row { display: flex; align-items: flex-end; gap: 16px; }
    .photo { position: relative; width: 120px; height: 120px; }
    .photo img, .photo-empty { width: 120px; height: 120px; border-radius: 12px; object-fit: cover; }
    .photo-empty {
      display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 4px;
      background: var(--mat-sys-surface-container-high); color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small);
    }
    .photo-edit {
      position: absolute; right: -8px; bottom: -8px; display: inline-flex; width: 40px; height: 40px; align-items: center; justify-content: center;
      border-radius: 12px; background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); box-shadow: var(--mat-sys-level2); cursor: pointer;
    }
    .photo-edit:focus-within { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .photo-delete { color: var(--mat-sys-error); }
    .load-field { max-width: 360px; }
    .muscles { display: grid; grid-template-columns: minmax(0, 220px) minmax(0, 1fr); gap: 12px; align-items: start; --muscle-map-height: 240px; }
    .muscle-text p { margin: 0 0 8px; font: var(--mat-sys-body-medium); }
    .swatch { display: inline-block; width: 12px; height: 12px; margin-right: 4px; border-radius: 3px; vertical-align: -1px; }
    .swatch.primary { background: var(--mat-sys-primary); }
    .swatch.secondary { background: var(--mat-sys-primary-container); }
    .grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
    .grid.two { grid-template-columns: repeat(2, minmax(0, 1fr)); }
    .row { display: flex; flex-wrap: wrap; gap: 16px; }
    .chips { display: flex; flex-wrap: wrap; gap: 6px; }
    .chips .lo-filter-chip { cursor: pointer; }
    @media (max-width: 600px) { .grid, .grid.two, .muscles { grid-template-columns: minmax(0, 1fr); } }
  `],
})
export class ExerciseDialogComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly ref = inject<MatDialogRef<ExerciseDialogComponent, ExerciseDialogResult>>(MatDialogRef)
  readonly exercise = inject<ExerciseDto | null>(MAT_DIALOG_DATA)
  readonly measureLabel = measureLabel
  readonly busy = signal(false)
  readonly error = signal('')
  readonly preview = signal<string | null>(null)
  readonly removePhoto = signal(false)
  private file: File | null = null
  readonly kinds = options(KINDS)
  readonly contractions = options(CONTRACTIONS)
  readonly levels = options(LEVELS)
  readonly equipment = options(EQUIPMENT)
  readonly others = signal<ExerciseDto[]>([])
  readonly draft: ExerciseRequest = this.exercise ? draftOf(this.exercise) : emptyExerciseDraft()
  private readonly initial = formSnapshot(this.draft)

  constructor() {
    inject(DestroyRef).onDestroy(() => this.releasePreview())
  }

  async ngOnInit(): Promise<void> {
    try {
      const library = await firstValueFrom(this.api.exercises())
      this.others.set(library.filter(e => e.id !== this.exercise?.id).sort((a, b) => a.name.localeCompare(b.name, 'fr')))
    } catch { /* The variants stay as they are; saving still works. */ }
  }

  names(muscles: readonly string[]): string { return muscles.map(m => MUSCLES[m] ?? m).join(', ') }
  cycle(muscle: string): void {
    const next = cycleMuscle(this.draft.primaryMuscles, this.draft.secondaryMuscles, muscle)
    this.draft.primaryMuscles = next.primary
    this.draft.secondaryMuscles = next.secondary
  }
  /** The acronyms typed as one comma-separated text. */
  aliasText = (this.draft.aliases ?? []).join(', ')
  setAliases(text: string): void {
    this.aliasText = text
    this.draft.aliases = text.split(',').map(a => a.trim()).filter(Boolean)
  }
  toggleEquipment(code: string): void {
    this.draft.equipment = this.draft.equipment.includes(code) ? this.draft.equipment.filter(c => c !== code) : [...this.draft.equipment, code]
  }

  hasPhoto(): boolean { return !!this.preview() || (!!this.exercise?.hasImage && !this.removePhoto()) }
  dirty(): boolean { return hasChanges(this.initial, this.draft) || !!this.file || this.removePhoto() }

  pick(event: Event): void {
    const input = event.target as HTMLInputElement
    const file = input.files?.[0]
    input.value = ''
    if (!file) return
    this.releasePreview()
    this.file = file
    this.removePhoto.set(false)
    this.preview.set(URL.createObjectURL(file))
  }

  dropPhoto(): void {
    this.releasePreview()
    this.file = null
    this.removePhoto.set(!!this.exercise?.hasImage)
  }

  async save(): Promise<void> {
    if (this.busy()) return
    const request = exerciseRequest(this.draft)
    if (typeof request === 'string') { this.error.set(request); return }
    this.busy.set(true); this.error.set('')
    try {
      let exercise = await firstValueFrom(this.exercise ? this.api.updateExercise(this.exercise.id, request) : this.api.createExercise(request))
      if (this.file) exercise = await firstValueFrom(this.api.addExercisePhoto(exercise.id, this.file))
      this.ref.close({ exercise, message: this.exercise ? 'Exercice enregistré' : 'Exercice ajouté' })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }

  async archive(): Promise<void> {
    if (!this.exercise || this.busy()) return
    this.busy.set(true); this.error.set('')
    try {
      await firstValueFrom(this.api.archiveExercise(this.exercise.id))
      this.ref.close({ exercise: { ...this.exercise, isArchived: true }, message: `« ${this.exercise.name} » archivé` })
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }

  private releasePreview(): void {
    const url = this.preview()
    if (url) URL.revokeObjectURL(url)
    this.preview.set(null)
  }
}

function options<T extends string>(record: Readonly<Record<T, string>>): { value: T, label: string }[] {
  return (Object.entries(record) as [T, string][]).map(([value, label]) => ({ value, label }))
}

function draftOf(e: ExerciseDto): ExerciseRequest {
  return {
    name: e.name, instructions: e.instructions ?? '', measure: e.measure, defaultLoadKg: e.defaultLoadKg, perSide: e.perSide,
    kind: e.kind, contraction: e.contraction, level: e.level, atHome: e.atHome, atGym: e.atGym, equipment: [...e.equipment],
    primaryMuscles: [...e.primaryMuscles], secondaryMuscles: [...e.secondaryMuscles], indications: e.indications ?? '',
    precautions: e.precautions ?? '', homeAlternative: e.homeAlternative ?? '', videoUrl: e.videoUrl ?? '',
    aliases: [...(e.aliases ?? [])], rxStandard: e.rxStandard ?? '', scaling: e.scaling ?? '',
    easierExerciseId: e.easierExerciseId, harderExerciseId: e.harderExerciseId,
  }
}
