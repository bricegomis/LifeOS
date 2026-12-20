import type { WorkdayDto, WorkdayStatus } from './planning.models'

/** Day statuses of the Semainier (ADR 0039): what the day header shows; Claude reads them, the app changes nothing else. */

export interface WorkdayChoice { status: WorkdayStatus, label: string, icon: string }

export const WORKDAY_CHOICES: readonly WorkdayChoice[] = [
  { status: 'office', label: 'Au bureau', icon: 'apartment' },
  { status: 'remote', label: 'Télétravail', icon: 'home_work' },
  { status: 'travel', label: 'En déplacement', icon: 'luggage' },
  { status: 'off', label: 'Congé', icon: 'beach_access' },
]

export function workdayChoice(status: WorkdayStatus): WorkdayChoice {
  return WORKDAY_CHOICES.find(c => c.status === status) ?? WORKDAY_CHOICES[0]!
}

/** The main profile's status per day, the only one the page shows. */
export function mainWorkdays(list: readonly WorkdayDto[]): Map<string, WorkdayDto> {
  return new Map(list.filter(w => w.main).map(w => [w.date, w]))
}

/** The column is tinted on a day away from the office: remote, travel or off. */
export function isAwayDay(workday: WorkdayDto | undefined): boolean { return !!workday && workday.status !== 'office' }

/** « Télétravail · retour 14 h » for a title or an aria-label. */
export function workdayTitle(workday: WorkdayDto): string {
  const label = workdayChoice(workday.status).label
  return workday.note ? `${label} · ${workday.note}` : label
}
