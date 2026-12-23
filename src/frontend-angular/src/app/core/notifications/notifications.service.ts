import { computed, inject, Injectable, signal } from '@angular/core'
import { firstValueFrom } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { leavesOnceSeen, withoutRemoved, type NotificationsDto, type PendingItemDto } from './notification-rules'

/** The bell (ADR 0034): the account's notifications, refreshed on demand; the shell shows the unread count. */
@Injectable({ providedIn: 'root' })
export class NotificationsService {
  private readonly api = inject(LifeosApiService)
  private readonly read = signal<NotificationsDto | null>(null)
  /** Deleted on this device: hidden at once, whatever a reading started before the deletion brings back. */
  private readonly removed = signal<ReadonlySet<string>>(new Set())
  readonly state = computed(() => withoutRemoved(this.read(), this.removed()))
  private loading: Promise<boolean> | null = null

  /** Reloads the list; a refresh already running is shared. A failure keeps what was shown and gives false. */
  refresh(): Promise<boolean> {
    this.loading ??= firstValueFrom(this.api.get<NotificationsDto>('/reminders/notifications'))
      .then(state => { this.read.set(state); return true }, () => false)
      .finally(() => { this.loading = null })
    return this.loading
  }

  async markRead(id: string): Promise<void> {
    const state = this.read()
    if (state?.items.some(item => item.id === id && !item.read)) {
      this.read.set({ ...state, unread: Math.max(0, state.unread - 1), items: state.items.map(item => item.id === id ? { ...item, read: true } : item) })
    }
    await firstValueFrom(this.api.post(`/reminders/notifications/${encodeURIComponent(id)}/read`)).catch(() => undefined)
  }

  /** Deletes a notification, hidden at once; it comes back when the API refuses. */
  async remove(id: string): Promise<void> {
    this.removed.update(ids => new Set(ids).add(id))
    try { await firstValueFrom(this.api.delete(`/reminders/notifications/${encodeURIComponent(id)}`)) }
    catch (error) { this.show(id); throw error }
  }

  /** Brings back a notification just deleted. */
  async restore(id: string): Promise<void> {
    await firstValueFrom(this.api.post(`/reminders/notifications/${encodeURIComponent(id)}/restore`))
    // A reading already running may have started before: read again after it.
    await this.loading
    await this.refresh()
    this.show(id)
  }

  private show(id: string): void {
    this.removed.update(ids => new Set([...ids].filter(other => other !== id)))
  }

  /** Claude's suggestions leave « À traiter » once seen (not the planner's proposals); the suggestions stay in their module and a new one brings the item back. */
  async markPendingSeen(item: PendingItemDto): Promise<void> {
    if (!leavesOnceSeen(item)) return
    const state = this.read()
    if (state) this.read.set({ ...state, pending: state.pending.filter(p => p.key !== item.key) })
    await firstValueFrom(this.api.post(`/reminders/pending-items/${encodeURIComponent(item.key)}/read`)).catch(() => undefined)
  }

  async markAllRead(): Promise<void> {
    await firstValueFrom(this.api.post('/reminders/notifications/read'))
    const state = this.read()
    if (state) this.read.set({ ...state, unread: 0, pending: state.pending.filter(p => !leavesOnceSeen(p)), items: state.items.map(item => ({ ...item, read: true })) })
  }
}
