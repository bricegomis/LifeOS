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
}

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
