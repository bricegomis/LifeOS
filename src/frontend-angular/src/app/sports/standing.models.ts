/** « Où j'en suis » (ADR 0045): everything computed on read from the sessions, but the reason of a stop. */
export interface StandingSource { title: string, url: string, note: string }
export interface RunningStretch { from: string, to: string, days: number }
export interface RunningStep { days: number, reached: boolean, expectedOn: string | null }
export interface RunningSpike { date: string, distanceKm: number, longestBeforeKm: number, percent: number }
export type RunningStopReason = 'injury' | 'illness' | 'holiday' | 'other'
export interface RunningStopDto {
  /** Day of the last run before the stop: its identity. */
  lastRunOn: string
  /** Null while the stop lasts. */
  resumedOn: string | null
  days: number
  spike: RunningSpike | null
  reason: RunningStopReason | null
  reasonLabel: string | null
}
export type RunningDistanceCode = '5k' | '10k' | '15k' | 'half' | 'marathon'
export interface RunningDistanceDto {
  code: RunningDistanceCode
  km: number
  runs: number
  firstOn: string | null
  /** Percent of French adults who say they have run it; null without a solid figure. */
  french: { code: string, percent: number, men: number, women: number } | null
}
export interface RunningWeek { monday: string, km: number, runs: number }
export interface RunningStandingDto {
  stopDays: number
  current: RunningStretch | null
  record: RunningStretch | null
  steps: RunningStep[]
  distances: RunningDistanceDto[]
  longestKm: number | null
  longestRecent: { date: string, distanceKm: number | null } | null
  nextLongRunKm: number | null
  weeks: RunningWeek[]
  weeksRun: number
  weeksCounted: number
  weeklyRunnersPercent: number
  stops: RunningStopDto[]
  spikeCount: number
}
export interface Vo2MaxPosition { sex: 'homme' | 'femme', ageFrom: number, ageTo: number, percentile: number, p25: number, p50: number, p75: number, p90: number }
export interface Vo2MaxStandingDto {
  value: number
  date: string
  best: number
  first: number
  firstOn: string
  profileComplete: boolean
  position: Vo2MaxPosition | null
}
export interface ActivityWeek { monday: string, minutes: number, walkingMinutes: number }
export interface ActivitySummary { averageMinutes: number, weeksReached: number, weeksCounted: number }
export interface SportVolumeDto { sport: string, sportLabel: string, minutes: number, distanceKm: number | null, sessions: number }
export interface ActivityStandingDto {
  weeklyMinutes: number
  weeks: ActivityWeek[]
  all: ActivitySummary
  withoutWalking: ActivitySummary
  year: number
  sports: SportVolumeDto[]
  french: { menPercent: number, womenPercent: number, year: number }
}
export interface SportStandingDto {
  memberProfileId: string
  today: string
  running: RunningStandingDto
  vo2Max: Vo2MaxStandingDto | null
  activity: ActivityStandingDto
  sources: { distances: StandingSource, longRun: StandingSource, weeklyMinutes: StandingSource, activity: StandingSource, vo2Max: StandingSource }
}
