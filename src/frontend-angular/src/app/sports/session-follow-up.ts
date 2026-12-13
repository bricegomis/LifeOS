import { dayMonth, decimal } from './sport-format.ts'
import type { GoalUnit, SessionAftermathDto, SessionLoadDto, SessionLoadLastDto, WeeklyGoalDto } from './sports.models.ts'

/**
 * Rules of the follow-up of a done session and of the growing goals (ADR 0036): load lines with the last time,
 * « Suites de la séance », and the target of each week of a volume goal growing by a percentage (same formula and
 * rounding as the API's WeeklyGoal.TargetFor).
 */

export const MAX_SESSION_PHOTOS = 6
export const MAX_AFTERMATH_DAYS = 14

function day(iso: string): Date { return new Date(`${iso}T12:00:00Z`) }
export function addDays(iso: string, days: number): string {
  const d = day(iso)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}
export function mondayOf(iso: string): string { return addDays(iso, -((day(iso).getUTCDay() + 6) % 7)) }

type Growing = Pick<WeeklyGoalDto, 'target' | 'unit' | 'growthPercent' | 'growthFrom'>

/** Target of the week of `monday`: fixed, or `target × (1 + g)^weeks` from `growthFrom`, rounded to 0.1 km, 0.01 h or 1 kcal. */
export function weekTarget(goal: Growing, monday: string): number {
  const { growthPercent: growth, growthFrom: from } = goal
  if (!growth || !from || monday <= from) return goal.target
  const weeks = Math.round((day(monday).getTime() - day(from).getTime()) / (7 * 86_400_000))
  const factor = goal.unit === 'km' ? 10 : goal.unit === 'hours' ? 100 : 1
  return Math.round(goal.target * (1 + growth / 100) ** weeks * factor) / factor
}

export function unitShort(unit: GoalUnit | null): string { return unit === 'km' ? 'km' : unit === 'hours' ? 'h' : unit === 'kcal' ? 'kcal' : '' }

export function amount(value: number, unit: GoalUnit | null): string {
  const digits = unit === 'kcal' ? 0 : Number.isInteger(value) ? 0 : unit === 'hours' ? 2 : 1
  return `${decimal(value, digits)} ${unitShort(unit)}`.trim()
}

/** The targets of `count` weeks from the week of `today`: « 14 déc. · 31,5 km ». */
export function upcomingTargets(goal: Growing, today: string, count = 4): { monday: string, label: string, current: boolean }[] {
  const first = mondayOf(today)
  return Array.from({ length: count }, (_, i) => {
    const monday = addDays(first, 7 * i)
    return { monday, label: `${dayMonth(monday)} · ${amount(weekTarget(goal, monday), goal.unit)}`, current: i === 0 }
  })
}

/** Preview of the goal window: the starting week and the next three. */
export function growthPreview(goal: Growing): string {
  if (!goal.growthPercent || !goal.growthFrom) return 'Sans progression, la cible reste la même chaque semaine.'
  const from = goal.growthFrom
  return [0, 1, 2, 3].map(i => {
    const monday = addDays(from, 7 * i)
    return `${i === 0 ? 'Semaine du ' : ''}${dayMonth(monday)} : ${amount(weekTarget(goal, monday), goal.unit)}`
  }).join(' · ')
}

/** « 40 kg · 5 × 8 · dur »; a missing value is left out. */
export function loadText(load: Pick<SessionLoadDto, 'loadKg' | 'sets' | 'reps' | 'note'>): string {
  const reps = load.sets && load.reps ? `${load.sets} × ${load.reps}` : load.sets ? `${load.sets} séries` : load.reps ? `${load.reps} reps` : ''
  return [load.loadKg !== null ? `${kg(load.loadKg)} kg` : '', reps, load.note ?? ''].filter(Boolean).join(' · ')
}

function kg(value: number): string { return decimal(value, Number.isInteger(value) ? 0 : value * 10 % 1 === 0 ? 1 : 2) }

/** « Dernière fois (3 déc.) : 37,5 kg · 5 × 8 · +2,5 kg »; empty the first time. */
export function lastTimeText(load: Pick<SessionLoadDto, 'last' | 'loadDeltaKg'>): string {
  const last: SessionLoadLastDto | null = load.last
  if (!last) return ''
  const delta = load.loadDeltaKg ? ` · ${load.loadDeltaKg > 0 ? '+' : '−'}${kg(Math.abs(load.loadDeltaKg))} kg` : load.loadDeltaKg === 0 ? ' · même charge' : ''
  return `Dernière fois (${dayMonth(last.date)}) : ${loadText(last) || 'sans valeur'}${delta}`
}

/** « 3 jours de gêne · Fessiers, Quadriceps · 8/10 » */
export function aftermathTitle(a: Pick<SessionAftermathDto, 'days' | 'zoneLabels' | 'maxIntensity'>): string {
  return `${a.days} jour${a.days > 1 ? 's' : ''} de gêne · ${a.zoneLabels.join(', ')} · ${a.maxIntensity}/10`
}

export function aftermathMeta(a: Pick<SessionAftermathDto, 'preventedTraining' | 'note'>): string {
  return (a.preventedTraining ? 'M’a empêché de m’entraîner' : 'Sans arrêt de l’entraînement') + (a.note ? ` · ${a.note}` : '')
}

/** A typed number, or null when empty; NaN stays NaN so the window can refuse it. */
export function optionalNumber(value: string | number | null | undefined): number | null {
  if (value === null || value === undefined) return null
  const text = String(value).trim().replace(',', '.')
  return text === '' ? null : Number(text)
}
