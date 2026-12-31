import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSelectModule } from '@angular/material/select'
import { MatSlideToggleModule } from '@angular/material/slide-toggle'
import { Router } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { minutesOf } from './planner-rules'
import { PlanningApiService } from './planning-api.service'
import type { PlannedTaskDto } from './planning.models'
import { REMIND_CHOICES } from './session-rules'
import { calendarLine, taskDraft, taskDurations, taskFields } from './task-rules'

export interface TaskDialogData {
  /** An open todo, or null to add one. */
  task: PlannedTaskDto | null
  date: string
  /** Minutes since midnight; null for the strip of the day. */
  start: number | null
  duration: number | null
  /** The time offered to a task without one. */
  suggested: number
  /** What a task at this day and time would overlap, « le repas « … » (12:30–13:30) »; empty when nothing. */
  overlaps: (date: string, start: number, duration: number | null) => string
}
export interface TaskDialogResult { message: string }

/**
 * A todo of the Semainier (ADR 0050): title, day, time or not, duration, « Me prévenir » and « Privé ». It is written in Tasks;
 * notes, sub-tasks, priority and project stay as they are and are changed on the todo's page.
 */
@Component({
  selector: 'app-task-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule, MatSlideToggleModule],
  template: `
    <app-editor-frame [heading]="task ? 'Modifier la tâche' : 'Ajouter une tâche'" formId="task-form" [saveLabel]="task ? 'Enregistrer' : 'Ajouter'"
      [busy]="busy()" [dirty]="dirty()" [error]="error()" [dangerLabel]="task ? 'Abandonner la tâche' : ''" dangerIcon="block" (danger)="abandon()">
      <form id="task-form" class="lo-form" (ngSubmit)="save()">
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Titre</mat-label>
          <input matInput name="title" required maxlength="200" placeholder="Ex. Laverie" [(ngModel)]="draft.title" />
        </mat-form-field>
        <mat-slide-toggle name="timed" [(ngModel)]="draft.timed">À une heure précise</mat-slide-toggle>
        <div class="lo-form-row">
          <mat-form-field appearance="outline" subscriptSizing="dynamic" class="grow">
            <mat-label>Jour</mat-label>
            <input matInput type="date" name="date" required [(ngModel)]="draft.date" />
          </mat-form-field>
          @if (draft.timed) {
            <mat-form-field appearance="outline" subscriptSizing="dynamic" class="time">
              <mat-label>Début</mat-label>
              <input matInput type="time" name="start" required [(ngModel)]="draft.start" />
            </mat-form-field>
          }
          <mat-form-field appearance="outline" subscriptSizing="dynamic" class="duration">
            <mat-label>Durée</mat-label>
            <mat-select name="duration" [(ngModel)]="draft.duration">
              @for (d of durations; track d.value) { <mat-option [value]="d.value">{{ d.label }}</mat-option> }
            </mat-select>
          </mat-form-field>
        </div>
        @if (overlap(); as text) { <p class="lo-notice warn"><mat-icon svgIcon="warning" />Cette tâche chevauche {{ text }}.</p> }
        @if (draft.timed) {
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Me prévenir</mat-label>
            <mat-select name="remind" [(ngModel)]="draft.remind">
              @for (r of reminds; track r.id) { <mat-option [value]="r.id">{{ r.label }}</mat-option> }
            </mat-select>
          </mat-form-field>
          <mat-slide-toggle name="private" [(ngModel)]="draft.isPrivate">Privé</mat-slide-toggle>
        }
        <p class="lo-help">{{ calendar() }}</p>
        @if (task) {
          <button mat-button type="button" class="more" (click)="openTodo()"><mat-icon svgIcon="open_in_new" />Notes, sous-tâches, projet</button>
        }
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .grow { flex: 1 1 170px; }
    .time { max-width: 150px; }
    .duration { max-width: 160px; }
    .lo-help { margin: 0; }
    .more { align-self: flex-start; }
    .warn { display: flex; align-items: center; gap: 12px; }
    .warn mat-icon { flex: none; }
  `],
})
export class TaskDialogComponent {
  private readonly api = inject(PlanningApiService)
  private readonly router = inject(Router)
  private readonly ref = inject<MatDialogRef<TaskDialogComponent, TaskDialogResult>>(MatDialogRef)
  private readonly data = inject<TaskDialogData>(MAT_DIALOG_DATA)
  readonly task = this.data.task
  readonly draft = taskDraft(this.task, this.data.date, this.data.start, this.data.duration, this.data.suggested)
  readonly durations = taskDurations(this.draft.duration)
  readonly reminds = REMIND_CHOICES
  readonly busy = signal(false)
  readonly error = signal('')
  private readonly initial = formSnapshot(this.draft)

  dirty(): boolean { return hasChanges(this.initial, this.draft) }
  calendar(): string { return calendarLine(this.draft) }
  overlap(): string {
    return this.draft.timed && this.draft.start ? this.data.overlaps(this.draft.date, minutesOf(this.draft.start), this.draft.duration) : ''
  }

  async save(): Promise<void> {
    if (this.busy()) return
    const fields = taskFields(this.draft)
    if (typeof fields === 'string') { this.error.set(fields); return }
    await this.run(async () => {
      await firstValueFrom(this.task ? this.api.updateTodo(this.task.id, fields) : this.api.createTodo(fields))
      return this.task ? 'Tâche enregistrée' : 'Tâche ajoutée'
    })
  }

  async abandon(): Promise<void> {
    await this.run(async () => { await firstValueFrom(this.api.abandonTodo(this.task!.id)); return `« ${this.task!.title} » abandonnée` })
  }

  openTodo(): void {
    this.ref.close()
    void this.router.navigate(['/tasks/todo', this.task!.id])
  }

  private async run(action: () => Promise<string>): Promise<void> {
    if (this.busy()) return
    this.busy.set(true); this.error.set('')
    try { this.ref.close({ message: await action() }) }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.busy.set(false) }
  }
}
