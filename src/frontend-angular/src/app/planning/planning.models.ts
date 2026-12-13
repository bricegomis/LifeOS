/** Meal planner DTOs (ADR 0035), as /api/planning answers them. Times are "HH:mm:ss", days "YYYY-MM-DD". */
export type MealMoment = 'breakfast' | 'lunch' | 'dinner'
export type MealPlace = 'home' | 'work' | 'away'
export type ElementKind = 'recipe' | 'food' | 'text' | 'choose'
export type MealState = 'planned' | 'pending' | 'refused' | 'expired'

export interface MealIngredientDto { name: string, quantity: number, unit: string }

export interface MealElementDto {
  kind: ElementKind
  role: string | null
  recipeId: string | null
  foodId: string | null
  /** The recipe's or food's name when it was planned, or the free text. */
  label: string | null
  /** The hint of « À choisir ». */
  text: string | null
  ready: boolean
  readyNote: string | null
  servings: number | null
  ingredients: MealIngredientDto[] | null
}

export interface PlannedMealDto {
  id: string
  date: string
  moment: MealMoment
  start: string
  end: string
  durationMinutes: number
  place: MealPlace
  profileIds: string[]
  nothing: boolean
  nothingNote: string | null
  note: string | null
  elements: MealElementDto[]
  state: MealState
  proposalId: string | null
  refuseReason: string | null
  /** Sport sessions of the plan overlapping this meal (ADR 0036): a warning, nothing moves. */
  sessionOverlaps: string[]
}

/** planned, done, notdone, tovalidate (its day passed with nothing), pending (proposed), refused or expired (ADR 0036). */
export type SessionState = 'planned' | 'done' | 'notdone' | 'tovalidate' | 'pending' | 'refused' | 'expired'

/** The done session shown in place of a planned one. */
export interface PlannedSessionDoneDto {
  id: string, sport: string, sportLabel: string, startedAt: string, endedAt: string, durationMinutes: number,
  distanceKm: number | null, source: 'garmin' | 'manual'
}

/** A sport session of the planner (ADR 0036), for the main profile. */
export interface PlannedSessionDto {
  id: string
  date: string
  start: string
  end: string
  durationMinutes: number
  sport: string
  sportLabel: string
  templateId: string | null
  templateName: string | null
  routineId: string | null
  routineName: string | null
  distanceKm: number | null
  note: string | null
  remindMinutesBefore: number | null
  state: SessionState
  /** garmin or session (a matching done session), routine (a finished pass) or hand (« Faite »). */
  doneBy: 'garmin' | 'session' | 'routine' | 'hand' | null
  doneSession: PlannedSessionDoneDto | null
  notDoneReason: string | null
  proposalId: string | null
  refuseReason: string | null
  mealOverlaps: string[]
}

/** A proposal of Claude: meals and sport sessions; the counts cover both. */
export interface MealProposalDto {
  id: string
  explanation: string
  createdAt: string
  from: string
  to: string
  pending: number
  accepted: number
  refused: number
  expired: number
  meals: PlannedMealDto[]
  sessions: PlannedSessionDto[]
}

export interface PlannerRulesDto { text: string, updatedAt: string | null }

export interface MealElementInput {
  kind: ElementKind
  recipeId?: string | null
  foodId?: string | null
  text?: string | null
  role?: string | null
  ready: boolean
  readyNote?: string | null
}

export interface PlannedMealRequest {
  date: string
  start: string
  durationMinutes: number
  place: MealPlace
  profileIds: string[]
  nothing: boolean
  nothingNote: string | null
  note: string | null
  elements: MealElementInput[]
}

export interface MealMoveRequest { date: string, start: string, durationMinutes: number }

export interface MealProfile { id: string, displayName: string }

/** A library recipe or food to pick for an element. */
export interface LibraryChoice { id: string, name: string }
