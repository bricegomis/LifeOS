import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { PlanningApiService } from './planning-api.service'
import type { WorkdayDto, WorkdayStatus } from './planning.models'
import { WORKDAY_CHOICES } from './workday-rules.ts'

export interface WorkdayDialogData { date: string, label: string, current: WorkdayDto | null }
/** The day's new status, or null once removed. */
export interface WorkdayDialogResult { workday: WorkdayDto | null }

/** The status of a day for the main profile (ADR 0039): office, remote, travel or off, with a note. Claude reads it before proposing. */
@Component({
  selector: 'app-workday-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="'Statut du ' + data.label" formId="workday-form" [busy]="busy()" [dirty]="dirty()" [error]="error()"
      [dangerLabel]="data.current ? 'Retirer le statut' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="workday-form" class="lo-form" (ngSubmit)="save()">
        <div class="lo-field-group">
          <span class="lo-field-label" id="workday-status">Ce jour-là</span>
          <mat-button-toggle-group name="status" aria-labelledby="workday-status" [(ngModel)]="status" hideSingleSelectionIndicator class="wrap">
            @for (c of choices; track c.status) { <mat-button-toggle [value]="c.status"><mat-icon [svgIcon]="c.icon" />{{ c.label }}</mat-button-toggle> }
          </mat-button-toggle-group>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Note (facultatif)</mat-label>
          <input matInput name="note" maxlength="200" placeholder="Ex. retour 14 h" [(ngModel)]="note" />
        </mat-form-field>
        <p class="lo-help">Claude le lit avant de proposer : un jour de télétravail, le midi se passe à la maison et le vélo taf n'a pas lieu d'être.
          Il te propose de retirer ce qui ne colle plus ; rien n'est supprimé tout seul.</p>
      </form>
    </app-editor-frame>
  `,
  styles: `.wrap { flex-wrap: wrap; }`,
})
export class WorkdayDialogComponent {
  private readonly api = inject(PlanningApiService)
  private readonly ref = inject<MatDialogRef<WorkdayDialogComponent, WorkdayDialogResult>>(MatDialogRef)
  readonly data = inject<WorkdayDialogData>(MAT_DIALOG_DATA)
  readonly choices = WORKDAY_CHOICES
  status: WorkdayStatus = this.data.current?.status ?? 'remote'
  note = this.data.current?.note ?? ''
  readonly busy = signal(false)
  readonly error = signal('')

  dirty(): boolean { return !this.data.current || this.status !== this.data.current.status || this.note.trim() !== (this.data.current.note ?? '') }

  async save(): Promise<void> {
    await this.run(async () => ({
      workday: await firstValueFrom(this.api.setWorkday({ date: this.data.date, status: this.status, note: this.note.trim() || null })),
    }))
  }

  async remove(): Promise<void> {
    const current = this.data.current
    if (!current) return
    await this.run(async () => { await firstValueFrom(this.api.deleteWorkday(current.id)); return { workday: null } })
  }

  private async run(action: () => Promise<WorkdayDialogResult>): Promise<void> {
    if (this.busy()) return
    this.busy.set(true); this.error.set('')
    try { this.ref.close(await action()) }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.busy.set(false) }
  }
}
