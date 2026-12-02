import { Component, inject, OnInit, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { MatRadioModule } from '@angular/material/radio'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { daysLabel, draftFromRoutine, measureUnit, newLine, routineRequest } from './routine-format'
import { SportsApiService } from './sports-api.service'
import type { ExerciseDto, RoutineDto } from './sports.models'

/**
 * Adds an exercise at the end of a routine (ADR 0028) with its sets, value and load; the change applies from today
 * (ADR 0014). Routines that already hold it cannot be picked.
 */
@Component({
  selector: 'app-exercise-routine-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatRadioModule, SkeletonComponent],
  template: `
    <app-editor-frame heading="Ajouter à une routine" formId="exercise-routine-form" saveLabel="Ajouter" [busy]="busy()" [dirty]="!!routineId"
      [error]="error()">
      <form id="exercise-routine-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-muted">{{ exercise.name }}</p>
        @if (!routines()) {
          <app-skeleton [rows]="3" />
        } @else if (routines()!.length) {
          <mat-radio-group name="routine" class="routines" [(ngModel)]="routineId" aria-label="Routine">
            @for (routine of routines(); track routine.id) {
              @let has = holds(routine);
              <mat-radio-button [value]="routine.id" [disabled]="has">
                <span class="routine"><strong>{{ routine.name }}</strong>
                  <span class="lo-muted">{{ has ? 'Déjà dans cette routine' : daysLabel(routine.days) + ' · ' + routine.lines.length + ' exercices' }}</span></span>
              </mat-radio-button>
            }
          </mat-radio-group>
        } @else {
          <p class="lo-empty">Aucune routine. Crée-en une depuis la page Routines.</p>
        }
        <div class="targets">
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Séries</mat-label>
            <input matInput type="number" name="sets" min="1" max="20" step="1" inputmode="numeric" [(ngModel)]="sets" />
          </mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>{{ exercise.perSide ? 'Par côté' : 'Par série' }} ({{ unit }})</mat-label>
            <input matInput type="number" name="target" min="1" max="10000" step="1" inputmode="numeric" [(ngModel)]="target" />
          </mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Charge (kg)</mat-label>
            <input matInput type="number" name="load" min="0" max="500" step="0.5" inputmode="decimal" placeholder="Poids du corps" [(ngModel)]="loadKg" />
          </mat-form-field>
        </div>
        <span class="lo-help">Vaut à partir d’aujourd’hui ; les jours passés gardent la routine d’alors.</span>
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .routines { display: flex; flex-direction: column; gap: 4px; }
    .routine { display: flex; flex-direction: column; }
    .targets { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
    @media (max-width: 600px) { .targets { grid-template-columns: minmax(0, 1fr); } }
  `],
})
export class ExerciseRoutineDialogComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly ref = inject<MatDialogRef<ExerciseRoutineDialogComponent, RoutineDto>>(MatDialogRef)
  readonly exercise = inject<ExerciseDto>(MAT_DIALOG_DATA)
  readonly daysLabel = daysLabel
  readonly unit = measureUnit(this.exercise.measure)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly routines = signal<RoutineDto[] | null>(null)
  routineId = ''
  private readonly line = newLine(this.exercise)
  sets: number | null = 2
  target: number | null = this.line.target
  loadKg: number | null = this.line.loadKg

  async ngOnInit(): Promise<void> {
    try {
      this.routines.set((await firstValueFrom(this.api.routines())).map(report => report.routine))
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.routines.set([])
    }
  }

  holds(routine: RoutineDto): boolean { return routine.lines.some(line => line.exerciseId === this.exercise.id) }

  async save(): Promise<void> {
    const routine = this.routines()?.find(item => item.id === this.routineId)
    if (!routine) { this.error.set('Choisis une routine.'); return }
    const draft = draftFromRoutine(routine)
    draft.lines.push({ exerciseId: this.exercise.id, sets: this.sets, target: this.target, loadKg: this.loadKg })
    const known = [...routine.lines.map(line => ({ id: line.exerciseId, name: line.exerciseName, measure: line.measure } as ExerciseDto)), this.exercise]
    const request = routineRequest(draft, known)
    if (typeof request === 'string') { this.error.set(request); return }
    this.busy.set(true); this.error.set('')
    try {
      this.ref.close((await firstValueFrom(this.api.updateRoutine(routine.id, request))).routine)
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }
}
