import { Component, computed, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatInputModule } from '@angular/material/input'
import { MatRadioModule } from '@angular/material/radio'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { HealthApiService } from './health-api.service'
import type { MarkerDto } from './health.models'

export interface MarkerLinkDialogData { marker: MarkerDto, common: MarkerDto[] }

function normalize(value: string): string { return value.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLocaleLowerCase('fr') }

/**
 * Links an own marker to an entry of the shared catalogue (ADR 0033), chosen by hand: only entries accepting its unit are
 * offered. Its values move there with their unit, its lab range goes onto them, and the own marker is deleted.
 */
@Component({
  selector: 'app-marker-link-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatFormFieldModule, MatInputModule, MatRadioModule],
  template: `
    <app-editor-frame heading="Rattacher au catalogue" formId="marker-link-form" saveLabel="Rattacher" [busy]="busy()" [dirty]="!!chosen()" [error]="error()">
      <form id="marker-link-form" class="lo-form" (ngSubmit)="save()">
        <p class="lo-muted">« {{ data.marker.name }} » ({{ data.marker.unit }}) devient le marqueur commun choisi : ses valeurs le suivent avec leur unité,
          sa plage du labo reste sur chaque valeur, et ta fiche est supprimée.</p>
        <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Chercher dans le catalogue</mat-label>
          <input matInput name="query" [(ngModel)]="query" (ngModelChange)="text.set($event)" /></mat-form-field>
        <mat-radio-group class="lo-card choices" name="choice" aria-label="Marqueur commun" [ngModel]="chosen()" (ngModelChange)="chosen.set($event)">
          @for (c of choices(); track c.id) {
            <mat-radio-button class="choice" [value]="c.catalogKey">{{ c.name }} <span class="lo-muted">· {{ c.units.join(', ') }}</span></mat-radio-button>
          } @empty { <p class="lo-empty">Aucun marqueur commun n’accepte l’unité {{ data.marker.unit }}{{ text().trim() ? ' pour cette recherche' : '' }}.</p> }
        </mat-radio-group>
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .choices { display: flex; max-height: 320px; flex-direction: column; overflow-y: auto; }
    .choice { padding: 4px 8px; }
    .choice + .choice { border-top: 1px solid var(--mat-sys-outline-variant); }
  `],
})
export class MarkerLinkDialogComponent {
  private readonly api = inject(HealthApiService)
  private readonly ref = inject<MatDialogRef<MarkerLinkDialogComponent, string>>(MatDialogRef)
  readonly data = inject<MarkerLinkDialogData>(MAT_DIALOG_DATA)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly chosen = signal<string | null>(null)
  readonly text = signal('')
  query = ''
  private readonly unit = normalize(this.data.marker.unit.replace(/\s/g, '').replace('μ', 'µ'))
  readonly choices = computed(() => {
    const wanted = normalize(this.text().trim())
    return this.data.common
      .filter(c => c.units.some(u => normalize(u.replace(/\s/g, '').replace('μ', 'µ')) === this.unit))
      .filter(c => !wanted || normalize([c.name, ...c.aliases].join(' ')).includes(wanted))
      .sort((a, b) => a.name.localeCompare(b.name, 'fr'))
  })

  async save(): Promise<void> {
    const key = this.chosen()
    if (this.busy()) return
    if (!key) { this.error.set('Choisis un marqueur commun.'); return }
    this.busy.set(true); this.error.set('')
    try {
      const marker = await firstValueFrom(this.api.linkMarker(this.data.marker.id, key))
      this.ref.close(marker.id)
    } catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false) }
  }
}
