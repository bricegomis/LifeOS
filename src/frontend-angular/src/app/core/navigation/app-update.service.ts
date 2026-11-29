import { DestroyRef, inject, Injectable } from '@angular/core'
import { MatDialog } from '@angular/material/dialog'
import { MatSnackBar } from '@angular/material/snack-bar'
import { SwUpdate, type VersionReadyEvent } from '@angular/service-worker'
import { filter } from 'rxjs'
import { reloadsWithoutAsking } from '@/app/core/navigation/app-update'

/**
 * Brings the installed web app to the version just deployed (ADR 0024), so the home screen icon never has to
 * be removed and added again: it looks for a new version when the app opens and each time it comes back to the
 * screen, reloads at once when nothing is under way, otherwise offers « Recharger ».
 */
@Injectable({ providedIn: 'root' })
export class AppUpdateService {
  private readonly updates = inject(SwUpdate)
  private readonly dialog = inject(MatDialog)
  private readonly snackBar = inject(MatSnackBar)
  private readonly destroyRef = inject(DestroyRef)
  private resumedAt = Date.now()
  private asked = false

  initListeners(): void {
    if (!this.updates.isEnabled) return
    const ready = this.updates.versionUpdates
      .pipe(filter((event): event is VersionReadyEvent => event.type === 'VERSION_READY'))
      .subscribe(() => this.onReady())
    // The cached version is broken (files gone from the server and from the cache): only a reload helps.
    const broken = this.updates.unrecoverable.subscribe(() => window.location.reload())
    const visible = () => {
      if (document.visibilityState !== 'visible') return
      this.resumedAt = Date.now()
      void this.check()
    }
    document.addEventListener('visibilitychange', visible)
    this.destroyRef.onDestroy(() => {
      ready.unsubscribe()
      broken.unsubscribe()
      document.removeEventListener('visibilitychange', visible)
    })
    void this.check()
  }

  private async check(): Promise<void> {
    try { await this.updates.checkForUpdate() } catch { /* offline: the next return to the screen checks again */ }
  }

  private onReady(): void {
    const windowOpen = this.dialog.openDialogs.length > 0
    if (reloadsWithoutAsking(Date.now(), this.resumedAt, windowOpen)) { void this.reload(); return }
    if (this.asked) return
    this.asked = true
    this.snackBar.open('Nouvelle version de LifeOS disponible', 'Recharger')
      .onAction().subscribe(() => void this.reload())
  }

  private async reload(): Promise<void> {
    try { await this.updates.activateUpdate() } catch { /* the reload still fetches the new version */ }
    window.location.reload()
  }
}
