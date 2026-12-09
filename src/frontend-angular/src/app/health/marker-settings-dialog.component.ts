import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { HealthApiService } from './health-api.service'
import { frequencyLabel, markerSettingsRequest, rangeLabel, settingsDraftOf } from './marker-rules'
import type { MarkerDto } from './health.models'

export interface MarkerSettingsDialogData { marker: MarkerDto }

/**
 * The personal settings of a common marker (ADR 0033): a target replacing the catalogue's, with why, and a frequency;
 * empty = the catalogue's. The rest comes from the shared catalogue and is not edited here. Following stops from here.
 */
@Component({
  selector: 'app-marker-settings-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <app-editor-frame heading="Mes réglages" formId="marker-settings-form" saveLabel="Enregistrer" [busy]="busy()" [dirty]="dirty()" [error]="error()"
      [dangerLabel]="data.marker.followed ? 'Ne plus suivre' : ''" dangerIcon="block" (danger)="unfollow()">
      <form id="marker-settings-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-muted">« {{ data.marker.name }} » vient du catalogue commun. Tu peux remplacer sa cible et sa fréquence pour toi seul.</p>
        <div class="lo-field-group">
          <span class="lo-field-label">Ta cible personnelle ({{ data.marker.unit }}) ; vide = celle du catalogue{{ catalogTarget ? ' (' + catalogTarget + ')' : '' }}</span>
          <div class="lo-form-row">
            <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Min</mat-label><input matInput name="targetMin" inputmode="decimal" [(ngModel)]="draft.targetMin" /></mat-form-field>
            <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Max</mat-label><input matInput name="targetMax" inputmode="decimal" [(ngModel)]="draft.targetMax" /></mat-form-field>
          </div>
        </div>
        @if (draft.targetMin.trim() || draft.targetMax.trim()) {
          <mat-form-field appearance="outline"><mat-label>Pourquoi cette cible</mat-label>
            <input matInput name="reason" maxlength="200" placeholder="Ex. cible de mon cardiologue" [(ngModel)]="draft.targetReason" /></mat-form-field>
        }
        <div class="lo-field-group">
          <span class="lo-field-label">À refaire</span>
          <div class="lo-chips" role="group" aria-label="À refaire">
            @for (f of frequencies; track f.label) {
              <button type="button" class="lo-filter-chip" [class.is-on]="draft.frequencyMonths === f.value" [attr.aria-pressed]="draft.frequencyMonths === f.value"
                (click)="draft.frequencyMonths = f.value">@if (draft.frequencyMonths === f.value) { <mat-icon svgIcon="check" /> }{{ f.label }}</button>
            }
          </div>
        </div>
      </form>
    </app-editor-frame>
  `,
})
export class MarkerSettingsDialogComponent {
  private readonly api = inject(HealthApiService)
  private readonly ref = inject<MatDialogRef<MarkerSettingsDialogComponent, string>>(MatDialogRef)
  readonly data = inject<MarkerSettingsDialogData>(MAT_DIALOG_DATA)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly draft = settingsDraftOf(this.data.marker)
  private readonly initial = formSnapshot(this.draft)
  readonly catalogTarget = this.data.marker.targetOrigin === 'catalog' ? rangeLabel(this.data.marker.targetMin, this.data.marker.targetMax, this.data.marker.unit) : ''
  readonly frequencies: { value: number | null, label: string }[] = [
    { value: null, label: `Celle du catalogue${this.data.marker.personalFrequencyMonths === null ? ' : ' + frequencyLabel(this.data.marker.frequencyMonths).toLocaleLowerCase('fr') : ''}` },
    { value: 0, label: 'Une fois' }, { value: 3, label: 'Tous les 3 mois' }, { value: 6, label: 'Tous les 6 mois' },
    { value: 12, label: 'Tous les ans' }, { value: 24, label: 'Tous les 2 ans' }]

  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  async save(): Promise<void> {
    if (this.busy()) return
    const request = markerSettingsRequest(this.draft)
    if (typeof request === 'string') { this.error.set(request); return }
    this.busy.set(true); this.error.set('')
    try { await firstValueFrom(this.api.markerSettings(this.data.marker.id, request)); this.ref.close('Réglages enregistrés') }
    catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false) }
  }

  async unfollow(): Promise<void> {
    if (this.busy()) return
    this.busy.set(true)
    try { await firstValueFrom(this.api.followMarker(this.data.marker.id, false)); this.ref.close('Marqueur plus suivi ; il reste dans le catalogue') }
    catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false) }
  }
}
