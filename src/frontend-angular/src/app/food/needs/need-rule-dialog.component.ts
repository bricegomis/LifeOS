import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { runAndClose } from './dialog-run'
import { NeedsApiService } from './needs-api.service'
import type { NeedLevel, NeedRuleDto } from './needs.models'
import { clean, NEED_LEVELS } from './needs-rules'

export interface NeedRuleDialogData { profileId: string, profileName: string, rule: NeedRuleDto | null }

/** Adds or edits a need of one profile; a need becoming « Réintroduire » asks for its first step. Returns a snack bar message. */
@Component({
  selector: 'app-need-rule-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="rule ? 'Modifier la règle' : 'Ajouter une règle pour ' + data.profileName" formId="need-rule-form"
      [saveLabel]="rule ? 'Enregistrer' : 'Ajouter'" [busy]="busy()" [dirty]="dirty()" [error]="error()"
      [dangerLabel]="rule ? 'Supprimer' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="need-rule-form" class="lo-form" (ngSubmit)="save()">
        <mat-form-field appearance="outline">
          <mat-label>Sujet</mat-label>
          <input matInput name="subject" required maxlength="100" placeholder="Ex. Gluten, Caséine A1, Légumineuses" [(ngModel)]="values.subject" />
        </mat-form-field>
        <div class="lo-field-group">
          <span class="lo-field-label" id="need-level">Niveau</span>
          <mat-button-toggle-group name="level" aria-labelledby="need-level" [(ngModel)]="values.level" hideSingleSelectionIndicator class="wrap">
            @for (l of levels; track l.value) { <mat-button-toggle [value]="l.value"><mat-icon [svgIcon]="l.icon" />{{ l.label }}</mat-button-toggle> }
          </mat-button-toggle-group>
          <p class="lo-help">{{ help() }}</p>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Précision (facultatif)</mat-label>
          <input matInput name="detail" maxlength="300" placeholder="Ex. préférer chèvre et brebis" [(ngModel)]="values.detail" />
        </mat-form-field>
        @if (asksStep()) {
          <mat-form-field appearance="outline">
            <mat-label>Palier actuel</mat-label>
            <input matInput name="step" required maxlength="300" placeholder="Ex. lentilles corail, 40 g crues, 2 fois par semaine" [(ngModel)]="values.step" />
            <mat-hint>La portion et le rythme que tu testes en ce moment.</mat-hint>
          </mat-form-field>
        } @else if (rule?.level === 'reintroduce' && values.level !== 'reintroduce') {
          <p class="lo-help">Le palier et le journal d’essais sont gardés.</p>
        }
      </form>
    </app-editor-frame>
  `,
})
export class NeedRuleDialogComponent {
  private readonly api = inject(NeedsApiService)
  private readonly ref = inject<MatDialogRef<NeedRuleDialogComponent, string>>(MatDialogRef)
  readonly data = inject<NeedRuleDialogData>(MAT_DIALOG_DATA)
  readonly rule = this.data.rule
  readonly levels = NEED_LEVELS
  readonly busy = signal(false)
  readonly error = signal('')
  readonly values: { subject: string, level: NeedLevel, detail: string, step: string } = {
    subject: this.rule?.subject ?? '', level: this.rule?.level ?? 'avoid', detail: this.rule?.detail ?? '', step: '',
  }
  private readonly initial = formSnapshot(this.values)

  dirty(): boolean { return hasChanges(this.initial, this.values) }
  help(): string { return NEED_LEVELS.find(l => l.value === this.values.level)?.help ?? '' }
  /** A step is asked when the need becomes a reintroduction without a step yet (the API keeps an existing one). */
  asksStep(): boolean { return this.values.level === 'reintroduce' && !this.rule?.step }

  save(): Promise<void> {
    const subject = this.values.subject.trim()
    if (!subject) { this.error.set('Indique le sujet.'); return Promise.resolve() }
    const step = this.asksStep() ? clean(this.values.step) : null
    if (this.asksStep() && !step) { this.error.set('Indique le palier actuel.'); return Promise.resolve() }
    const request = { subject, level: this.values.level, detail: clean(this.values.detail), step }
    return runAndClose(this.busy, this.error, this.ref,
      () => this.rule ? this.api.updateRule(this.rule.id, request) : this.api.createRule({ ...request, profileId: this.data.profileId }),
      this.rule ? 'Règle enregistrée' : 'Règle ajoutée')
  }

  remove(): Promise<void> {
    if (!this.rule) return Promise.resolve()
    return runAndClose(this.busy, this.error, this.ref, () => this.api.deleteRule(this.rule!.id), `« ${this.rule.subject} » supprimé`)
  }
}
