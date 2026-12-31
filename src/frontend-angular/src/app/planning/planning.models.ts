/** Meal planner DTOs (ADR 0035), as /api/planning answers them. Times are "HH:mm:ss", days "YYYY-MM-DD". */
export type MealMoment = 'breakfast' | 'lunch' | 'dinner'
export type MealPlace = 'home' | 'work' | 'away'
/** A dish (« plat », ADR 0049), a library food, a free text or « À choisir ». */
export type ElementKind = 'dish' | 'food' | 'text' | 'choose'
export type MealState = 'planned' | 'pending' | 'refused' | 'expired'

/** `foodId` is null on dishes planned before the app kept it. */
export interface MealIngredientDto { foodId: string | null, name: string, quantity: number, unit: string }

/** A dish: its own copy of the ingredients, for the whole dish, shared by the meals that eat it. */
export interface MealDishDto { id: string, name: string, recipeId: string | null, ingredients: MealIngredientDto[] }

/** Another meal eating one of this meal's dishes; `share` is null when nobody said it. */
export interface DishUseDto { dishId: string, mealId: string, date: string, moment: MealMoment, share: number | null }

/** The price of an element (ADR 0047): computed at the food's reference price, estimated by Claude, or unknown. */
export interface MealElementCostDto {
  source: 'computed' | 'estimated' | 'none'
  amount: number | null
  /** For a food computed: the price per `perUnit` (kg, L or pièce) of this product in this store. */
  unitPrice: number | null
  perUnit: string | null
  productName: string | null
  storeName: string | null
  /** The usual product the user marked, not merely the latest price. */
  usual: boolean
  /** Foods measured here that have no price on their unit. */
  missingPrices: string[]
}

export interface MealCostDto { total: number, computed: number, estimated: number, unpriced: number }

export interface MealElementDto {
  kind: ElementKind
  role: string | null
  foodId: string | null
  /** The dish's name, the food's when it was planned, or the free text. */
  label: string | null
  /** The hint of « À choisir ». */
  text: string | null
  ready: boolean
  readyNote: string | null
  dish: MealDishDto | null
  /** The part of the dish eaten at this meal, above 0 and up to 1; null when nobody said it. */
  share: number | null
  /** The food eaten at the meal by all present, in `unit`. */
  quantity: number | null
  unit: string | null
  estimatedCost: number | null
  estimateNote: string | null
  cost: MealElementCostDto | null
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
  /** « Pas pris »; otherwise a planned meal counts as eaten. */
  skipped: boolean
  /** Sport sessions of the plan overlapping this meal (ADR 0036): a warning, nothing moves. */
  sessionOverlaps: string[]
  /** The main profile's status of the day (ADR 0039), null when nothing is noted. */
  workday: WorkdayStatus | null
  /** What the meal costs (ADR 0047), null for « Rien à prévoir ». */
  cost: MealCostDto | null
  /** The other meals of its dishes. */
  dishUses: DishUseDto[]
}

/** planned, done, notdone, tovalidate (its day passed with nothing), pending (proposed), refused or expired (ADR 0036). */
export type SessionState = 'planned' | 'done' | 'notdone' | 'tovalidate' | 'pending' | 'refused' | 'expired'

/** The done session shown in place of a planned one. */
export interface PlannedSessionDoneDto {
  id: string, sport: string, sportLabel: string, startedAt: string, endedAt: string, durationMinutes: number,
  distanceKm: number | null, source: 'garmin' | 'manual'
}

