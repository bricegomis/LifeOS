import { inject, Injectable, signal } from '@angular/core'
import { firstValueFrom } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import type { NotificationsDto } from './notification-rules'

/** The bell (ADR 0034): the account's notifications, refreshed on demand; the shell shows the unread count. */
@Injectable({ providedIn: 'root' })
export class NotificationsService {
  private readonly api = inject(LifeosApiService)
  readonly state = signal<NotificationsDto | null>(null)
  private loading: Promise<void> | null = null

  /** Reloads the list; a refresh already running is shared. A failure keeps what was shown. */
  refresh(): Promise<void> {
    this.loading ??= firstValueFrom(this.api.get<NotificationsDto>('/reminders/notifications'))
      .then(state => this.state.set(state), () => undefined)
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

  async markAllRead(): Promise<void> {
    await firstValueFrom(this.api.post('/reminders/notifications/read'))
    const state = this.state()
    if (state) this.state.set({ ...state, unread: 0, items: state.items.map(item => ({ ...item, read: true })) })
  }
}
