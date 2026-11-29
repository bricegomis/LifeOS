import { Component, inject } from '@angular/core'
import { MatProgressBarModule } from '@angular/material/progress-bar'
import { RouterOutlet } from '@angular/router'
import { PendingRequestsService } from '@/app/core/api/pending-requests'
import { AuthService } from '@/app/core/auth/auth.service'
import { AppUpdateService } from '@/app/core/navigation/app-update.service'
import { LastRouteService } from '@/app/core/navigation/last-route.service'
import { DeepLinkService } from '@/app/core/native/deep-link.service'
import { NativeSyncService } from '@/app/core/native/native-sync.service'

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [MatProgressBarModule, RouterOutlet],
  template: `
    @if (pending.visible()) { <mat-progress-bar class="pending-bar" mode="indeterminate" aria-label="Chargement en cours" /> }
    <router-outlet />
  `,
  // Above every page and dialog, under the iPhone status bar; it takes no room and no click.
  styles: [`.pending-bar { position: fixed; top: env(safe-area-inset-top); left: 0; right: 0; z-index: 2000; pointer-events: none; }`],
})
export class AppComponent {
  private readonly auth = inject(AuthService)
  private readonly deepLink = inject(DeepLinkService)
  private readonly nativeSync = inject(NativeSyncService)
  private readonly lastRoute = inject(LastRouteService)
  private readonly appUpdate = inject(AppUpdateService)
  readonly pending = inject(PendingRequestsService)

  constructor() {
    void this.auth.initialize()
    void this.deepLink.initListeners()
    void this.nativeSync.initListeners()
    this.lastRoute.initListeners()
    this.appUpdate.initListeners()
  }
}
