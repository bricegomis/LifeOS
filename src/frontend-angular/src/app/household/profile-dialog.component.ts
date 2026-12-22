import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { MatSelectModule } from '@angular/material/select'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import type { MemberProfileDto } from '@/app/core/api/api.models'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'

/** `profile`: the profile to edit, null for a new one. */
export interface ProfileDialogData { profile: MemberProfileDto | null }

/** Creates or edits a household profile: displayed name, portion coefficient, optional sex and birth date. */
@Component({
  selector: 'app-profile-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule, MatSelectModule],
  template: `
    <app-editor-frame [heading]="profile ? 'Modifier le profil' : 'Ajouter un profil'" formId="profile-form" [saveLabel]="profile ? 'Enregistrer' : 'Ajouter'"
      [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="profile-form" class="lo-form" (ngSubmit)="save()">
        <mat-form-field appearance="outline">
          <mat-label>Nom affiché</mat-label>
          <input matInput name="profileName" required maxlength="200" [(ngModel)]="draft.displayName" />
        </mat-form-field>
        <mat-form-field appearance="outline" subscriptSizing="dynamic" class="short">
          <mat-label>Coefficient de portion</mat-label>
          <input matInput name="profileCoefficient" type="number" inputmode="decimal" min="0.01" max="100" step="any" required [(ngModel)]="draft.portionCoefficient" />
          <mat-hint>Suggère une portion, sans l’imposer. 1 = une portion adulte.</mat-hint>
        </mat-form-field>
        <mat-form-field appearance="outline" subscriptSizing="dynamic" class="short">
          <mat-label>Sexe</mat-label>
          <mat-select name="profileSex" [(ngModel)]="draft.sex">
            <mat-option [value]="null">Non renseigné</mat-option>
            <mat-option value="homme">Homme</mat-option>
            <mat-option value="femme">Femme</mat-option>
          </mat-select>
          <mat-hint>Pour les plages des analyses</mat-hint>
        </mat-form-field>
        <mat-form-field appearance="outline" subscriptSizing="dynamic" class="short">
          <mat-label>Date de naissance</mat-label>
          <input matInput name="profileBirthDate" type="date" [(ngModel)]="draft.birthDate" />
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
  styles: [`.short { max-width: 320px; }`],
})
export class ProfileDialogComponent {
  private readonly api = inject(LifeosApiService)
  private readonly ref = inject<MatDialogRef<ProfileDialogComponent, MemberProfileDto>>(MatDialogRef)
  readonly profile = inject<ProfileDialogData>(MAT_DIALOG_DATA).profile
  readonly busy = signal(false)
  readonly error = signal('')
  readonly draft: { displayName: string, portionCoefficient: number, sex: string | null, birthDate: string } = {
    displayName: this.profile?.displayName ?? '',
    portionCoefficient: this.profile?.portionCoefficient ?? 1,
    sex: this.profile?.sex ?? null,
    birthDate: this.profile?.birthDate ?? '',
  }
  private readonly initial = formSnapshot(this.draft)

  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  async save(): Promise<void> {
    if (this.busy()) return
    const displayName = this.draft.displayName.trim()
    const coefficient = Number(this.draft.portionCoefficient)
    if (!displayName || !Number.isFinite(coefficient) || coefficient < 0.01 || coefficient > 100) {
      this.error.set('Indique un nom et un coefficient entre 0,01 et 100.')
      return
    }
    const request = { displayName, portionCoefficient: coefficient, sex: this.draft.sex, birthDate: this.draft.birthDate || null }
    this.busy.set(true)
    this.error.set('')
    try {
      const saved = await firstValueFrom(this.profile
        ? this.api.put<MemberProfileDto>(`/households/profiles/${this.profile.id}`, request)
        : this.api.post<MemberProfileDto>('/households/profiles', request))
      this.ref.close(saved)
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.busy.set(false)
    }
  }
}
