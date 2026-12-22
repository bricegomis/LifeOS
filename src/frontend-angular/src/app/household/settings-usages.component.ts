import { Component, inject, OnInit, signal } from '@angular/core'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { UsagesService } from '@/app/core/usages/usages.service'
import { UsagePickerComponent } from '@/app/shared/ui/usage-picker.component'

/** Paramètres › Usages (ADR 0044): each switch is saved at once. */
@Component({
  selector: 'app-settings-usages',
  standalone: true,
  imports: [UsagePickerComponent],
  template: `
    <section class="lo-panel" aria-labelledby="usages-title">
      <div class="lo-page-title">
        <h2 id="usages-title">Usages</h2>
        <p class="lo-muted">Désactiver un usage le masque partout, y compris pour Claude. Rien n’est supprimé. Réglage de ton compte.</p>
      </div>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      <app-usage-picker [disabled]="usages.disabled()" [busy]="busy()" (changed)="save($event)" />
    </section>
  `,
  styles: [`
    .lo-panel h2 { margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
  `],
})
export class SettingsUsagesComponent implements OnInit {
  readonly usages = inject(UsagesService)
  readonly busy = signal(false)
  readonly error = signal('')

  ngOnInit(): void { void this.usages.refresh() }

  async save(disabled: string[]): Promise<void> {
    this.busy.set(true)
    this.error.set('')
    try {
      await this.usages.choose(disabled)
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    } finally {
      this.busy.set(false)
    }
  }
}
