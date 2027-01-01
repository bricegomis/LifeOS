/** A notification kept for the bell (ADR 0034). `url` is the app page it opens, as a hash route (`#/tasks/todo/…`). */
export interface NotificationDto {
  id: string
  kind: 'summary' | 'task' | 'streak' | 'routine' | 'claude' | 'test'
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

/**
 * Claude's suggestions leave « À traiter » once seen; the meals and sessions proposed in the planner (`planning`) are dated and
 * wait until accepted, refused or expired.
 */
export function leavesOnceSeen(item: PendingItemDto): boolean { return item.group === 'proposals' && item.key !== 'planning' }

/** The bell's badge: unread notifications plus what waits to be treated. */
export function badgeCount(state: NotificationsDto | null): number {
  return state ? state.unread + (state.pending?.length ?? 0) : 0
}

/** The bell without the notifications just deleted on this device, which a reading started before may still hold. */
export function withoutRemoved(state: NotificationsDto | null, removed: ReadonlySet<string>): NotificationsDto | null {
  if (!state || !state.items.some(item => removed.has(item.id))) return state
  const gone = state.items.filter(item => removed.has(item.id) && !item.read).length
  return { ...state, unread: Math.max(0, state.unread - gone), items: state.items.filter(item => !removed.has(item.id)) }
}

export interface NotificationDay { label: string, items: NotificationDto[] }

const KIND_ICONS: Record<NotificationDto['kind'], string> = {
  summary: 'light_mode', task: 'task_alt', streak: 'local_fire_department', routine: 'fitness_center', claude: 'star_shine', test: 'send',
}

const KIND_LABELS: Record<NotificationDto['kind'], string> = {
  summary: 'Résumé', task: 'Tâche à l’heure', streak: 'Série en jeu', routine: 'Routines à avancer', claude: 'Message de Claude', test: 'Essai',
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

/** « Aujourd’hui », « Hier », then « lundi 7 décembre », for a Paris day against today's. */
function dayLabel(day: string, today: string): string {
  const yesterday = parisDay(new Date(new Date(`${today}T12:00:00Z`).getTime() - 86_400_000))
  return day === today ? 'Aujourd’hui' : day === yesterday ? 'Hier'
    : new Intl.DateTimeFormat('fr-FR', { weekday: 'long', day: 'numeric', month: 'long', timeZone: 'UTC' }).format(new Date(`${day}T12:00:00Z`))
}

/** « Hier à 20:00 », in Paris. */
export function dayTimeLabel(instant: string, today: string): string {
  return `${dayLabel(parisDay(instant), today)} à ${parisTime(instant)}`
}

/** Notifications grouped by Paris day: « Aujourd’hui », « Hier », then « lundi 7 décembre ». */
export function byDay(items: NotificationDto[], today: string): NotificationDay[] {
  const days: NotificationDay[] = []
  for (const item of items) {
    const label = dayLabel(parisDay(item.sentAt), today)
    const last = days[days.length - 1]
    if (last?.label === label) last.items.push(item)
    else days.push({ label, items: [item] })
  }
  return days
}

/** The pages a notification leads to, the closest first. */
const OPEN_LABELS: [prefix: string, label: string][] = [
  ['/tasks/todo/', 'Ouvrir la tâche'], ['/tasks/routine/', 'Ouvrir la routine'], ['/tasks', 'Ouvrir Tâches'],
  ['/planning', 'Ouvrir le Semainier'], ['/sports', 'Ouvrir Sport'], ['/now', 'Ouvrir Aujourd’hui'], ['/today', 'Ouvrir Aujourd’hui'],
]

/** The button of a notification's message, named after the page it leads to. */
export function openLabel(url: string): string {
  const route = routeOf(url)
  return OPEN_LABELS.find(([prefix]) => route.startsWith(prefix))?.[1] ?? 'Ouvrir la page concernée'
}

/** The router path of a notification's page: `#/tasks/todo/7` → `/tasks/todo/7`; anything else → the home. */
export function routeOf(url: string): string {
  return url.startsWith('#/') ? url.slice(1) : '/today'
}
