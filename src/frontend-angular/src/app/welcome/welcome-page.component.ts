import { Component, inject, signal } from '@angular/core'
import { Router } from '@angular/router'
import { MatButtonModule } from '@angular/material/button'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { enabledCount, USAGES } from '@/app/core/usages/usages'
import { UsagesService } from '@/app/core/usages/usages.service'
import { UsagePickerComponent } from '@/app/shared/ui/usage-picker.component'

/** First opening of an account (ADR 0043): choose what LifeOS will be used for. Changed later in Paramètres › Usages. */
@Component({
  selector: 'app-welcome-page',
  standalone: true,
  imports: [MatButtonModule, UsagePickerComponent],
  template: `
    <div class="welcome">
      <header><h1>Que veux-tu faire avec LifeOS ?</h1>
        <p class="lo-intro">Décoche ce qui ne te sert pas. Tu pourras changer d’avis dans Paramètres.</p></header>
      <app-usage-picker [disabled]="disabled()" [busy]="busy()" (changed)="disabled.set($event)" />
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      <footer>
        <button mat-flat-button type="button" [disabled]="busy()" (click)="start()">Commencer</button>
        <span class="lo-muted">{{ count() }} usages activés sur {{ total }}</span>
      </footer>
    </div>
  `,
  styles: [`
    :host { display: block; height: 100dvh; overflow-y: auto; }
    .welcome { display: flex; max-width: 720px; flex-direction: column; gap: 20px; margin: 0 auto; padding: calc(24px + env(safe-area-inset-top)) 16px 0; }
    h1 { margin-bottom: 8px; font: var(--mat-sys-headline-medium); }
    footer {
      position: sticky; bottom: 0; display: flex; flex-direction: column; align-items: center; gap: 6px;
      padding: 12px 0 calc(16px + env(safe-area-inset-bottom)); background: var(--mat-sys-surface);
    }
    footer button { align-self: stretch; }
  `],
})
export class WelcomePageComponent {
  private readonly usages = inject(UsagesService)
  private readonly router = inject(Router)
  readonly total = USAGES.length
  readonly disabled = signal<readonly string[]>(this.usages.disabled())
  readonly busy = signal(false)
  readonly error = signal('')

  count(): number { return enabledCount(this.disabled()) }

  async start(): Promise<void> {
    this.busy.set(true)
    this.error.set('')
    try {
      await this.usages.choose(this.disabled())
      await this.router.navigateByUrl('/')
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    } finally {
      this.busy.set(false)
    }
  }
}
