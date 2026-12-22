import type { ExerciseMeasure } from './exercise.models.ts'

/** A load of null (or 0) means bodyweight. */
export interface RoutineLineRequest { exerciseId: string, sets: number, target: number, loadKg: number | null }

export interface RoutineRequest {
  name: string
  /** 1 (Monday) to 7 (Sunday). */
  days: number[]
  jokersPerWeek: number
  lines: RoutineLineRequest[]
  /** Moment of the day it is usually done (ADR 0023); null for « dans la journée ». */
  moment: RoutineMoment | null
}

export type RoutineMoment = 'matin' | 'midi' | 'soir'

export interface RoutineLineDto extends RoutineLineRequest {
  exerciseName: string
  instructions: string | null
  measure: ExerciseMeasure
  hasImage: boolean
  /** Left then right; the target applies to each side. */
  perSide: boolean
}

export interface RoutineDto {
  id: string
  name: string
  days: number[]
  jokersPerWeek: number
  lines: RoutineLineDto[]
  startedOn: string
  moment: RoutineMoment | null
}

/** An exercise done alone, outside any routine; the usual load when loadKg is null, 0 = bodyweight. */
export interface ExerciseLogRequest { setsDone: number, value: number, loadKg: number | null, date: string | null }

export interface ExerciseCompletionDto {
  id: string
  /** The pass it was ticked in; null when done alone, or once its routine was deleted. */
  sessionId: string | null
  exerciseId: string
  date: string
  setsDone: number
  value: number
  loadKg: number | null
  loggedAt: string
}

/** One pass of a routine: finished when every exercise has all its sets. */
export interface RoutineSessionDto {
  id: string
  date: string
  startedAt: string
  finishedAt: string | null
  finished: boolean
  exercisesDone: number
  exercisesTotal: number
  /** Free note on the pass; null when none. */
  comment: string | null
  completions: ExerciseCompletionDto[]
}

export type RoutineDayStatus = 'not_counted' | 'not_planned' | 'done' | 'joker' | 'missed' | 'in_progress'
export interface RoutineDayDto { date: string, done: number, planned: number, percent: number, status: RoutineDayStatus, passes: number }

export interface RoutineReportDto {
  routine: RoutineDto
  today: string
  plannedToday: boolean
  /** Exercises done in today's best pass. */
  doneToday: number
  totalToday: number
  completedToday: boolean
  passesToday: number
  nextPlannedDay: string | null
  streak: number
  record: number
  jokersPerWeek: number
  jokersLeftThisWeek: number
  /** Today's passes, oldest first; at most one unfinished. */
  todaySessions: RoutineSessionDto[]
  calendar: RoutineDayDto[]
}

export interface ExerciseWeekDto { monday: string, bestValue: number | null, bestLoadKg: number | null }
export interface ExerciseProgressDto {
  exerciseId: string
  bestValue: number | null
  bestLoadKg: number | null
  daysDone: number
  weeks: ExerciseWeekDto[]
  /** Latest ticks first. */
  recent: ExerciseCompletionDto[]
}
