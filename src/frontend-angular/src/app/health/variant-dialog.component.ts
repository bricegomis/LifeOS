import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { normalizeRsid, variantDraftOf, variantRequest } from './genotype-rules'
import { HealthApiService } from './health-api.service'
import type { GeneticVariantDto, MarkerDto } from './health.models'

export interface VariantDialogData { variant: GeneticVariantDto | null, groups: string[], markers: MarkerDto[], hasSource: boolean }

/** Follows or edits a genetic variant (ADR 0026): rsID read in the genotype file, gene, name, watched allele, group, linked markers and texts. */
@Component({
  selector: 'app-variant-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="data.variant ? 'Modifier le variant' : 'Suivre un variant'" formId="variant-form" [saveLabel]="data.variant ? 'Enregistrer' : 'Suivre'"
      [busy]="busy()" [dirty]="dirty()" [error]="error()" [dangerLabel]="data.variant ? 'Ne plus suivre' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="variant-form" class="lo-form" (ngSubmit)="save()">
        <div class="lo-form-row rsid-row">
          <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>rsID</mat-label>
            <input matInput name="rsid" required maxlength="20" placeholder="Ex. rs1801133" [(ngModel)]="draft.rsid" /></mat-form-field>
          @if (data.hasSource) {
            <button mat-stroked-button type="button" (click)="lookup()" [disabled]="looking()"><mat-icon svgIcon="search" />Lire dans le fichier</button>
          }
        </div>
        @if (found()) { <p class="lo-notice" role="status">{{ found() }}</p> }
        <div class="lo-form-row">
          <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Gène</mat-label>
            <input matInput name="gene" maxlength="40" placeholder="Ex. MTHFR" [(ngModel)]="draft.gene" /></mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Nom d’usage</mat-label>
            <input matInput name="name" maxlength="100" placeholder="Ex. MTHFR C677T" [(ngModel)]="draft.name" /></mat-form-field>
        </div>
        <div class="lo-field-group">
          <span class="lo-field-label">Allèle à surveiller (brin « + »), facultatif</span>
          <mat-button-toggle-group name="watch" aria-label="Allèle à surveiller" [(ngModel)]="draft.watchAllele">
            <mat-button-toggle value="">Aucun</mat-button-toggle>
            @for (a of alleles; track a) { <mat-button-toggle [value]="a">{{ a }}</mat-button-toggle> }
          </mat-button-toggle-group>
        </div>
        <div class="lo-field-group">
          <span class="lo-field-label">Groupe</span>
          @if (data.groups.length) {
            <div class="lo-chips" role="group" aria-label="Groupes existants">
              @for (g of data.groups; track g) {
                <button type="button" class="lo-filter-chip" [class.is-on]="draft.group === g" [attr.aria-pressed]="draft.group === g" (click)="draft.group = g">
                  @if (draft.group === g) { <mat-icon svgIcon="check" /> }{{ g }}</button>
              }
            </div>
          }
          <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Groupe</mat-label>
            <input matInput name="group" maxlength="60" placeholder="Ex. Méthylation, vitamines B" [(ngModel)]="draft.group" /></mat-form-field>
        </div>
        @if (data.markers.length) {
          <div class="lo-field-group">
            <span class="lo-field-label">Marqueurs liés</span>
            <div class="lo-chips" role="group" aria-label="Marqueurs liés">
              @for (m of data.markers; track m.id) {
                <button type="button" class="lo-filter-chip" [class.is-on]="linked(m.id)" [attr.aria-pressed]="linked(m.id)" (click)="toggle(m.id)">
                  @if (linked(m.id)) { <mat-icon svgIcon="check" /> }{{ m.name }}</button>
              }
            </div>
          </div>
        }
        <mat-form-field appearance="outline"><mat-label>À quoi il sert</mat-label>
          <textarea matInput name="about" rows="2" maxlength="2000" [(ngModel)]="draft.about"></textarea></mat-form-field>
        <mat-form-field appearance="outline"><mat-label>Ce que dit ton génotype</mat-label>
          <textarea matInput name="means" rows="2" maxlength="2000" [(ngModel)]="draft.means"></textarea></mat-form-field>
        <mat-form-field appearance="outline"><mat-label>Ce qu’on peut faire</mat-label>
          <textarea matInput name="todo" rows="2" maxlength="2000" [(ngModel)]="draft.todo"></textarea></mat-form-field>
        <p class="lo-muted note">Les textes peuvent être rédigés par Claude ; ils sont informatifs et ne remplacent pas l’avis d’un médecin.</p>
      </form>
    </app-editor-frame>
  `,
  styles: [`.rsid-row { align-items: center; } .note { margin: 0; font: var(--mat-sys-body-small); }`],
})
export class VariantDialogComponent {
  private readonly api = inject(HealthApiService)
  private readonly ref = inject<MatDialogRef<VariantDialogComponent, string>>(MatDialogRef)
  readonly data = inject<VariantDialogData>(MAT_DIALOG_DATA)
  readonly alleles = ['A', 'C', 'G', 'T']
  readonly busy = signal(false)
  readonly looking = signal(false)
  readonly error = signal('')
  readonly found = signal('')
  readonly draft = variantDraftOf(this.data.variant)
  private readonly initial = formSnapshot(this.draft)

  dirty(): boolean { return hasChanges(this.initial, this.draft) }
  linked(id: string): boolean { return this.draft.markerIds.includes(id) }
  toggle(id: string): void { this.draft.markerIds = this.linked(id) ? this.draft.markerIds.filter(x => x !== id) : [...this.draft.markerIds, id] }

  async lookup(): Promise<void> {
    const rsid = normalizeRsid(this.draft.rsid)
    if (!rsid) { this.error.set('rsID invalide : « rs » suivi de chiffres, ex. rs1801133.'); return }
    this.looking.set(true); this.error.set('')
    try {
      const [result] = await firstValueFrom(this.api.lookupGenotypes([rsid]))
      this.found.set(result?.genotype ? `${rsid} trouvé dans ton fichier : ${result.genotype}.` : `${rsid} est absent de ton fichier.`)
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.looking.set(false) }
  }

  async save(): Promise<void> {
    if (this.busy()) return
    const request = variantRequest(this.draft)
    if (typeof request === 'string') { this.error.set(request); return }
    this.busy.set(true); this.error.set('')
    try {
      await firstValueFrom(this.data.variant ? this.api.updateVariant(this.data.variant.id, request) : this.api.createVariant(request))
      this.ref.close(this.data.variant ? 'Variant enregistré' : 'Variant suivi')
    } catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false) }
  }

  async remove(): Promise<void> {
    if (!this.data.variant || this.busy()) return
    this.busy.set(true)
    try { await firstValueFrom(this.api.removeVariant(this.data.variant.id)); this.ref.close('Variant retiré ; le fichier ne change pas') }
    catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false) }
  }
}
