import { integer } from './sport-format.ts'
import type { ChallengeReportDto, ChallengeUnit } from './sports.models.ts'

/** Weekly levels of the challenges (ADR 0045): texts and amounts of the « Défis de la semaine » tab. */

/** « 35, 45 ; 55 » as sorted distinct totals; null when something else is typed. */
export function parseLevels(text: string): number[] | null {
  const parts = text.split(/[\s,;]+/).filter(Boolean)
  if (parts.some(part => !/^\d{1,6}$/.test(part))) return null
  const levels = [...new Set(parts.map(Number))].sort((a, b) => a - b)
  return levels.length <= 12 && levels.every(level => level >= 1 && level <= 100000) ? levels : null
}

/** A seventh of the week, rounded up: the daily target of a level. */
export function dailyShare(weeklyTarget: number): number { return Math.ceil(weeklyTarget / 7) }

/** Three sets for a day's share: about a quarter, about a half (by fives from 20 on), all of it. */
export function weekSteps(dailyTarget: number): number[] {
  const part = (value: number): number => dailyTarget >= 20 ? Math.max(5, Math.round(value / 5) * 5) : Math.ceil(value)
  return [...new Set([part(dailyTarget / 4), part(dailyTarget / 2), dailyTarget])]
}

function amount(unit: ChallengeUnit, value: number): string { return unit === 'minutes' ? `${integer(value)} min` : integer(value) }

export interface WeekLevelView {
  title: string
  total: string
  target: string
  percent: number
  message: string
  chips: { target: string, current: boolean, won: boolean }[]
  steps: { value: number, label: string }[]
  /** The next level to accept or refuse. */
  proposal: { target: number, text: string, accept: string, keep: string } | null
  /** A higher level that starts on Monday: it can be cancelled until then. */
  upcoming: string
  /** The level just below, offered to restart gently. */
  lower: number | null
}

export function weekLevel(report: ChallengeReportDto): WeekLevelView | null {
  const { week, challenge: { unit } } = report
  if (!week) return null
  const left = week.target - week.total
  const { proposedTarget: next } = week
  return {
    title: week.level ? `Niveau ${week.level} sur ${week.levels.length}, cette semaine` : 'Cette semaine',
    total: amount(unit, week.total),
    target: amount(unit, week.target),
    percent: Math.min(100, week.total * 100 / week.target),
    message: left <= 0 ? 'Semaine réussie' : `encore ${amount(unit, left)}`,
    chips: week.levels.map(level => ({ target: integer(level.target), current: level.target === week.target, won: level.won })),
    steps: weekSteps(dailyShare(week.target)).map(value => ({ value, label: `+ ${value}` })),
    proposal: next ? {
      target: next, text: `Tu as réussi une semaine à ${amount(unit, week.target)}. Passer à ${amount(unit, next)}, soit ${amount(unit, dailyShare(next))} par jour ?`,
      accept: `Passer à ${amount(unit, next)}`, keep: `Rester à ${amount(unit, week.target)}`,
    } : null,
    upcoming: week.nextWeekTarget ? `Niveau suivant dès lundi : ${amount(unit, week.nextWeekTarget)} par semaine.` : '',
    lower: week.level > 1 ? week.levels[week.level - 2]!.target : null,
  }
}
