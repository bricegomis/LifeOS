export type ChallengeUnit = 'reps' | 'minutes'

export interface DailyChallengeRequest {
  name: string
  unit: ChallengeUnit
  dailyTarget: number
  jokersPerWeek: number
}

export interface DailyChallengeDto extends DailyChallengeRequest {
  id: string
  startedOn: string
  stoppedOn: string | null
  isActive: boolean
  /** Totals per week, smallest first (ADR 0045); empty without levels. */
  weeklyLevels: number[]
}

export type ChallengeDayStatus = 'not_counted' | 'reached' | 'joker' | 'missed' | 'in_progress' | 'paused'

/** The weekly level of a challenge (ADR 0045). `nextWeekTarget`: chosen, starts on Monday. `proposedTarget`: to accept or not. */
export interface ChallengeWeekDto {
  monday: string
  total: number
  target: number
  reached: boolean
  level: number
  levels: { target: number, won: boolean }[]
  weeksWon: number
  nextWeekTarget: number | null
  proposedTarget: number | null
}

export interface ChallengeDayDto { date: string, total: number, target: number, percent: number, status: ChallengeDayStatus }
export interface ChallengeEntryDto { id: string, date: string, quantity: number, loggedAt: string }

export interface ChallengeReportDto {
  challenge: DailyChallengeDto
  today: string
  todayTotal: number
  todayTarget: number
  reachedToday: boolean
  streak: number
  record: number
  jokersPerWeek: number
  jokersLeftThisWeek: number
  total: number
  totalThisYear: number
  nextMilestone: number | null
  milestones: number[]
  todayEntries: ChallengeEntryDto[]
  calendar: ChallengeDayDto[]
  /** First day of the pause in progress. */
  pausedSince: string | null
  week: ChallengeWeekDto | null
}
