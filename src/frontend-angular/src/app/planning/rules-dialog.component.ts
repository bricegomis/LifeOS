import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { PlanningApiService } from './planning-api.service'

/** The planner rules (ADR 0035): a free text Claude reads before proposing and may change; the app checks nothing. */
@Component({
  selector: 'app-rules-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-editor-frame heading="Règles du semainier" formId="rules-form" [busy]="busy()" [dirty]="text !== initial" [error]="error()">
      <form id="rules-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-help">Tes routines, fréquences et habitudes, en texte libre. Claude les lit avant de proposer et dit quand il s’en écarte.</p>
        <mat-form-field appearance="outline">
          <mat-label>Règles</mat-label>
          <textarea matInput name="text" rows="10" maxlength="8000" [(ngModel)]="text"
            placeholder="Ex. mardi soir : burger féroce&#10;sardines 3 midis au travail"></textarea>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
})
export class RulesDialogComponent {
  private readonly api = inject(PlanningApiService)
  private readonly ref = inject<MatDialogRef<RulesDialogComponent, string>>(MatDialogRef)
  readonly initial = inject<string>(MAT_DIALOG_DATA)
  text = this.initial
  readonly busy = signal(false)
  readonly error = signal('')

  async save(): Promise<void> {
    this.busy.set(true); this.error.set('')
    try { this.ref.close((await firstValueFrom(this.api.writeRules(this.text))).text) }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.busy.set(false) }
  }
}
