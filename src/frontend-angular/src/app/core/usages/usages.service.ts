import { computed, inject, Injectable, signal } from '@angular/core'
import { firstValueFrom } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { AuthService } from '@/app/core/auth/auth.service'
import { effectiveOff } from './usages'

export interface UsagesDto { disabled: string[], chosen: boolean }

/**
 * The usages of the signed-in account (ADR 0043). The last answer is kept on the device, so the menu is
 * right at once and without network.
 */
@Injectable({ providedIn: 'root' })
export class UsagesService {
  private readonly api = inject(LifeosApiService)
  private readonly auth = inject(AuthService)
  private readonly state = signal<UsagesDto | null>(null)
  private owner = ''
  private loading: Promise<void> | null = null

  readonly disabled = computed(() => this.state()?.disabled ?? [])
  readonly off = computed(() => effectiveOff(this.disabled()))
  /** False only when the API said this account never chose. */
  readonly mustChoose = computed(() => this.state()?.chosen === false)

  /** Loads once per account; a failed read leaves the device's copy, or everything on. */
  ensureLoaded(): Promise<void> {
    const email = this.auth.user()?.email ?? ''
    if (email !== this.owner) {
      this.owner = email
      this.loading = null
      this.state.set(null)
    }
    if (!this.loading) {
      const saved = this.saved()
      this.state.set(saved)
      const read = this.refresh()
      // With a copy that already chose, the app opens at once and the answer updates it.
      this.loading = saved?.chosen ? Promise.resolve() : read
    }
    return this.loading
  }

  async refresh(): Promise<void> {
    try { this.keep(await firstValueFrom(this.api.get<UsagesDto>('/households/usages'))) } catch { /* offline: the copy stays */ }
  }

  async choose(disabled: readonly string[]): Promise<void> {
    this.keep(await firstValueFrom(this.api.put<UsagesDto>('/households/usages', { disabled })))
  }

  /** Signing out leaves nothing of the account on the device. */
  forget(): void {
    try { if (this.owner) localStorage.removeItem(this.key) } catch { /* private mode */ }
    this.owner = ''
    this.loading = null
    this.state.set(null)
  }

  private get key(): string { return `lifeos.usages:${this.owner}` }

  private saved(): UsagesDto | null {
    try { return JSON.parse(localStorage.getItem(this.key) ?? 'null') as UsagesDto | null } catch { return null }
  }

  private keep(value: UsagesDto): void {
    this.state.set(value)
    try { localStorage.setItem(this.key, JSON.stringify(value)) } catch { /* private mode */ }
  }
}
