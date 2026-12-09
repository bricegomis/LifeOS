import { dayMonth, decimal, integer, longDay, monthShort, monthYear, shortDay } from './sport-format.ts'
import type { GoalProgressDto, SportSessionDto, WeekReportDto } from './sports.models.ts'

/** Periods of the progress chart: 7 or 30 bars per day, 8 per week (with the weekly goals), 6 or 12 per month. */
export type ProgressPeriod = '7d' | '30d' | '8w' | '6m' | '12m'

export const PROGRESS_PERIODS: { id: ProgressPeriod, label: string, unit: 'day' | 'week' | 'month', count: number }[] = [
  { id: '7d', label: '7 jours', unit: 'day', count: 7 },
  { id: '30d', label: '30 jours', unit: 'day', count: 30 },
  { id: '8w', label: '8 semaines', unit: 'week', count: 8 },
  { id: '6m', label: '6 mois', unit: 'month', count: 6 },
  { id: '12m', label: '12 mois', unit: 'month', count: 12 },
]

export function progressPeriod(id: ProgressPeriod): (typeof PROGRESS_PERIODS)[number] {
  return PROGRESS_PERIODS.find(period => period.id === id)!
}

/** One bar of the chart: a day, a week or a month, the last one being the current one. */
export interface ProgressBucket {
  from: string
  to: string
  label: string
  title: string
  current: boolean
  sessionCount: number
  durationMinutes: number
  distanceKm: number
  calories: number
  /** False when a session has unknown calories: the total is then partial. */
  caloriesComplete: boolean
  /** Weekly goals; only weeks have some. */
  goals: GoalProgressDto[]
  sessions: SportSessionDto[]
}

function iso(date: Date): string { return date.toISOString().slice(0, 10) }
function utc(day: string): Date { return new Date(`${day}T12:00:00Z`) }
export function addDays(day: string, days: number): string { const d = utc(day); d.setUTCDate(d.getUTCDate() + days); return iso(d) }
/** First and last day of the month <paramref name="offset"/> months after the one of <paramref name="day"/>. */
function month(day: string, offset: number): { from: string, to: string } {
  const d = utc(day)
  return {
    from: iso(new Date(Date.UTC(d.getUTCFullYear(), d.getUTCMonth() + offset, 1, 12))),
    to: iso(new Date(Date.UTC(d.getUTCFullYear(), d.getUTCMonth() + offset + 1, 0, 12))),
  }
}

/** Days to read the sessions of for a day or month period ending with <paramref name="today"/>. */
export function sessionRange(id: ProgressPeriod, today: string): { from: string, to: string } {
  const period = progressPeriod(id)
  if (period.unit === 'month') return { from: month(today, 1 - period.count).from, to: month(today, 0).to }
  return { from: addDays(today, 1 - period.count), to: today }
}

function totals(sessions: SportSessionDto[]): Pick<ProgressBucket, 'sessionCount' | 'durationMinutes' | 'distanceKm' | 'calories' | 'caloriesComplete'> {
  return {
    sessionCount: sessions.length,
    durationMinutes: sessions.reduce((sum, session) => sum + session.durationMinutes, 0),
    distanceKm: sessions.reduce((sum, session) => sum + (session.distanceKm ?? 0), 0),
    calories: sessions.reduce((sum, session) => sum + (session.calories ?? 0), 0),
    caloriesComplete: sessions.every(session => session.calories !== null),
  }
}

/** The days or months of a period ending with <paramref name="today"/>, oldest first, filled with the sessions dated in each. */
export function sessionBuckets(id: ProgressPeriod, today: string, sessions: SportSessionDto[]): ProgressBucket[] {
  const period = progressPeriod(id)
  return Array.from({ length: period.count }, (_, index) => {
    const offset = index - period.count + 1
    const range = period.unit === 'month' ? month(today, offset) : { from: addDays(today, offset), to: addDays(today, offset) }
    const own = sessions.filter(session => session.date >= range.from && session.date <= range.to)
    return {
      ...range,
      label: period.unit === 'month' ? monthShort(range.from, period.count > 6) : period.count > 7 ? String(Number(range.from.slice(8))) : shortDay(range.from),
      title: period.unit === 'month' ? monthYear(range.from) : longDay(range.from),
      current: offset === 0,
      goals: [],
      sessions: own,
      ...totals(own),
    }
  })
}

/** The weeks read from the API, the last one being the current week. */
export function weekBuckets(weeks: WeekReportDto[]): ProgressBucket[] {
  return weeks.map((week, index) => ({
    from: week.monday,
    to: week.sunday,
    label: dayMonth(week.monday),
    title: `semaine du ${dayMonth(week.monday)}`,
    current: index === weeks.length - 1,
    sessionCount: week.sessionCount,
    durationMinutes: week.durationMinutes,
    distanceKm: week.distanceKm,
    calories: week.calories,
    caloriesComplete: week.caloriesComplete,
    goals: week.goals,
    sessions: week.sessions,
  }))
}

/** Short values for a chart of many bars: "4,5k" kcal, "152" km, "7,5 h". */
export function compactValue(metric: 'calories' | 'sessions' | 'distance' | 'duration', value: number): string {
  switch (metric) {
    case 'calories': return value >= 10_000 ? `${Math.round(value / 1000)}k` : value >= 1000 ? `${decimal(value / 1000)}k` : integer(value)
    case 'distance': return value >= 100 ? integer(value) : decimal(value)
    case 'duration': return value === 0 ? '0' : value >= 600 ? `${Math.round(value / 60)} h` : `${decimal(value / 60)} h`
    default: return String(value)
  }
}

/** Label of the record of the bar with the most calories. */
export function biggestLabel(id: ProgressPeriod): string {
  return { day: 'Plus grosse journée', week: 'Plus grosse semaine', month: 'Plus gros mois' }[progressPeriod(id).unit]
}

/** Disciplines practised over the period, the most frequent first. */
export function periodSports(buckets: ProgressBucket[]): { code: string, label: string, count: number }[] {
  const sports = new Map<string, { code: string, label: string, count: number }>()
  for (const session of buckets.flatMap(bucket => bucket.sessions)) {
    const sport = sports.get(session.sport) ?? { code: session.sport, label: session.sportLabel, count: 0 }
    sport.count += 1
    sports.set(session.sport, sport)
  }
  return [...sports.values()].sort((a, b) => b.count - a.count || a.label.localeCompare(b.label, 'fr'))
}

/** The bucket counting only the sessions of one discipline (all of them for ''); weekly goals then no longer apply. */
export function bucketForSport(bucket: ProgressBucket, sport: string): ProgressBucket {
  if (!sport) return bucket
  const own = bucket.sessions.filter(session => session.sport === sport)
  return { ...bucket, goals: [], sessions: own, ...totals(own) }
}
