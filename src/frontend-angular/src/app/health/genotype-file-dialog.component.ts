import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { sizeLabel } from './document-rules'
import { HealthApiService } from './health-api.service'
import type { GenotypeSourceDto } from './health.models'

/** Chooses the one genotype file (ADR 0026): a .txt file of one of the health documents. */
@Component({
  selector: 'app-genotype-file-dialog',
  standalone: true,
  imports: [EditorFrameComponent, MatIconModule],
  template: `
    <app-editor-frame heading="Fichier de génotype" formId="genotype-file-form" saveLabel="Utiliser ce fichier" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="genotype-file-form" class="lo-form" (submit)="$event.preventDefault(); save()">
        <p class="lo-muted intro">Un seul fichier : l’export brut SelfDecode en .txt, rangé dans tes documents de santé. Choisir un autre fichier le remplace et relit tes variants.</p>
        @if (choices().length) {
          <div class="lo-card" role="radiogroup" aria-label="Fichier">
            @for (c of choices(); track c.fileId) {
              <button type="button" role="radio" class="choice" [class.is-on]="c.fileId === picked()" [attr.aria-checked]="c.fileId === picked()" (click)="picked.set(c.fileId)">
                <mat-icon [svgIcon]="c.fileId === picked() ? 'radio_button_checked' : 'radio_button_unchecked'" />
                <span class="choice-text"><strong>{{ c.title }}</strong><span class="lo-muted">{{ c.meta }}</span></span>
              </button>
            }
          </div>
        } @else if (loaded()) {
          <p class="lo-empty">Aucun fichier .txt dans tes documents. Ajoute ton export SelfDecode dans Santé › Documents, puis reviens ici.</p>
        }
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .intro { margin: 0; }
    .choice { display: flex; align-items: center; gap: 12px; width: 100%; min-height: 56px; padding: 8px 16px; border: 0; background: transparent; color: inherit;
      text-align: left; font: inherit; cursor: pointer; }
    .choice + .choice { border-top: 1px solid var(--mat-sys-outline-variant); }
    .choice.is-on { background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .choice mat-icon { color: var(--mat-sys-primary); flex: 0 0 auto; }
    .choice-text { display: flex; min-width: 0; flex-direction: column; }
  `],
})
export class GenotypeFileDialogComponent implements OnInit {
  private readonly api = inject(HealthApiService)
  private readonly ref = inject<MatDialogRef<GenotypeFileDialogComponent, string>>(MatDialogRef)
  readonly current = inject<GenotypeSourceDto | null>(MAT_DIALOG_DATA)
  readonly choices = signal<{ documentId: string, fileId: string, title: string, meta: string }[]>([])
  readonly picked = signal(this.current?.fileId ?? '')
  readonly loaded = signal(false)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly dirty = computed(() => !!this.picked() && this.picked() !== this.current?.fileId)

  async ngOnInit(): Promise<void> {
    try {
      const docs = await firstValueFrom(this.api.documents())
      this.choices.set(docs.flatMap(d => d.files.filter(f => f.contentType === 'text/plain')
        .map(f => ({ documentId: d.id, fileId: f.id, title: d.title, meta: `${f.originalName ?? 'fichier.txt'} · ${sizeLabel(f.size)}` }))))
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loaded.set(true) }
  }

  async save(): Promise<void> {
    const choice = this.choices().find(c => c.fileId === this.picked())
    if (!choice || this.busy()) { if (!choice) this.error.set('Choisis un fichier.'); return }
    this.busy.set(true); this.error.set('')
    try { await firstValueFrom(this.api.setGenotypeSource(choice.documentId, choice.fileId)); this.ref.close('Fichier de génotype choisi ; tes variants ont été relus') }
    catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false) }
  }
}
