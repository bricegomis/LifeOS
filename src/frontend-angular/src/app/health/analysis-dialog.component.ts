import { Component, computed, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { MatSelectModule } from '@angular/material/select'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { HealthApiService } from './health-api.service'
import { analysisValueDraft, analysisValues, type AnalysisValueDraft, rangeLabel } from './marker-rules'
import type { AnalysisDto, MarkerDto } from './health.models'

export interface AnalysisDialogData { analysis: AnalysisDto | null, markers: MarkerDto[], today: string, documentId?: string | null }

/**
 * Enters an analysis (ADR 0018, ADR 0033): day, laboratory, notes and one value per marker measured, in the unit of the
 * report (one the marker accepts) with the report's range if typed; empty fields are not measured. The followed markers are
 * listed, another one is added from the list. Claude can fill it from the document. Deleted from here.
 */
@Component({
  selector: 'app-analysis-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule, MatSelectModule],
  template: `
    <app-editor-frame [heading]="data.analysis ? 'Modifier l’analyse' : 'Ajouter une analyse'" formId="analysis-form" saveLabel="Enregistrer"
      [busy]="busy()" [dirty]="true" [error]="error()" [dangerLabel]="data.analysis ? 'Supprimer l’analyse' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="analysis-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-muted">Laisse vides les marqueurs non mesurés. Claude peut aussi lire le document et remplir ces valeurs.</p>
        <div class="lo-form-row">
          <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Date du prélèvement</mat-label>
            <input matInput type="date" name="day" required [max]="data.today" [(ngModel)]="day" /></mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Laboratoire</mat-label>
            <input matInput name="lab" maxlength="100" placeholder="Ex. Cerballiance" [(ngModel)]="laboratory" /></mat-form-field>
        </div>
        @for (m of shown(); track m.id) {
          <fieldset class="marker">
            <legend class="lo-field-label">{{ m.name }}</legend>
            <div class="lo-form-row">
              <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Valeur</mat-label>
                <input matInput [name]="'v' + m.id" inputmode="decimal" [(ngModel)]="values[m.id]!.value" />
                <mat-hint>Labo {{ range(m.labMin, m.labMax, m.unit) }} · cible {{ range(m.targetMin, m.targetMax, m.unit) }}</mat-hint></mat-form-field>
              @if (m.units.length > 1) {
                <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Unité du compte rendu</mat-label>
                  <mat-select [name]="'u' + m.id" [(ngModel)]="values[m.id]!.unit">
                    @for (u of m.units; track u) { <mat-option [value]="u">{{ u }}</mat-option> }
                  </mat-select></mat-form-field>
              } @else {
                <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Unité</mat-label>
                  <input matInput [name]="'u' + m.id" [value]="m.unit" disabled /></mat-form-field>
              }
            </div>
            <div class="lo-form-row">
              <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Plage du compte rendu, min</mat-label>
                <input matInput [name]="'lmin' + m.id" inputmode="decimal" [(ngModel)]="values[m.id]!.labMin" /></mat-form-field>
              <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Plage du compte rendu, max</mat-label>
                <input matInput [name]="'lmax' + m.id" inputmode="decimal" [(ngModel)]="values[m.id]!.labMax" /></mat-form-field>
            </div>
          </fieldset>
        } @empty {
          <p class="lo-notice">Aucun marqueur suivi : ajoutes-en un ci-dessous.</p>
        }
        @if (others().length) {
          <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Ajouter un marqueur</mat-label>
            <mat-select name="add" [ngModel]="null" (ngModelChange)="add($event)">
              @for (m of others(); track m.id) { <mat-option [value]="m.id">{{ m.name }}{{ m.kind === 'common' && !m.followed ? ' (non suivi)' : '' }}</mat-option> }
            </mat-select></mat-form-field>
        }
        <mat-form-field appearance="outline"><mat-label>Notes</mat-label><textarea matInput name="notes" rows="2" maxlength="2000" [(ngModel)]="notes"></textarea></mat-form-field>
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .marker { display: grid; gap: 8px; margin: 0; padding: 12px; border: 1px solid var(--mat-sys-outline-variant); border-radius: 12px; }
    .marker legend { padding: 0 4px; }
  `],
})
export class AnalysisDialogComponent {
  private readonly api = inject(HealthApiService)
  private readonly ref = inject<MatDialogRef<AnalysisDialogComponent, string>>(MatDialogRef)
  readonly data = inject<AnalysisDialogData>(MAT_DIALOG_DATA)
  private readonly listed = signal<string[]>(this.data.markers
    .filter(m => (m.kind === 'common' ? m.followed : !m.isArchived) || this.data.analysis?.values.some(v => v.markerId === m.id))
    .map(m => m.id))
  readonly shown = computed(() => this.listed().map(id => this.data.markers.find(m => m.id === id)!))
  readonly others = computed(() => this.data.markers.filter(m => !this.listed().includes(m.id) && !(m.kind === 'own' && m.isArchived)))
  readonly range = rangeLabel
  readonly busy = signal(false)
  readonly error = signal('')
  day = this.data.analysis?.day ?? this.data.today
  laboratory = this.data.analysis?.laboratory ?? ''
  notes = this.data.analysis?.notes ?? ''
  readonly values: Record<string, AnalysisValueDraft> = Object.fromEntries(this.data.markers.map(m =>
    [m.id, analysisValueDraft(m, this.data.analysis?.values.find(v => v.markerId === m.id))]))

  add(id: string | null): void {
    if (id && !this.listed().includes(id)) this.listed.update(ids => [...ids, id])
  }

  async save(): Promise<void> {
    if (this.busy()) return
    const values = analysisValues(Object.fromEntries(this.listed().map(id => [id, this.values[id]!])))
    if (typeof values === 'string') { this.error.set(values); return }
    const request = { day: this.day || null, laboratory: this.laboratory.trim() || null, notes: this.notes.trim() || null,
      documentId: this.data.analysis?.documentId ?? this.data.documentId ?? null, values }
    this.busy.set(true); this.error.set('')
    try {
      await firstValueFrom(this.data.analysis ? this.api.updateAnalysis(this.data.analysis.id, request) : this.api.createAnalysis(request))
      this.ref.close(`Analyse enregistrée : ${values.length} valeur${values.length > 1 ? 's' : ''}`)
    } catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false) }
  }

  async remove(): Promise<void> {
    if (!this.data.analysis || this.busy()) return
    this.busy.set(true)
    try { await firstValueFrom(this.api.removeAnalysis(this.data.analysis.id)); this.ref.close('Analyse supprimée') }
    catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false) }
  }
}
