import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSelectModule } from '@angular/material/select'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { plural } from '@/app/shared/plural'
import { BudgetApiService } from './budget-api.service'
import { bulkRuleOf, euro, lineGroups, movedCount } from './budget-rules'
import type { BudgetBulkClassifyResultDto, BudgetLineDto, BudgetOperationDto } from './budget.models'

/** `operations`: the rows of the list on screen; `query`: the search that gathered them. */
export interface BulkClassifyDialogData { operations: BudgetOperationDto[], lines: BudgetLineDto[], query: string }
export type BulkClassifyOutcome = BudgetBulkClassifyResultDto & { lineName: string }

/** Puts every operation of the list in one line at once (ADR 0020), with an optional rule for the next imports. */
@Component({
  selector: 'app-bulk-classify-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule],
  template: `
    <app-editor-frame [heading]="'Ranger ' + plural(operations.length, 'opération')" formId="bulk-classify-form" saveLabel="Ranger" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="bulk-classify-form" class="lo-form" (ngSubmit)="save()">
        <div class="lo-card summary">
          @for (o of operations.slice(0, 3); track o.id) { <span class="label">{{ o.label }}</span> }
          <span class="lo-muted">{{ operations.length > 3 ? 'et ' + plural(operations.length - 3, 'autre') + ' · ' : '' }}<strong>{{ euro(total, true) }}</strong> au total</span>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Ligne</mat-label>
          <mat-select name="line" [(ngModel)]="draft.lineId" required>
            @for (group of groups; track group.name) {
              <mat-optgroup [label]="group.name">
                @for (l of group.lines; track l.id) { <mat-option [value]="l.id">{{ l.name }}</mat-option> }
              </mat-optgroup>
            }
          </mat-select>
        </mat-form-field>
        @if (moved(); as n) { <p class="lo-notice" role="status">{{ n > 1 ? n + ' opérations déjà rangées ailleurs changeront' : 'Une opération déjà rangée ailleurs changera' }} de ligne.</p> }
        @if (judgement) {
          <p class="lo-help">Pas de règle ici : ces libellés cachent des achats de toute nature ou une personne.</p>
        } @else {
          <div class="lo-field-group">
            <span class="lo-field-label">Créer une règle pour les prochaines fois</span>
            <div class="lo-chips" role="group" aria-label="Créer une règle">
              @for (c of [true, false]; track c) {
                <button type="button" class="lo-filter-chip" [class.is-on]="draft.makeRule === c" [attr.aria-pressed]="draft.makeRule === c" (click)="draft.makeRule = c">
                  @if (draft.makeRule === c) { <mat-icon svgIcon="check" /> }{{ c ? 'Oui' : 'Non' }}</button>
              }
            </div>
          </div>
          @if (draft.makeRule) {
            <mat-form-field appearance="outline">
              <mat-label>Libellé contient</mat-label>
              <input matInput name="ruleText" maxlength="100" [(ngModel)]="draft.ruleText" />
              <mat-hint>Les autres opérations non classées qui correspondent seront rangées aussi.</mat-hint>
            </mat-form-field>
          }
        }
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .summary { display: flex; flex-direction: column; gap: 4px; padding: 12px 16px; }
    .label { font: var(--mat-sys-body-medium); overflow-wrap: anywhere; }
  `],
})
export class BulkClassifyDialogComponent {
  private readonly api = inject(BudgetApiService)
  private readonly ref = inject<MatDialogRef<BulkClassifyDialogComponent, BulkClassifyOutcome>>(MatDialogRef)
  private readonly data = inject<BulkClassifyDialogData>(MAT_DIALOG_DATA)
  readonly operations = this.data.operations
  readonly total = this.operations.reduce((t, o) => t + o.amount, 0)
  readonly groups = lineGroups(this.data.lines, this.operations)
  readonly plural = plural
  readonly euro = euro
  private readonly rule = bulkRuleOf(this.data.query, this.operations)
  readonly judgement = this.rule.judgement
  readonly busy = signal(false)
  readonly error = signal('')
  readonly draft = { lineId: '', makeRule: this.rule.make, ruleText: this.rule.text }
  private readonly initial = formSnapshot(this.draft)

  moved(): number { return movedCount(this.operations, this.draft.lineId) }
  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  async save(): Promise<void> {
    if (this.busy()) return
    if (!this.draft.lineId) { this.error.set('Choisis une ligne.'); return }
    const ruleText = !this.judgement && this.draft.makeRule && this.draft.ruleText.trim() ? this.draft.ruleText.trim() : null
    this.busy.set(true); this.error.set('')
    try {
      const result = await firstValueFrom(this.api.classifyMany(this.operations.map(o => o.id), this.draft.lineId, ruleText))
      this.ref.close({ ...result, lineName: this.data.lines.find(l => l.id === this.draft.lineId)?.name ?? '' })
    } catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false) }
  }
}
