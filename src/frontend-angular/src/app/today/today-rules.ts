/** The day at a glance (ADR 0019): the night, energy, sessions, steps and the week's goals, read from the published API. */
export interface TodayNight {
  sleepSeconds: number | null
  sleepScore: number | null
  sleepQuality: string | null
  restingHeartRate: number | null
  hrvNightAverage: number | null
  hrvStatusLabel: string | null
  hrvBaselineLow: number | null
  hrvBaselineHigh: number | null
  bodyBatteryWake: number | null
  stressAverage: number | null
  steps: number | null
}

const QUALITY: Record<string, string> = { POOR: 'faible', FAIR: 'correct', GOOD: 'bon', EXCELLENT: 'excellent' }

export function sleepText(night: TodayNight | null): { value: string, sub: string } {
  if (!night || night.sleepSeconds === null) return { value: '—', sub: 'pas de données' }
  const minutes = Math.round(night.sleepSeconds / 60)
  const quality = night.sleepQuality ? QUALITY[night.sleepQuality.toUpperCase()] ?? night.sleepQuality.toLowerCase() : ''
  const sub = [night.sleepScore !== null ? `score ${night.sleepScore}` : '', quality].filter(Boolean).join(' · ')
  return { value: `${Math.floor(minutes / 60)} h ${String(minutes % 60).padStart(2, '0')}`, sub }
}

export function hrvText(night: TodayNight | null): { value: string, sub: string } {
  if (!night || night.hrvNightAverage === null) return { value: '—', sub: '' }
  const range = night.hrvBaselineLow !== null && night.hrvBaselineHigh !== null ? ` (${night.hrvBaselineLow}–${night.hrvBaselineHigh})` : ''
  return { value: `${night.hrvNightAverage} ms`, sub: `${night.hrvStatusLabel ?? ''}${range}`.trim() }
}

export function stepsText(steps: number | null): string {
  return steps === null ? '—' : String(steps).replace(/\B(?=(\d{3})+(?!\d))/g, ' ')
}

/** The night in one line under the date (ADR 0023): « Nuit 7 h 12 · Body Battery 72 · HRV 48 ms »; empty without data. */
export function nightLine(night: TodayNight | null): string {
  if (!night) return ''
  const parts = [
    night.sleepSeconds !== null ? `Nuit ${sleepText(night).value}` : '',
    night.bodyBatteryWake !== null ? `Body Battery ${night.bodyBatteryWake}` : '',
    night.hrvNightAverage !== null ? `HRV ${night.hrvNightAverage} ms` : '',
  ]
  return parts.filter(Boolean).join(' · ')
}

/** A week goal as the home page reads it from `/sport/weeks`; `target` is this week's (a growing goal changes each week). */
export interface TodayGoal {
  goal: { id: string, label: string, kindLabel: string, kind: string, unit: string | null }
  target: number
  achieved: number
  reached: boolean
  partial?: boolean
}

const integer = (value: number) => String(Math.round(value)).replace(/\B(?=(\d{3})+(?!\d))/g, ' ')
const decimal = (value: number) => (Math.round(value * 10) / 10).toFixed(1).replace('.', ',')

/** « 10,2 / 30,0 km », written as the Sport pages write it (French decimals, the unit of a volume goal). */
export function goalAmount({ goal, achieved, target, partial }: TodayGoal): string {
  if (goal.kind !== 'volume') return `${achieved} / ${target}`
  if (goal.unit === 'kcal') return `${integer(achieved)} / ${integer(target)} kcal${partial ? ' (partiel)' : ''}`
  if (goal.unit === 'km') return `${decimal(achieved)} / ${decimal(target)} km`
  return `${decimal(achieved)} / ${decimal(target)} h`
}
