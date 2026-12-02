import { Component, inject, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { ExerciseImageComponent } from './exercise-image.component'
import { SportsApiService } from './sports-api.service'
import type { ExerciseDto, ExercisePhotoDto } from './sports.models'

const MAX_PHOTOS = 6

/**
 * The photos of an exercise (ADR 0028): up to six, in order, each with an optional caption; the first is the
 * thumbnail. Each change is saved at once; the page reloads the exercise once the window is closed.
 */
@Component({
  selector: 'app-exercise-photos-dialog',
  standalone: true,
  imports: [EditorFrameComponent, ExerciseImageComponent, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <app-editor-frame heading="Photos" cancelLabel="Fermer" [busy]="busy()" [error]="error()">
      <p class="lo-help">{{ exercise().photos.length }} / {{ max }} · la première sert de vignette. Chaque changement est enregistré tout de suite.</p>
      <div class="photos">
        @for (photo of exercise().photos; track photo.id; let i = $index, last = $last) {
          <div class="photo">
            <app-exercise-image [exerciseId]="exercise().id" [photoId]="photo.id" [size]="72" [alt]="photo.caption || 'Photo ' + (i + 1)" />
            <mat-form-field appearance="outline" subscriptSizing="dynamic">
              <mat-label>Légende</mat-label>
              <input matInput maxlength="60" [value]="photo.caption ?? ''" placeholder="Départ, arrivée…" (change)="caption(photo, $any($event.target).value)" />
            </mat-form-field>
            <button mat-icon-button type="button" [disabled]="busy() || i === 0" (click)="move(i, -1)" aria-label="Monter la photo" title="Monter">
              <mat-icon svgIcon="arrow_upward" /></button>
            <button mat-icon-button type="button" [disabled]="busy() || last" (click)="move(i, 1)" aria-label="Descendre la photo" title="Descendre">
              <mat-icon svgIcon="arrow_downward" /></button>
            <button mat-icon-button type="button" class="danger" [disabled]="busy()" (click)="remove(photo)" aria-label="Retirer la photo" title="Retirer">
              <mat-icon svgIcon="delete" /></button>
          </div>
        } @empty {
          <p class="lo-empty">Aucune photo.</p>
        }
      </div>
      @if (exercise().photos.length < max) {
        <button mat-stroked-button type="button" [disabled]="busy()" (click)="picker.click()"><mat-icon svgIcon="add_a_photo" />Ajouter une photo</button>
        <input #picker class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" (change)="add($event)" />
      }
    </app-editor-frame>
  `,
  styles: [`
    .photos { display: flex; flex-direction: column; gap: 8px; margin: 8px 0 12px; }
    .photo { display: grid; grid-template-columns: 72px minmax(0, 1fr) repeat(3, auto); gap: 4px 8px; align-items: center; }
    .danger { color: var(--mat-sys-error); }
  `],
})
export class ExercisePhotosDialogComponent {
  private readonly api = inject(SportsApiService)
  readonly max = MAX_PHOTOS
  readonly exercise = signal(inject<ExerciseDto>(MAT_DIALOG_DATA))
  readonly busy = signal(false)
  readonly error = signal('')

  add(event: Event): void {
    const input = event.target as HTMLInputElement
    const file = input.files?.[0]
    input.value = ''
    if (file) void this.run(this.api.addExercisePhoto(this.exercise().id, file))
  }

  caption(photo: ExercisePhotoDto, value: string): void {
    if ((photo.caption ?? '') === value.trim()) return
    void this.run(this.api.captionExercisePhoto(this.exercise().id, photo.id, value.trim() || null))
  }

  move(index: number, direction: 1 | -1): void {
    const ids = this.exercise().photos.map(photo => photo.id)
    ;[ids[index], ids[index + direction]] = [ids[index + direction]!, ids[index]!]
    void this.run(this.api.reorderExercisePhotos(this.exercise().id, ids))
  }

  remove(photo: ExercisePhotoDto): void { void this.run(this.api.removeExercisePhoto(this.exercise().id, photo.id)) }

  private async run(request: Observable<ExerciseDto>): Promise<void> {
    this.busy.set(true); this.error.set('')
    try { this.exercise.set(await firstValueFrom(request)) }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.busy.set(false) }
  }
}
