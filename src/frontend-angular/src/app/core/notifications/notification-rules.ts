/** A notification kept for the bell (ADR 0034). `url` is the app page it opens, as a hash route (`#/tasks/todo/…`). */
export interface NotificationDto {
  id: string
  kind: 'summary' | 'task' | 'streak' | 'claude' | 'test'
  title: string
  body: string
  url: string
  sentAt: string
  read: boolean
}

/** Something waiting to be treated (ADR 0034): Claude's proposals, Garmin late, the Outlook sync failing (ADR 0038), a missing statement; it stays until treated. */
export interface PendingItemDto {
  key: string
  group: 'proposals' | 'garmin' | 'bank'
  title: string
  detail: string
  url: string
}

/** The bell: what waits to be treated, then notifications of the last 30 days, newest first. */
export interface NotificationsDto { unread: number, items: NotificationDto[], pending: PendingItemDto[] }

const GROUP_ICONS: Record<PendingItemDto['group'], string> = { proposals: 'star_shine', garmin: 'sync_problem', bank: 'account_balance_wallet' }

/** The icon of an item of « À traiter »: its group's, the sessions to validate (ADR 0036) and Outlook (ADR 0038) apart. */
export function pendingIcon(group: PendingItemDto['group'], key = ''): string {
  if (key === 'outlook') return 'event_repeat'
  return key === 'sessions' ? 'pending_actions' : GROUP_ICONS[group] ?? 'notifications'
}

/** The bell's badge: unread notifications plus what waits to be treated. */
export function badgeCount(state: NotificationsDto | null): number {
  return state ? state.unread + (state.pending?.length ?? 0) : 0
}

export interface NotificationDay { label: string, items: NotificationDto[] }

const KIND_ICONS: Record<NotificationDto['kind'], string> = {
  summary: 'light_mode', task: 'task_alt', streak: 'local_fire_department', claude: 'star_shine', test: 'send',
}

const KIND_LABELS: Record<NotificationDto['kind'], string> = {
  summary: 'Résumé', task: 'Tâche à l’heure', streak: 'Série en jeu', claude: 'Message de Claude', test: 'Essai',
}

export function kindIcon(kind: NotificationDto['kind']): string { return KIND_ICONS[kind] ?? 'notifications' }
export function kindLabel(kind: NotificationDto['kind']): string { return KIND_LABELS[kind] ?? 'Notification' }

/** The Paris day of an instant, as yyyy-MM-dd. */
export function parisDay(instant: string | Date): string {
  return new Intl.DateTimeFormat('fr-CA', { timeZone: 'Europe/Paris' }).format(new Date(instant))
}

/** « 14:05 » in Paris. */
export function parisTime(instant: string): string {
  return new Intl.DateTimeFormat('fr-FR', { timeZone: 'Europe/Paris', hour: '2-digit', minute: '2-digit' }).format(new Date(instant))
}

/** Notifications grouped by Paris day: « Aujourd’hui », « Hier », then « lundi 7 décembre ». */
export function byDay(items: NotificationDto[], today: string): NotificationDay[] {
  const yesterday = parisDay(new Date(new Date(`${today}T12:00:00Z`).getTime() - 86_400_000))
  const days: NotificationDay[] = []
  for (const item of items) {
    const day = parisDay(item.sentAt)
    const label = day === today ? 'Aujourd’hui' : day === yesterday ? 'Hier'
      : new Intl.DateTimeFormat('fr-FR', { weekday: 'long', day: 'numeric', month: 'long', timeZone: 'UTC' }).format(new Date(`${day}T12:00:00Z`))
    const last = days[days.length - 1]
    if (last?.label === label) last.items.push(item)
    else days.push({ label, items: [item] })
  }
  return days
}

/** The router path of a notification's page: `#/tasks/todo/7` → `/tasks/todo/7`; anything else → the home. */
export function routeOf(url: string): string {
  return url.startsWith('#/') ? url.slice(1) : '/today'
}
