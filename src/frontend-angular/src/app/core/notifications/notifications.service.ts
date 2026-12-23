import { inject, Injectable, signal } from '@angular/core'
import { firstValueFrom } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { leavesOnceSeen, type NotificationsDto, type PendingItemDto } from './notification-rules'

/** The bell (ADR 0034): the account's notifications, refreshed on demand; the shell shows the unread count. */
@Injectable({ providedIn: 'root' })
export class NotificationsService {
  private readonly api = inject(LifeosApiService)
  readonly state = signal<NotificationsDto | null>(null)
  private loading: Promise<boolean> | null = null

  /** Reloads the list; a refresh already running is shared. A failure keeps what was shown and gives false. */
  refresh(): Promise<boolean> {
    this.loading ??= firstValueFrom(this.api.get<NotificationsDto>('/reminders/notifications'))
      .then(state => { this.state.set(state); return true }, () => false)
      .finally(() => { this.loading = null })
    return this.loading
  }

  async markRead(id: string): Promise<void> {
    const state = this.state()
    if (state?.items.some(item => item.id === id && !item.read)) {
      this.state.set({ ...state, unread: Math.max(0, state.unread - 1), items: state.items.map(item => item.id === id ? { ...item, read: true } : item) })
    }
    await firstValueFrom(this.api.post(`/reminders/notifications/${encodeURIComponent(id)}/read`)).catch(() => undefined)
  }

  /** Claude's suggestions leave « À traiter » once seen (not the planner's proposals); the suggestions stay in their module and a new one brings the item back. */
  async markPendingSeen(item: PendingItemDto): Promise<void> {
    if (!leavesOnceSeen(item)) return
    const state = this.state()
    if (state) this.state.set({ ...state, pending: state.pending.filter(p => p.key !== item.key) })
    await firstValueFrom(this.api.post(`/reminders/pending-items/${encodeURIComponent(item.key)}/read`)).catch(() => undefined)
  }

  async markAllRead(): Promise<void> {
    await firstValueFrom(this.api.post('/reminders/notifications/read'))
    const state = this.state()
    if (state) this.state.set({ ...state, unread: 0, pending: state.pending.filter(p => !leavesOnceSeen(p)), items: state.items.map(item => ({ ...item, read: true })) })
  }
}
