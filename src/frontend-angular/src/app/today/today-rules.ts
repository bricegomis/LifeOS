/** Last night, from the Health wellness endpoint (ADR 0019); its details are on the Sommeil page. */
export interface TodayNight { sleepSeconds: number | null, bodyBatteryWake: number | null }

/** « 7 h 12 », and the same with the Body Battery for screen readers; null without data. */
export function nightText(night: TodayNight | null): { short: string, full: string } | null {
  if (!night || (night.sleepSeconds === null && night.bodyBatteryWake === null)) return null
  const minutes = Math.round((night.sleepSeconds ?? 0) / 60)
  const sleep = night.sleepSeconds === null ? '' : `${Math.floor(minutes / 60)} h ${String(minutes % 60).padStart(2, '0')}`
  const battery = night.bodyBatteryWake === null ? '' : `Body Battery ${night.bodyBatteryWake}`
  return { short: sleep || battery, full: `Ta nuit : ${[sleep && `${sleep} de sommeil`, battery].filter(Boolean).join(', ')}` }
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
const decimal = (value: number) => (Math.round(value * 10) / 10).toFixed(1).replace('.', ',').replace(',0', '')

/** « 10,2 sur 30 km », « 2 sur 3 ». */
export function goalAmount({ goal, achieved, target, partial }: TodayGoal): string {
  if (goal.kind !== 'volume') return `${achieved} sur ${target}`
  if (goal.unit === 'kcal') return `${integer(achieved)} sur ${integer(target)} kcal${partial ? ' (partiel)' : ''}`
  return `${decimal(achieved)} sur ${decimal(target)} ${goal.unit === 'km' ? 'km' : 'h'}`
}
