import { parisDay, parisTime } from '../core/notifications/notification-rules.ts'

/** The household's link to its Outlook.com calendar as the API gives it (ADR 0038). */
export interface OutlookConnectionDto {
  /** unconfigured: no Microsoft application on the server; code: a sign-in waits for the code to be typed. */
  status: 'unconfigured' | 'off' | 'code' | 'on'
  account: string | null
  /** Null until the first pass creates the calendar. */
  calendarName: string | null
  lastCheckedAt: string | null
  lastSentAt: string | null
  needsReconnect: boolean
  failingSince: string | null
  lastError: string | null
  pendingChanges: number
  userCode: string | null
  verificationUri: string | null
  codeExpiresAt: string | null
  pollSeconds: number
  /** Why a sign-in just ended without connecting; only in the poll's answer. */
  message?: string | null
}

export const outlookConnection = '/planning/outlook-connection'

/** After an hour of failures the section says so, as « À traiter » does. */
export const OUTLOOK_LATE_MS = 60 * 60 * 1000

export type OutlookView = 'unconfigured' | 'off' | 'code' | 'ok' | 'failing' | 'reconnect'

/** What the section shows: the sign-in steps, the state of a working sync, or what blocks it. */
export function outlookView(c: OutlookConnectionDto | null, now: Date = new Date()): OutlookView {
  if (!c) return 'off'
  if (c.status !== 'on') return c.status
  if (c.needsReconnect) return 'reconnect'
  if (c.failingSince && now.getTime() - new Date(c.failingSince).getTime() >= OUTLOOK_LATE_MS) return 'failing'
  return 'ok'
}

/** « 14:32 » today in Paris, else « 12 déc. à 14:32 ». */
export function outlookWhen(instant: string, now: Date = new Date()): string {
  if (parisDay(instant) === parisDay(now)) return parisTime(instant)
  const day = new Intl.DateTimeFormat('fr-FR', { timeZone: 'Europe/Paris', day: 'numeric', month: 'short' }).format(new Date(instant))
  return `${day} à ${parisTime(instant)}`
}

function changes(n: number): string {
  return n === 1 ? '1 changement en attente' : `${n} changements en attente`
}

/** The « État » line of a connected sync. */
export function outlookStateLine(c: OutlookConnectionDto, now: Date = new Date()): string {
  const view = outlookView(c, now)
  if (view === 'reconnect' || view === 'failing') {
    const last = c.lastSentAt ? `Dernier envoi réussi ${outlookWhen(c.lastSentAt, now).includes(' à ') ? 'le ' : 'à '}${outlookWhen(c.lastSentAt, now)}` : 'Rien d’envoyé encore'
    return c.pendingChanges > 0 ? `${last} ; ${changes(c.pendingChanges)}` : last
  }
  if (!c.calendarName) return 'Création du calendrier dans la minute…'
  if (c.pendingChanges > 0) return `${changes(c.pendingChanges)} : envoi dans la minute`
  if (c.lastSentAt) {
    const when = outlookWhen(c.lastSentAt, now)
    return `À jour · dernier envoi ${when.includes(' à ') ? 'le ' : 'à '}${when}`
  }
  return 'À jour'
}

/** How often the app asks whether the code was typed: Microsoft's interval, never under 3 s. */
export function pollDelayMs(c: OutlookConnectionDto): number {
  return Math.max(3, c.pollSeconds || 5) * 1000
}
