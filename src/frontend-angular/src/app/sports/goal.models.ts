import type { SportSessionDto } from './session.models.ts'

export type GoalKind = 'template' | 'sport' | 'sessions' | 'volume'
export type GoalUnit = 'kcal' | 'km' | 'hours'

export interface WeeklyGoalRequest {
  kind: GoalKind
  templateId: string | null
  sport: string | null
  unit: GoalUnit | null
  target: number
  /** Sports left out of a global goal (sessions or volume). */
  excludedSports?: string[]
  /** Volume goals: weekly growth in percent, null or 0 for a fixed target (ADR 0036). */
  growthPercent?: number | null
  /** A day of the week whose target is `target`; the current week when omitted. */
  growthFrom?: string | null
}

export interface WeeklyGoalDto {
  id: string
  kind: GoalKind
  kindLabel: string
  templateId: string | null
  templateName: string | null
  sport: string | null
  unit: GoalUnit | null
  target: number
  label: string
  validFrom: string
  validUntil: string | null
  excludedSports: string[]
  growthPercent: number | null
  growthFrom: string | null
}

/** `target` is this week's target: a growing volume goal changes each week. */
export interface GoalProgressDto { goal: WeeklyGoalDto, target: number, achieved: number, reached: boolean, partial: boolean }

export interface WeekReportDto {
  monday: string
  sunday: string
  sessionCount: number
  durationMinutes: number
  distanceKm: number
  calories: number
  sessionsWithoutCalories: number
  caloriesComplete: boolean
  goalsReached: number
  goals: GoalProgressDto[]
  sessions: SportSessionDto[]
}
