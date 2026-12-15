import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { MatSlideToggleModule } from '@angular/material/slide-toggle'
import { MatSnackBar } from '@angular/material/snack-bar'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import type { AssistantConnectionDto } from '@/app/core/api/api.models'
import { ASSISTANT_TIPS } from '@/app/shared/assistant-tips/assistant-tips'
import { AssistantTipsStore } from '@/app/shared/assistant-tips/assistant-tips.store'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { apiBaseUrl } from '@/environments/environment'
import { SettingsSummaryService } from './settings-summary.service'

/**
 * Paramètres › Assistant: the MCP address to give Claude, the assistants allowed to act with the account's rights (ADR 0011), and
 * the assistant tips of this device (ADR 0032).
 */
@Component({
  selector: 'app-settings-assistant',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, MatSlideToggleModule, SkeletonComponent],
  template: `
    <section class="lo-panel" aria-labelledby="assistants-title">
      <div class="lo-page-title">
        <h2 id="assistants-title">Assistants connectés</h2>
        <p class="lo-muted">Claude peut remplir et lire LifeOS pendant une discussion, avec les droits de ton compte. Ajoute cette adresse comme connecteur personnalisé dans claude.ai, ou avec <code>claude mcp add</code> dans Claude Code.</p>
      </div>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      <div class="mcp-url">
        <code>{{ mcpUrl || 'Adresse de l’API non configurée' }}</code>
        @if (mcpUrl) {
          <button mat-stroked-button type="button" (click)="copyMcpUrl()">
            <mat-icon [svgIcon]="copied() ? 'check' : 'content_copy'" />{{ copied() ? 'Copiée' : 'Copier' }}</button>
        }
      </div>
      @if (!loaded()) {
        <app-skeleton [rows]="1" />
      } @else if (connections().length) {
        <div class="lo-list">
          @for (connection of connections(); track connection.id) {
            <div class="lo-row">
              <div class="lo-row-main">
                <span class="lo-row-text"><span class="lo-row-title">{{ connection.clientName }}</span>
                  @if (connection.grantedAt) { <span class="lo-row-sub">Autorisé le {{ formatDate(connection.grantedAt) }}</span> }</span>
              </div>
              <span class="lo-row-action">
                <button mat-button type="button" class="danger" [disabled]="busy()" (click)="revokeConnection(connection)"><mat-icon svgIcon="link_off" />Retirer l’accès</button>
              </span>
            </div>
          }
        </div>
      } @else {
        <p class="lo-muted">Aucun assistant autorisé.</p>
      }
    </section>

    <section class="lo-panel tips" aria-labelledby="tips-title">
      <h2 id="tips-title">Astuces sur cet appareil</h2>
      <mat-slide-toggle [checked]="tips.prefs().enabled" (change)="tips.setEnabled($event.checked)">Astuces de l’assistant</mat-slide-toggle>
      <p class="lo-muted">La petite étincelle en bas des pages où Claude peut agir, avec des exemples de demandes à lui faire. Retenu sur cet appareil.</p>
      @if (tips.prefs().enabled && hiddenTips().length) {
        <p class="lo-muted">Masquées sur ces pages :</p>
        <div class="lo-chips">
          @for (page of hiddenTips(); track page.path) {
            <button type="button" class="lo-chip" (click)="tips.show(page.path)" [attr.aria-label]="'Remontrer l’astuce sur ' + page.label"
              title="Remontrer l’astuce">{{ page.label }}<mat-icon svgIcon="close" /></button>
          }
        </div>
      }
      <div class="lo-actions"><button mat-button type="button" (click)="resetTips()">Revoir toutes les astuces</button></div>
    </section>
  `,
  styles: [`
    :host { display: flex; flex-direction: column; gap: 16px; }
    .lo-panel h2 { margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
    .lo-row-action { display: flex; }
    .mcp-url { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; }
    .mcp-url code { padding: 6px 10px; border-radius: 8px; background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); overflow-wrap: anywhere; }
    .danger { color: var(--mat-sys-error); }
    .tips { align-items: flex-start; }
    .tips .lo-actions { margin-left: -12px; }
  `],
})
export class SettingsAssistantComponent implements OnInit {
  private readonly api = inject(LifeosApiService)
  private readonly confirm = inject(ConfirmService)
  private readonly snack = inject(MatSnackBar)
  private readonly summary = inject(SettingsSummaryService, { optional: true })
  readonly connections = signal<AssistantConnectionDto[]>([])
  readonly loaded = signal(false)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly copied = signal(false)
  readonly mcpUrl = apiBaseUrl ? `${apiBaseUrl}/mcp` : ''
  /** Assistant tips of this device (ADR 0032): global switch, pages hidden with « Ne plus montrer ici ». */
  readonly tips = inject(AssistantTipsStore)
  readonly hiddenTips = computed(() => this.tips.prefs().hidden.map(path => ({ path, label: ASSISTANT_TIPS[path]?.label ?? path })))

  async ngOnInit(): Promise<void> {
    try {
      this.connections.set(await firstValueFrom(this.api.get<AssistantConnectionDto[]>('/account/connections')))
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    } finally {
      this.loaded.set(true)
    }
  }

  resetTips(): void {
    this.tips.reset()
    this.snack.open('Les astuces se rouvriront une fois sur chaque page.', undefined, { duration: 4000 })
  }

  formatDate(value: string): string {
    return new Date(value).toLocaleDateString('fr-FR', { day: 'numeric', month: 'long', year: 'numeric' })
  }

  async copyMcpUrl(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.mcpUrl)
      this.copied.set(true)
      setTimeout(() => this.copied.set(false), 2000)
    } catch {
      this.error.set('Copie impossible : sélectionne l’adresse à la main.')
    }
  }

  async revokeConnection(connection: AssistantConnectionDto): Promise<void> {
    if (this.busy()
      || !await this.confirm.ask({ message: `Retirer l’accès de « ${connection.clientName} » à LifeOS ?`, confirmLabel: 'Retirer', danger: true })) return
    this.busy.set(true)
    this.error.set('')
    try {
      await firstValueFrom(this.api.delete(`/account/connections/${encodeURIComponent(connection.id)}`))
      this.connections.update(items => items.filter(item => item.id !== connection.id))
      this.snack.open('Accès retiré. L’assistant devra demander à nouveau ton autorisation.', undefined, { duration: 4000 })
      void this.summary?.refresh()
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    } finally {
      this.busy.set(false)
    }
  }
}
