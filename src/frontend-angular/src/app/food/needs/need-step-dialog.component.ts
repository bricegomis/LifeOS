import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { formatDate } from '../shared/format'
import { runAndClose } from './dialog-run'
import { NeedsApiService } from './needs-api.service'
import type { NeedRuleDto } from './needs.models'
import { clean } from './needs-rules'

/** Sets the next step of a reintroduction; the previous one stays in the journal. */
@Component({
  selector: 'app-need-step-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="'Changer de palier — ' + rule.subject" formId="need-step-form" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="need-step-form" class="lo-form" (ngSubmit)="save()">
        <div class="lo-field-group">
          <span class="lo-field-label">Palier actuel{{ rule.stepSince ? ' depuis le ' + date(rule.stepSince) : '' }}</span>
          <strong>{{ rule.step }}</strong>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Nouveau palier</mat-label>
          <input matInput name="step" required maxlength="300" placeholder="Ex. lentilles corail, 60 g crues" [(ngModel)]="step" />
          <mat-hint>Les essais comptent de nouveau à partir d’aujourd’hui.</mat-hint>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
})
export class NeedStepDialogComponent {
  private readonly api = inject(NeedsApiService)
  private readonly ref = inject<MatDialogRef<NeedStepDialogComponent, string>>(MatDialogRef)
  readonly rule = inject<NeedRuleDto>(MAT_DIALOG_DATA)
  readonly busy = signal(false)
  readonly error = signal('')
  step = ''
  readonly date = formatDate

  dirty(): boolean { return this.step.trim() !== '' }

  save(): Promise<void> {
    const step = clean(this.step)
    if (!step) { this.error.set('Indique le nouveau palier.'); return Promise.resolve() }
    return runAndClose(this.busy, this.error, this.ref, () => this.api.changeStep(this.rule.id, step), 'Palier changé')
  }
}
