import { addMonths, dayLabel, monthOf } from './budget-rules.ts'

/** The period of the operations page (ADR 0020): days `yyyy-MM-dd`, null without a bound. */
export interface OperationPeriod { from: string | null, to: string | null }

export type PeriodPreset = 'all' | 'month' | 'last' | '3' | '6' | '12' | 'year' | 'custom'

/** The presets are whole calendar months, the current one included, like the months of the budget. */
export const PERIOD_PRESETS: { value: PeriodPreset, label: string }[] = [
  { value: 'all', label: 'Toutes les dates' },
  { value: 'month', label: 'Ce mois-ci' },
  { value: 'last', label: 'Le mois dernier' },
  { value: '3', label: '3 derniers mois' },
  { value: '6', label: '6 derniers mois' },
  { value: '12', label: '12 derniers mois' },
  { value: 'year', label: 'Cette année' },
  { value: 'custom', label: 'Du… au…' },
]

export const ALL_DATES: OperationPeriod = { from: null, to: null }

/** Whole months, both included. */
export function monthsPeriod(first: string, last: string): OperationPeriod {
  const [year, month] = last.split('-').map(Number) as [number, number]
  return { from: `${first}-01`, to: `${last}-${new Date(Date.UTC(year, month, 0)).getUTCDate()}` }
}

/** The days of a preset; `custom` keeps the days typed by the user. */
export function presetPeriod(preset: PeriodPreset, custom: OperationPeriod, today: string): OperationPeriod {
  const month = monthOf(today)
  switch (preset) {
    case 'all': return ALL_DATES
    case 'month': return monthsPeriod(month, month)
    case 'last': return monthsPeriod(addMonths(month, -1), addMonths(month, -1))
    case 'year': return monthsPeriod(`${today.slice(0, 4)}-01`, `${today.slice(0, 4)}-12`)
    case 'custom': return custom
    default: return monthsPeriod(addMonths(month, 1 - Number(preset)), month)
  }
}

export function isInverted(period: OperationPeriod): boolean { return !!period.from && !!period.to && period.from > period.to }

export function covers(period: OperationPeriod, date: string): boolean {
  return (!period.from || date >= period.from) && (!period.to || date <= period.to)
}

/** « du 1 oct. au 31 déc. », « depuis le 1 oct. », « jusqu’au 31 déc. »; empty without a period. */
export function periodLabel(period: OperationPeriod, today: string): string {
  const { from, to } = period
  if (from && to) return from === to ? `le ${dayLabel(from, today)}` : `du ${dayLabel(from, today)} au ${dayLabel(to, today)}`
  return from ? `depuis le ${dayLabel(from, today)}` : to ? `jusqu’au ${dayLabel(to, today)}` : ''
}
