import { inject, Injectable } from '@angular/core'
import { Router } from '@angular/router'
import { AuthService } from '@/app/core/auth/auth.service'
import { NativeSyncService } from '@/app/core/native/native-sync.service'
import { OfflineService } from '@/app/core/offline/offline.service'
import { UsagesService } from '@/app/core/usages/usages.service'

/** The one way to sign out: nothing of the account stays on the device, wherever the button is. */
@Injectable({ providedIn: 'root' })
export class SignOutService {
  private readonly auth = inject(AuthService)
  private readonly offline = inject(OfflineService)
  private readonly nativeSync = inject(NativeSyncService)
  private readonly router = inject(Router)
  private readonly usages = inject(UsagesService)

  /** Signs out even when the native data could not be erased; that failure is thrown at the end. */
  async signOut(): Promise<void> {
    let purgeError: unknown
    try { await this.nativeSync.purgeAll() } catch (error) { purgeError = error }
    this.offline.clear()
    this.usages.forget()
    await this.auth.signOut()
    await this.router.navigateByUrl('/login')
    if (purgeError) throw purgeError
  }
}
