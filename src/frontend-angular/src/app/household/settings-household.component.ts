import { Component, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import type { MemberProfileDto } from '@/app/core/api/api.models'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { ProfileDialogComponent, type ProfileDialogData } from './profile-dialog.component'
import { SettingsSummaryService } from './settings-summary.service'

/** Paramètres › Foyer: the household's profiles, their portion coefficient, sex and birth date (ADR 0033). */
@Component({
  selector: 'app-settings-household',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, SkeletonComponent],
  template: `
    <section class="lo-panel" aria-labelledby="profiles-title">
      <div class="lo-page-title">
        <h2 id="profiles-title">Profils du foyer</h2>
        <p class="lo-muted">Chaque personne donne ses avis. Le coefficient suggère une portion, sans l’imposer. Un profil peut représenter un enfant sans compte.</p>
      </div>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (!loaded()) {
        <app-skeleton [rows]="3" />
      } @else if (profiles().length) {
        <div class="lo-list">
          @for (profile of profiles(); track profile.id) {
            <div class="lo-row">
              <div class="lo-row-main">
                <span class="lo-lead-icon" aria-hidden="true"><mat-icon svgIcon="person" /></span>
                <span class="lo-row-text"><span class="lo-row-title">{{ profile.displayName }}</span>
                  <span class="lo-row-sub">Coefficient de portion : {{ profile.portionCoefficient }}{{ profile.sex ? ' · ' + profile.sex : '' }}{{ profile.birthDate ? ' · né·e le ' + profile.birthDate.split('-').reverse().join('/') : '' }}</span></span>
              </div>
              <span class="lo-row-action">
                <button mat-icon-button type="button" [disabled]="busy()" (click)="openProfile(profile)"
                  [attr.aria-label]="'Modifier ' + profile.displayName" title="Modifier"><mat-icon svgIcon="edit" /></button>
                <button mat-icon-button type="button" [disabled]="busy()" (click)="deleteProfile(profile)"
                  [attr.aria-label]="'Supprimer ' + profile.displayName" title="Supprimer"><mat-icon svgIcon="delete" /></button>
              </span>
            </div>
          }
        </div>
      } @else {
        <p class="lo-muted">Aucun profil. Ajoute les personnes du foyer pour saisir leurs avis.</p>
      }
      <div class="lo-actions">
        <button mat-stroked-button type="button" [disabled]="busy()" (click)="openProfile(null)"><mat-icon svgIcon="add" />Ajouter un profil</button>
      </div>
    </section>
  `,
  styles: [`
    .lo-panel h2 { margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
    .lo-row-action { display: flex; }
  `],
})
export class SettingsHouseholdComponent implements OnInit {
  private readonly api = inject(LifeosApiService)
  private readonly confirm = inject(ConfirmService)
  private readonly snack = inject(MatSnackBar)
  private readonly dialog = inject(MatDialog)
  private readonly summary = inject(SettingsSummaryService, { optional: true })
  readonly profiles = signal<MemberProfileDto[]>([])
  readonly loaded = signal(false)
  readonly busy = signal(false)
  readonly error = signal('')

  async ngOnInit(): Promise<void> {
    try {
      this.profiles.set((await firstValueFrom(this.api.get<{ memberProfiles: MemberProfileDto[] }>('/households/members'))).memberProfiles)
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    } finally {
      this.loaded.set(true)
    }
  }

  async openProfile(profile: MemberProfileDto | null): Promise<void> {
    const saved = await firstValueFrom(openEditor<ProfileDialogComponent, ProfileDialogData, MemberProfileDto>(
      this.dialog, ProfileDialogComponent, { profile }).afterClosed())
    if (!saved) return
    this.profiles.update(items => profile ? items.map(item => item.id === saved.id ? saved : item) : [...items, saved])
    this.snack.open(profile ? 'Personne mise à jour.' : 'Personne ajoutée.', undefined, { duration: 4000 })
    void this.summary?.refresh()
  }

  async deleteProfile(profile: MemberProfileDto): Promise<void> {
    if (this.busy()
      || !await this.confirm.ask({ message: `Supprimer le profil « ${profile.displayName} » ?`, confirmLabel: 'Supprimer', danger: true })) return
    this.busy.set(true)
    this.error.set('')
    try {
      await firstValueFrom(this.api.delete(`/households/profiles/${profile.id}`))
      this.profiles.update(items => items.filter(item => item.id !== profile.id))
      this.snack.open('Personne supprimée.', undefined, { duration: 4000 })
      void this.summary?.refresh()
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    } finally {
      this.busy.set(false)
    }
  }
}
