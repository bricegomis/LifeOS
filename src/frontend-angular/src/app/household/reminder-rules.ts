/** Reminder settings as the API returns them (ADR 0024); times are "hh:mm:ss" or null. */
export interface ReminderSettings {
  available: boolean
  publicKey: string | null
  morningAt: string | null
  noonAt: string | null
  eveningAt: string | null
  supplements: boolean
  sportRoutines: boolean
  tasks: boolean
  eveningRecap: boolean
  timedTasks: boolean
  /** Time of « Série en jeu » (ADR 0034), null = off. */
  streakAt: string | null
  /** Times of « Routines à avancer » (ADR 0034), empty = off. */
  routineNudgesAt: string[]
  goals: boolean
  pendingProposals: boolean
  pendingGarmin: boolean
  pendingBank: boolean
  /** Claude's messages (MCP tool send_notification, at most 5 a day). */
  claudeMessages: boolean
  devices: number
}

/** "07:30:00" → "07:30" for a time field; null → "". */
export function timeField(value: string | null): string {
  return value ? value.slice(0, 5) : ''
}

/** A time field back to the API: "" means no reminder at that moment. */
export function timeValue(field: string): string | null {
  return /^\d{2}:\d{2}$/.test(field.trim()) ? `${field.trim()}:00` : null
}

/** The most « Routines à avancer » times the API keeps. */
export const MAX_ROUTINE_NUDGES = 12

/** The times typed for « Routines à avancer », back to the API: in order, once each, empty fields left out. */
export function nudgeTimes(fields: string[]): string[] {
  return [...new Set(fields.map(timeValue).filter(t => t !== null))].sort()
}

/** The time proposed for one more nudge: an hour after the latest, at most 22:00; 12:00 first. */
export function nextNudge(fields: string[]): string {
  const last = nudgeTimes(fields).at(-1)
  return last ? `${String(Math.min(22, Number(last.slice(0, 2)) + 1)).padStart(2, '0')}:00` : '12:00'
}

/** The order the API asks for: morning, then noon, then evening, among the times given. */
export function timesInOrder(morning: string, noon: string, evening: string): boolean {
  const given = [morning, noon, evening].map(t => t.trim()).filter(Boolean)
  return given.every((time, i) => i === 0 || given[i - 1]! < time)
}

/** Why this device cannot receive notifications, or null when it can (ADR 0024: iOS 16.4+, web app on the home screen). */
export function pushBlocker(env: { serviceWorker: boolean, pushManager: boolean, standalone: boolean, ios: boolean, native: boolean }): string | null {
  if (env.native) return 'L’app iPhone installée depuis Xcode ne reçoit pas les notifications : utilise la web app ajoutée à l’écran d’accueil.'
  if (env.ios && !env.standalone) return 'Sur iPhone, ajoute d’abord LifeOS à l’écran d’accueil (Partager › Sur l’écran d’accueil), puis ouvre-le depuis son icône.'
  if (!env.serviceWorker || !env.pushManager) return 'Ce navigateur ne reçoit pas les notifications (iOS 16.4 ou plus demandé).'
  return null
}

/** The VAPID public key (base64url) as the bytes PushManager.subscribe expects. */
export function keyBytes(base64Url: string): Uint8Array {
  const base64 = (base64Url + '='.repeat((4 - base64Url.length % 4) % 4)).replace(/-/g, '+').replace(/_/g, '/')
  return Uint8Array.from(atob(base64), c => c.charCodeAt(0))
}
