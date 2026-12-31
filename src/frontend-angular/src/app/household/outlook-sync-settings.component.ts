import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import {
  outlookConnection as path, outlookStateLine, outlookView, outlookWhen, pollDelayMs, type OutlookConnectionDto,
} from './outlook-sync-rules'
import { SettingsSummaryService } from './settings-summary.service'

/**
 * Paramètres › Semainier dans Outlook (ADR 0038): LifeOS writes the accepted meals and planned sessions in a « LifeOS » calendar
 * it creates in the user's Outlook.com account, about a minute after each change. Sign-in by a code typed on Microsoft's page,
 * the state of the sync, how to see it at work, and the disconnection that leaves the calendar as it is.
 */
@Component({
  selector: 'app-outlook-sync-settings',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, SkeletonComponent],
  template: `
    <section id="outlook" class="lo-panel" aria-labelledby="outlook-sync-title">
      <div class="lo-page-title">
        <h2 id="outlook-sync-title" class="with-icon"><mat-icon svgIcon="event_repeat" aria-hidden="true" />Semainier dans Outlook</h2>
      </div>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (message()) { <p class="lo-notice" role="status">{{ message() }}</p> }
      @if (!loaded()) {
        <app-skeleton [rows]="1" />
      } @else {
        @switch (view()) {
          @case ('unconfigured') {
            <p class="lo-muted">La synchro avec Outlook.com n’est pas configurée sur ce serveur : il lui manque l’identifiant de
              l’application Microsoft. En attendant, l’adresse .ics ci-dessous marche avec Outlook, en lecture plus lente.</p>
          }
          @case ('off') {
            <p class="lo-muted">À la connexion, LifeOS crée lui-même un calendrier « LifeOS » dans ton compte Outlook.com, puis y écrit
              les repas acceptés, les séances prévues et les tâches à heure fixe. Un changement fait dans LifeOS arrive dans Outlook en une minute environ.</p>
            <div class="lo-actions">
              <button mat-flat-button type="button" [disabled]="busy()" (click)="signIn()"><mat-icon svgIcon="link" />Connecter Outlook.com</button>
            </div>
            <p class="lo-muted lo-small">Utilise ton compte Outlook.com personnel. Tu partageras ensuite le calendrier avec ton adresse
              du travail pour le voir là-bas aussi.</p>
          }
          @case ('code') {
            <p>Pour autoriser LifeOS à écrire dans ton calendrier :</p>
            <ol>
              <li>Ouvre <a [href]="connection()!.verificationUri" target="_blank" rel="noopener">{{ shortUri() }}</a>
                (sur l’ordinateur ou le téléphone).</li>
              <li>Saisis ce code :
                <span class="code-row">
                  <code class="user-code">{{ connection()!.userCode }}</code>
                  <button mat-stroked-button type="button" (click)="copyCode()">
                    <mat-icon [svgIcon]="copied() ? 'check' : 'content_copy'" />{{ copied() ? 'Copié' : 'Copier' }}</button>
                </span>
              </li>
              <li>Connecte-toi avec ton compte Outlook.com et accepte « Lire et écrire tes calendriers ».</li>
            </ol>
            <p class="lo-muted lo-small with-icon" role="status"><mat-icon svgIcon="schedule" aria-hidden="true" />En attente de Microsoft :
              cette section se met à jour seule. Le code expire à {{ expiresAt() }}.</p>
            <div class="lo-actions">
              <button mat-button type="button" [disabled]="busy()" (click)="cancel()">Annuler</button>
            </div>
          }
          @default {
            @if (connection(); as c) {
              @if (view() === 'reconnect') {
                <div class="alert" role="alert">
                  <mat-icon svgIcon="sync_problem" aria-hidden="true" />
                  <div>
                    <p><strong>À reconnecter.</strong> Microsoft refuse l’accès depuis {{ since() }} (mot de passe Microsoft changé, ou
                      accès retiré). Outlook n’est plus mis à jour ; les changements attendent ici.</p>
                    <button mat-flat-button type="button" [disabled]="busy()" (click)="signIn()"><mat-icon svgIcon="link" />Reconnecter</button>
                  </div>
                </div>
              } @else if (view() === 'failing') {
                <div class="alert" role="alert">
                  <mat-icon svgIcon="sync_problem" aria-hidden="true" />
                  <p><strong>Outlook n’est plus mis à jour depuis {{ since() }}.</strong> {{ c.lastError }} LifeOS réessaie chaque minute.</p>
                </div>
              }
              <dl class="facts">
                <dt>Compte</dt><dd>{{ c.account ?? 'Compte Microsoft' }}</dd>
                <dt>Calendrier</dt><dd>{{ c.calendarName ? '« ' + c.calendarName + ' », créé par LifeOS' : 'en création…' }}</dd>
                <dt>État</dt>
                <dd class="with-icon" [class.is-error]="view() !== 'ok'">
                  <mat-icon [svgIcon]="view() === 'ok' ? 'check_circle' : 'error'" aria-hidden="true" />{{ stateLine() }}</dd>
              </dl>
              <p class="lo-muted lo-small">LifeOS vérifie chaque minute : un repas déplacé ou une séance validée par Garmin arrive dans
                Outlook en une minute environ. Ce que tu changes dans Outlook n’est pas relu : modifie dans LifeOS.</p>

              <h3>Le voir au travail</h3>
              <ol>
                <li>Dans Outlook.com, calendrier « {{ c.calendarName ?? 'LifeOS' }} », Partage, ton adresse du travail, « Peut voir tous les détails ».</li>
                <li>Dans l’Outlook du travail, accepte l’invitation : le calendrier s’y met à jour aussitôt.</li>
                <li>Si tu étais abonné à l’adresse .ics, retire cet abonnement : sinon chaque repas apparaît deux fois.</li>
              </ol>

              <h3>Ce qui est envoyé</h3>
              <p>Comme l’adresse .ics : les repas acceptés avec leurs éléments, ingrédients et préparation ; les séances prévues avec
                « ✓ » ou « ✗ » et les exercices des routines ; les tâches qui ont une heure, « Occupé » seulement si elles sont privées ; des 4 semaines passées à tout ce qui est prévu. Ni rappel, ni proposition
                en attente, ni « Rien à prévoir ».</p>

              <div class="lo-actions">
                <button mat-button type="button" class="danger" [disabled]="busy()" (click)="disconnect()"><mat-icon svgIcon="link_off" />Déconnecter</button>
              </div>
              <p class="lo-muted lo-small">Le calendrier reste dans Outlook.com tel qu’il est, sans plus de mises à jour ; tu le supprimes
                toi-même si tu veux.</p>
            }
          }
        }
      }
    </section>
  `,
  styles: [`
    .lo-panel h2 { margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
    h3 { margin: 8px 0 0; font: var(--mat-sys-title-small); }
    p { margin: 0; }
    ol { margin: 0; padding-left: 20px; display: flex; flex-direction: column; gap: 6px; }
    .with-icon { display: flex; gap: 6px; align-items: center; }
    .with-icon mat-icon { flex: 0 0 auto; width: 20px; height: 20px; }
    h2.with-icon mat-icon { color: var(--mat-sys-primary); }
    .code-row { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; margin-top: 6px; }
    .user-code { padding: 8px 16px; border-radius: 8px; background: var(--mat-sys-surface-container-high); color: var(--mat-sys-on-surface);
      font: var(--mat-sys-headline-small); letter-spacing: .12em; }
    .facts { margin: 0; display: grid; grid-template-columns: max-content minmax(0, 1fr); gap: 6px 16px; }
    .facts dt { color: var(--mat-sys-on-surface-variant); }
    .facts dd { margin: 0; overflow-wrap: anywhere; }
    .facts .is-error { color: var(--mat-sys-error); }
    .alert { display: flex; gap: 10px; align-items: flex-start; padding: 12px 14px; border-radius: 12px;
      background: var(--mat-sys-error-container); color: var(--mat-sys-on-error-container); }
    .alert > div { display: flex; flex-direction: column; gap: 8px; align-items: flex-start; }
    .alert mat-icon { flex: 0 0 auto; color: var(--mat-sys-error); }
    .danger { color: var(--mat-sys-error); }
  `],
})
export class OutlookSyncSettingsComponent implements OnInit {
  private readonly api = inject(LifeosApiService)
  private readonly confirm = inject(ConfirmService)
  private readonly summary = inject(SettingsSummaryService, { optional: true })
  private timer: ReturnType<typeof setTimeout> | null = null
  readonly connection = signal<OutlookConnectionDto | null>(null)
  readonly loaded = signal(false)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly message = signal('')
  readonly copied = signal(false)
  readonly view = computed(() => outlookView(this.connection()))
  readonly stateLine = computed(() => { const c = this.connection(); return c ? outlookStateLine(c) : '' })
  readonly since = computed(() => { const since = this.connection()?.failingSince; return since ? outlookWhen(since) : '' })
  readonly expiresAt = computed(() => { const at = this.connection()?.codeExpiresAt; return at ? outlookWhen(at) : '' })
  readonly shortUri = computed(() => (this.connection()?.verificationUri ?? '').replace(/^https:\/\/(www\.)?/, ''))

