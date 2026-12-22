import { Component, computed, inject, signal } from '@angular/core'
import { toSignal } from '@angular/core/rxjs-interop'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { MatButtonModule } from '@angular/material/button'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { USAGES, usagesOfPage } from '@/app/core/usages/usages'
import { UsagesService } from '@/app/core/usages/usages.service'

/** An address of a switched-off usage (ADR 0043): say so, and offer to switch it on again. */
@Component({
  selector: 'app-usage-off-page',
  standalone: true,
  imports: [MatButtonModule, RouterLink],
  template: `
    <div class="lo-page is-narrow">
      <h1>Cet usage est désactivé</h1>
      <p class="lo-intro">{{ names() }} : rien n’a été supprimé, tu retrouveras tout en le réactivant.</p>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      <div class="lo-actions">
        <button mat-flat-button type="button" [disabled]="busy()" (click)="enable()">Activer</button>
        <a mat-button routerLink="/settings/usages">Voir les usages</a>
      </div>
    </div>
  `,
})
export class UsageOffPageComponent {
  private readonly usages = inject(UsagesService)
  private readonly router = inject(Router)
  private readonly params = toSignal(inject(ActivatedRoute).queryParamMap)
  private readonly target = computed(() => this.params()?.get('to') ?? '/today')
  private readonly needed = computed(() => usagesOfPage(this.target()))
  readonly names = computed(() => USAGES.filter(u => this.needed().includes(u.id)).map(u => u.label).join(' ou '))
  readonly busy = signal(false)
  readonly error = signal('')

  async enable(): Promise<void> {
    this.busy.set(true)
    this.error.set('')
    // The planner comes back with Food when both its parts are off.
    const wanted: string[] = this.needed().includes('planning') ? ['planning', 'food'] : this.needed().slice(0, 1)
    try {
      await this.usages.choose(this.usages.disabled().filter(id => !wanted.includes(id)))
      await this.router.navigateByUrl(this.target())
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    } finally {
      this.busy.set(false)
    }
  }
}
