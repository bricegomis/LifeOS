import { Component, inject, OnInit, signal } from '@angular/core'
import { Router } from '@angular/router'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { firstValueFrom, timeout } from 'rxjs'
import { parseApiBuildInfo, type BuildInfo } from '@/app/core/build-info'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { AuthService } from '@/app/core/auth/auth.service'
import { DeepLinkService } from '@/app/core/native/deep-link.service'
import { nativeBridgeStatus } from '@/app/core/native/native-bridge'
import { NativeSyncService } from '@/app/core/native/native-sync.service'
import { BuildVersionComponent } from '@/app/shared/build-version.component'
import { RELEASES } from '@/app/core/release-notes/release-notes'
import { openReleaseNotes } from '@/app/shared/release-notes/release-notes-dialog.component'
import { apiBaseUrl, buildInfo } from '@/environments/environment'

/** Paramètres › Compte et appareil: the signed-in account, the versions of the interface and the API, the iPhone app's bridge. */
@Component({
  selector: 'app-settings-account',
  standalone: true,
  imports: [BuildVersionComponent, MatButtonModule, MatIconModule],
  template: `
    <section class="lo-panel" aria-labelledby="account-title">
      <h2 id="account-title">Compte</h2>
      <p>{{ auth.user()?.email ?? 'Compte du foyer' }}</p>
      <p class="lo-muted lo-small">Connexion avec Google, gérée par LifeOS API, qui conserve aussi les données du foyer.</p>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      <div class="lo-phone-only">
        <button mat-stroked-button type="button" [disabled]="busy()" (click)="signOut()"><mat-icon svgIcon="logout" />Déconnexion</button>
      </div>
    </section>

    <section class="lo-panel" aria-labelledby="versions-title">
      <h2 id="versions-title">Versions</h2>
      <dl class="versions">
        <dt>Interface</dt><dd><app-build-version component="UI" [info]="buildInfo" /></dd>
        <dt>API</dt><dd><app-build-version component="API" [info]="apiBuildInfo()" [status]="apiBuildStatus()" /></dd>
        <dt>Adresse de l’API</dt><dd>{{ apiUrl || 'Non configurée' }}</dd>
      </dl>
      <div><button mat-stroked-button type="button" (click)="showReleaseNotes()">Voir les nouveautés</button></div>
    </section>

    @if (bridgeStatus() !== 'web') {
      <section class="lo-panel" aria-labelledby="iphone-title">
        <h2 id="iphone-title">iPhone</h2>
        <dl class="versions">
          <dt>Pont natif</dt>
          <dd>{{ bridgeStatus() === 'available' ? 'Disponible' : 'Non enregistré : reconstruire dans Xcode' }}</dd>
          @if (deepLink.lastError()) { <dt>Incident ouverture de lien</dt><dd role="alert">{{ deepLink.lastError() }}</dd> }
          <dt>Synchronisation</dt>
          <dd>
            @switch (nativeSync.syncStatus()) {
              @case ('synced') { À jour }
              @case ('syncing') { Synchronisation en cours… }
              @case ('stale') { Données en cache (réseau indisponible) }
              @case ('error') { <span class="lo-error-text">Erreur de synchronisation</span> }
              @default { En attente }
            }
          </dd>
          @if (nativeSync.lastSyncError()) { <dt>Dernier incident</dt><dd class="lo-error-text">{{ nativeSync.lastSyncError() }}</dd> }
          @if (nativeSync.lastSyncedAt()) { <dt>Dernière synchronisation</dt><dd>{{ nativeSync.lastSyncedAt() }}</dd> }
        </dl>
        <div>
          <button mat-stroked-button type="button" [disabled]="busy() || nativeSync.syncStatus() === 'syncing'" (click)="triggerNativeSync()">
            <mat-icon svgIcon="sync" />Synchroniser maintenant</button>
        </div>
      </section>
    }
  `,
  styles: [`
    :host { display: flex; flex-direction: column; gap: 16px; }
    .lo-panel h2 { margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
    .versions { display: grid; grid-template-columns: 160px minmax(0, 1fr); gap: 12px; margin: 0; }
    .versions dt { font-weight: 500; }
    .versions dd { margin: 0; color: var(--mat-sys-on-surface-variant); overflow-wrap: anywhere; }
    @media (max-width: 560px) { .versions { grid-template-columns: minmax(0, 1fr); gap: 4px; } }
  `],
})
export class SettingsAccountComponent implements OnInit {
  private readonly api = inject(LifeosApiService)
  private readonly router = inject(Router)
  private readonly dialog = inject(MatDialog)
  readonly auth = inject(AuthService)
  readonly nativeSync = inject(NativeSyncService)
  readonly deepLink = inject(DeepLinkService)
  readonly bridgeStatus = nativeBridgeStatus
  readonly apiUrl = apiBaseUrl
  readonly buildInfo = buildInfo
  readonly apiBuildInfo = signal<BuildInfo | null>(null)
  readonly apiBuildStatus = signal(apiBaseUrl ? 'chargement…' : 'non configurée')
  readonly busy = signal(false)
  readonly error = signal('')

  ngOnInit(): void { void this.loadApiVersion() }

  showReleaseNotes(): void { openReleaseNotes(this.dialog, RELEASES) }

  private async loadApiVersion(): Promise<void> {
    if (!apiBaseUrl) return
    try {
      this.apiBuildInfo.set(parseApiBuildInfo(await firstValueFrom(this.api.get<unknown>('/version').pipe(timeout({ first: 5000 })))))
    } catch {
      this.apiBuildStatus.set('indisponible')
    }
  }

  async signOut(): Promise<void> {
    this.busy.set(true)
    this.error.set('')
    try {
      await this.nativeSync.purgeAll()
      await this.auth.signOut()
      await this.router.navigateByUrl('/login')
    } catch (error) {
      this.error.set(error instanceof Error ? error.message : 'Impossible de terminer la déconnexion.')
    } finally {
      this.busy.set(false)
    }
  }

  async triggerNativeSync(): Promise<void> {
    await this.nativeSync.syncNativeState()
  }
}
