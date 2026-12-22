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
import type { KitchenEquipmentDto } from './needs.models'
import { clean } from './needs-rules'

/** Adds or edits a piece of the household's kitchen equipment, had or not had. */
@Component({
  selector: 'app-kitchen-equipment-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="equipment ? 'Modifier le matériel' : 'Ajouter du matériel'" formId="equipment-form"
      [saveLabel]="equipment ? 'Enregistrer' : 'Ajouter'" [busy]="busy()" [dirty]="dirty()" [error]="error()"
      [dangerLabel]="equipment ? 'Retirer' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="equipment-form" class="lo-form" (ngSubmit)="save()">
        <mat-form-field appearance="outline">
          <mat-label>Matériel</mat-label>
          <input matInput name="name" required maxlength="100" placeholder="Ex. Four à gaz, Congélateur, Micro-ondes" [(ngModel)]="values.name" />
        </mat-form-field>
        <div class="lo-field-group">
          <span class="lo-field-label" id="equipment-has">Au foyer</span>
          <mat-button-toggle-group name="has" aria-labelledby="equipment-has" [(ngModel)]="values.has" hideSingleSelectionIndicator class="wrap">
            <mat-button-toggle [value]="true"><mat-icon svgIcon="check_circle" />On l’a</mat-button-toggle>
            <mat-button-toggle [value]="false"><mat-icon svgIcon="block" />On ne l’a pas</mat-button-toggle>
          </mat-button-toggle-group>
          <p class="lo-help">Ce qui manque compte aussi : sans micro-ondes, Claude n’écrit pas d’étape qui en a besoin.</p>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Précision (facultatif)</mat-label>
          <input matInput name="detail" maxlength="300" placeholder="Ex. chauffe par le bas" [(ngModel)]="values.detail" />
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
})
export class KitchenEquipmentDialogComponent {
  private readonly api = inject(NeedsApiService)
  private readonly ref = inject<MatDialogRef<KitchenEquipmentDialogComponent, string>>(MatDialogRef)
  readonly equipment = inject<KitchenEquipmentDto | null>(MAT_DIALOG_DATA)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly values = { name: this.equipment?.name ?? '', has: this.equipment?.has ?? true, detail: this.equipment?.detail ?? '' }
  private readonly initial = formSnapshot(this.values)

  dirty(): boolean { return hasChanges(this.initial, this.values) }

  save(): Promise<void> {
    const name = this.values.name.trim()
    if (!name) { this.error.set('Indique le matériel.'); return Promise.resolve() }
    const request = { name, has: this.values.has, detail: clean(this.values.detail) }
    return runAndClose(this.busy, this.error, this.ref,
      () => this.equipment ? this.api.updateEquipment(this.equipment.id, request) : this.api.createEquipment(request),
      this.equipment ? 'Matériel enregistré' : 'Matériel ajouté')
  }

  remove(): Promise<void> {
    if (!this.equipment) return Promise.resolve()
    return runAndClose(this.busy, this.error, this.ref, () => this.api.deleteEquipment(this.equipment!.id), `« ${this.equipment.name} » retiré`)
  }
}
