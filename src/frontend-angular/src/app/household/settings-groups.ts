import { outlookView, type OutlookConnectionDto } from './outlook-sync-rules.ts'
import { enabledCount, USAGES } from '../core/usages/usages.ts'
import { timeField, type ReminderSettings } from './reminder-rules.ts'
import { plural } from '../shared/plural.ts'

/** The groups of Paramètres (2026-12-15): a summary of six lines, each opening its own page `/settings/{path}`. */
export type SettingsGroupPath = 'household' | 'usages' | 'notifications' | 'calendar' | 'assistant' | 'account'

export interface SettingsGroup { path: SettingsGroupPath, title: string, icon: string }

export const SETTINGS_GROUPS: readonly SettingsGroup[] = [
  { path: 'household', title: 'Foyer', icon: 'groups' },
  { path: 'usages', title: 'Usages', icon: 'tune' },
  { path: 'notifications', title: 'Notifications', icon: 'notifications' },
  { path: 'calendar', title: 'Calendrier', icon: 'event_repeat' },
  { path: 'assistant', title: 'Assistant', icon: 'star_shine' },
  { path: 'account', title: 'Compte et appareil', icon: 'manage_accounts' },
]

/** The group a settings address opens (`/settings/calendar` → calendar), or null for the summary itself. */
export function settingsGroupOf(path: string): SettingsGroup | null {
  const match = /^\/settings\/([^/?#(]+)/.exec(path)
  return SETTINGS_GROUPS.find(group => group.path === match?.[1]) ?? null
}

/** The old anchors of the single page (`/settings#outlook`) and where they now lead. */
export function groupOfFragment(fragment: string | null): SettingsGroupPath | null {
  switch (fragment) {
    case 'profiles': return 'household'
    case 'notifications': return 'notifications'
    case 'outlook': case 'calendar': return 'calendar'
    case 'assistants': return 'assistant'
    case 'account': case 'versions': case 'iphone': return 'account'
    default: return null
  }
}

/** What the summary knows of each group; null while it is not loaded, or when its request failed. */
export interface SettingsFacts {
  profiles: { displayName: string }[] | null
  reminders: ReminderSettings | null
  outlook: OutlookConnectionDto | null
  /** Whether the .ics address exists. */
  feedActive: boolean | null
  assistants: { clientName: string }[] | null
  tipsEnabled: boolean
  /** The usages switched off (ADR 0044). */
  disabledUsages: readonly string[]
  email: string | null
}

/** One line of the summary: what the group holds now; alert when something needs the user (Outlook to reconnect). */
export interface SettingsLine { sub: string, alert: boolean }

function hour(value: string | null): string | null {
  const field = timeField(value)
  return field ? field.replace(/^0(\d)/, '$1') : null
}

/** « Matin 7:30 · Midi 12:30 · Soir 20:00 », only the moments that have a time. */
export function remindersLine(settings: ReminderSettings): string {
  const times = [['Matin', settings.morningAt], ['Midi', settings.noonAt], ['Soir', settings.eveningAt]]
    .map(([label, at]) => [label, hour(at ?? null)] as const).filter(([, at]) => at !== null).map(([label, at]) => `${label} ${at}`)
  return times.length ? times.join(' · ') : 'Aucun résumé'
}

function calendarLine(outlook: OutlookConnectionDto | null, feedActive: boolean | null, now: Date): SettingsLine {
  const feed = feedActive === null ? null : feedActive ? '.ics active' : '.ics inactive'
  const view = outlook ? outlookView(outlook, now) : null
  const sync = view === 'ok' ? 'Outlook à jour'
    : view === 'reconnect' ? 'Outlook à reconnecter'
    : view === 'failing' ? 'Outlook n’est plus mis à jour'
    : view === 'code' ? 'Connexion à Outlook en cours'
    : view === 'off' ? 'Outlook non connecté'
    : null
  return { sub: [sync, feed].filter(Boolean).join(' · '), alert: view === 'reconnect' || view === 'failing' }
}

function assistantLine(assistants: { clientName: string }[] | null, tipsEnabled: boolean): string {
  const tips = tipsEnabled ? 'astuces activées' : 'astuces coupées'
  if (assistants === null) return tips
  const names = [...new Set(assistants.map(assistant => assistant.clientName))]
  const who = names.length === 0 ? 'Aucun assistant'
    : names.length === 1 ? `${names[0]} connecté`
    : `${names.length} assistants connectés`
  return `${who} · ${tips}`
}

/** The summary line of each group, in the groups' order. */
export function settingsLines(facts: SettingsFacts, now: Date = new Date()): Record<SettingsGroupPath, SettingsLine> {
  const profiles = facts.profiles
  return {
    household: {
      sub: profiles === null ? '' : profiles.length === 0 ? 'Aucun profil'
        : `${profiles.length} profil${profiles.length > 1 ? 's' : ''} · ${profiles.map(profile => profile.displayName).join(', ')}`,
      alert: false,
    },
    usages: { sub: `${plural(enabledCount(facts.disabledUsages), 'activé')} sur ${USAGES.length}`, alert: false },
    notifications: { sub: facts.reminders ? remindersLine(facts.reminders) : '', alert: false },
    calendar: calendarLine(facts.outlook, facts.feedActive, now),
    assistant: { sub: assistantLine(facts.assistants, facts.tipsEnabled), alert: false },
    account: { sub: [facts.email, 'versions'].filter(Boolean).join(' · '), alert: false },
  }
}
