import type { RoutineMoment } from './routine.models.ts'

/** Routines, their passes and exercises (ADR 0014, ADR 0015). */
export type ExerciseMeasure = 'hold' | 'reps'

export type ExerciseKind = 'strength' | 'core' | 'mobility' | 'stretch' | 'cardio' | 'crossfit'
export type ExerciseContraction = 'concentric_eccentric' | 'isometric' | 'eccentric' | 'static_stretch' | 'active_mobility' | 'motor_control'
export type ExerciseLevel = 'beginner' | 'intermediate' | 'advanced'

export interface ExerciseRequest {
  name: string
  instructions: string | null
  measure: ExerciseMeasure
  /** Usual load in kg, offered as the target in a routine; null means bodyweight. */
  defaultLoadKg: number | null
  /** Done on the left then on the right: one set covers both sides, its target applies to each side. */
  perSide: boolean
  /** The physiotherapist's card (ADR 0028); every field is optional. */
  kind: ExerciseKind | null
  contraction: ExerciseContraction | null
  level: ExerciseLevel | null
  atHome: boolean
  atGym: boolean
  equipment: string[]
  /** Muscle codes of `exercise-muscles.ts`, never in both lists. */
  primaryMuscles: string[]
  secondaryMuscles: string[]
  /** One per line. */
  indications: string | null
  precautions: string | null
  /** For a gym exercise: how to get close to it at home. */
  homeAlternative: string | null
  /** https link to a demonstration video. */
  videoUrl: string | null
  easierExerciseId: string | null
  harderExerciseId: string | null
  /** Acronyms and other names (T2B, DU), searched like the name (ADR 0040). */
  aliases?: string[]
  /** The standard as prescribed (« Rx ») and how to scale it down, free text (ADR 0040). */
  rxStandard?: string | null
  scaling?: string | null
}

export interface ExercisePhotoDto { id: string, caption: string | null }

export interface ExerciseDto extends ExerciseRequest {
  id: string
  hasImage: boolean
  isArchived: boolean
  /** Already done: the measure no longer changes. */
  measureLocked: boolean
  /** Ordered; the first is the thumbnail. */
  photos: ExercisePhotoDto[]
  /** The catalogue entry of a shared exercise (ADR 0028); null for the household's own. */
  catalogId: string | null
  /** Common to every household, read-only: used as is by routines and logs. */
  shared: boolean
  /** Kept at hand by the household: listed under « Favoris ». */
  favorite?: boolean
}

/** One exercise of a proposal (ADR 0028): the household's own or a shared one. */
export interface ExerciseProposalLineDto {
  exerciseId: string
  name: string
  hasImage: boolean
  measure: ExerciseMeasure
  perSide: boolean
  atHome: boolean
  atGym: boolean
  sets: number
  target: number
  loadKg: number | null
  why: string | null
}

/** A proposal of Claude: a new routine, or exercises to add to one (routineId); nothing changes until accepted. */
export interface ExerciseProposalDto {
  id: string
  memberProfileId: string
  title: string
  reason: string
  warning: string | null
  routineId: string | null
  routineName: string
  days: number[]
  moment: RoutineMoment | null
  createdAt: string
  lines: ExerciseProposalLineDto[]
}

/** Sets done over the last 7 days for one exercise. */
export interface ExerciseWeekSetsDto { exerciseId: string, sets: number }