  constructor() { inject(DestroyRef).onDestroy(() => this.stop()) }

  ngOnInit(): void { void this.load() }

  async load(): Promise<void> {
    try {
      this.show(await firstValueFrom(this.api.get<OutlookConnectionDto>(path)))
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    } finally {
      this.loaded.set(true)
    }
  }

  async signIn(): Promise<void> {
    this.message.set('')
    await this.run(async () => this.show(await firstValueFrom(this.api.post<OutlookConnectionDto>(`${path}/sign-in`, {}))))
  }

  async cancel(): Promise<void> {
    await this.run(async () => {
      await firstValueFrom(this.api.delete(`${path}/sign-in`))
      this.show(await firstValueFrom(this.api.get<OutlookConnectionDto>(path)))
    })
  }

  async disconnect(): Promise<void> {
    if (!await this.confirm.ask({
      message: 'Déconnecter Outlook.com ? Le calendrier « LifeOS » reste dans Outlook tel qu’il est, sans plus de mises à jour.',
      confirmLabel: 'Déconnecter', danger: true,
    })) return
    await this.run(async () => {
      await firstValueFrom(this.api.delete(path))
      this.show(await firstValueFrom(this.api.get<OutlookConnectionDto>(path)))
    })
  }

  async copyCode(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.connection()?.userCode ?? '')
      this.copied.set(true)
      setTimeout(() => this.copied.set(false), 2000)
    } catch {
      this.error.set('Copie impossible : recopie le code à la main.')
    }
  }

  /** Shows the connection and plans the next look: Microsoft's pace while a code waits, every 30 s while changes wait. */
  private show(c: OutlookConnectionDto): void {
    this.stop()
    this.connection.set(c)
    this.summary?.update({ outlook: c })
    if (c.message) this.message.set(c.message)
    if (c.status === 'code') this.timer = setTimeout(() => void this.poll(), pollDelayMs(c))
    else if (c.status === 'on' && !c.needsReconnect && (!c.calendarName || c.pendingChanges > 0))
      this.timer = setTimeout(() => void this.refresh(), 30_000)
  }

  private async poll(): Promise<void> {
    try {
      this.show(await firstValueFrom(this.api.post<OutlookConnectionDto>(`${path}/sign-in/poll`, {})))
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      const c = this.connection()
      if (c) this.timer = setTimeout(() => void this.poll(), pollDelayMs(c) * 2)
    }
  }

  private async refresh(): Promise<void> {
    try { this.show(await firstValueFrom(this.api.get<OutlookConnectionDto>(path))) } catch { /* the next visit tells */ }
  }

  private stop(): void {
    if (this.timer) clearTimeout(this.timer)
    this.timer = null
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true)
    this.error.set('')
    try { await action() } catch (error) { this.error.set(apiErrorMessage(error)) } finally { this.busy.set(false) }
  }
}