/** A todo or a household routine of the planner (ADR 0050), read from Tasks. */
export interface PlannedTaskDto {
  kind: 'todo' | 'routine'
  id: string
  title: string
  date: string
  /** "hh:mm:ss"; null for the strip at the top of the day. */
  at: string | null
  durationMinutes: number | null
  remindMinutesBefore: number | null
  state: 'open' | 'late' | 'done'
  /** It can be ticked now; a later due day of a routine cannot. */
  canTick: boolean
  /** For a routine done: the pass to remove to untick it. */
  passId: string | null
  /** « Privé »: the calendars only say « Occupé ». */
  private: boolean
  /** Of the main profile: only its tasks warn of what they overlap. */
  main: boolean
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
  /** The profile's status of the day (ADR 0039): Claude reads it, nothing is removed by the app. */
  workday: WorkdayStatus | null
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
  /** A dish already planned; `name` and `ingredients` change it for all its meals. */
  dishId?: string | null
  /** A new dish copied from this library recipe. */
  recipeId?: string | null
  name?: string | null
  ingredients?: { foodId: string | null, quantity: number, unit: string, name?: string | null }[] | null
  share?: number | null
  foodId?: string | null
  text?: string | null
  role?: string | null
  ready: boolean
  readyNote?: string | null
  quantity?: number | null
  unit?: string | null
  estimatedCost?: number | null
  estimateNote?: string | null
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

/** A library food to pick; an archived one only names the ingredients that still use it. */
export interface FoodChoice { id: string, name: string, unit: string, archived: boolean }
/** A library recipe to copy into a dish. */
export interface RecipeChoice { id: string, name: string, ingredients: { foodId: string, quantity: number, unit: string }[] }

/** A sport session as the Semainier sends it (ADR 0036); without a sport, the template's, or « Renforcement » for a routine. */
export interface PlannedSessionRequest {
  date: string
  start: string
  durationMinutes: number
  sport: string | null
  templateId: string | null
  routineId: string | null
  distanceKm: number | null
  note: string | null
  /** « Me prévenir » : 0 (à l'heure), 15 or 60; null = no reminder. */
  remindMinutesBefore: number | null
}

/** A goal of the shown week: done, planned (still to do) and proposed (waiting), in the goal's unit. */
export interface PlannerGoalDto {
  goalId: string
  label: string
  kind: 'template' | 'sport' | 'sessions' | 'volume'
  unit: 'km' | 'hours' | 'kcal' | null
  target: number
  achieved: number
  planned: number
  proposed: number
  reached: boolean
  partial: boolean
}

/** A day still bothered after a session (« Suites de la séance »), pink in the planner. */
export interface DiscomfortDayDto {
  date: string
  sessionId: string
  sportLabel: string
  zoneLabels: string[]
  maxIntensity: number
  preventedTraining: boolean
  note: string | null
}

/** A done session that validates no planned session (a run or a walk not planned), as the week's `extraSessions` carry it. */
export interface ExtraSessionDto {
  id: string
  /** The Paris day it started. */
  date: string
  startedAt: string
  endedAt: string
  sport: string
  sportLabel: string
  templateName: string | null
  durationMinutes: number
  distanceKm: number | null
  source: 'garmin' | 'manual'
}

export interface PlannerSportWeekDto {
  monday: string
  sunday: string
  goals: PlannerGoalDto[]
  /** Done sessions of the week that validate no planned session: drawn in the calendar as « en plus ». */
  extraSessions: ExtraSessionDto[]
  discomfort: DiscomfortDayDto[]
}

/** A sport of the catalogue, a session template or a routine to plan, read through the Sport endpoints. */
export interface SportChoice { code: string, label: string, hasDistance: boolean }
export interface TemplateChoice { id: string, name: string, sport: string, durationMinutes: number, distanceKm: number | null }
export interface RoutineChoice { id: string, name: string }

/** A day's status of a profile (ADR 0039): at the office, remote, travelling or off. */
export type WorkdayStatus = 'office' | 'remote' | 'travel' | 'off'

export interface WorkdayDto {
  id: string
  date: string
  profileId: string
  profileName: string
  /** The household's main profile, the only one the page shows. */
  main: boolean
  status: WorkdayStatus
  statusLabel: string
  note: string | null
  updatedAt: string
}

export interface WorkdayRequest { date: string, status: WorkdayStatus, note: string | null, profileId?: string | null }

/** The week's review (ADR 0048): a block is null when its usage is switched off. */
export interface ReviewSportLineDto { sport: string, label: string, sessions: number, minutes: number, distanceKm: number }
export interface ReviewSportDto {
  sessions: number, minutes: number, distanceKm: number, bySport: ReviewSportLineDto[], planned: number, plannedDone: number, upcoming: number,
  previousSessions: number, previousMinutes: number,
}
export interface ReviewSleepDto {
  nights: number, averageSeconds: number | null, averageScore: number | null, shortestDate: string | null, shortestSeconds: number | null,
  restingHeartRate: number | null, hrv: number | null, previousAverageSeconds: number | null, previousAverageScore: number | null,
}
export interface ReviewDto {
  monday: string, sunday: string, current: boolean, note: string, comment: string, commentedAt: string | null,
  sport: ReviewSportDto | null, sleep: ReviewSleepDto | null, meals: { planned: number, skipped: number } | null,
  tasks: { todos: number, routines: number, late: number | null, previousTodos: number, previousRoutines: number } | null,
}
