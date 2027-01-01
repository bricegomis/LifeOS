/** API models of the Tasks module (ADR 0017). Dates are ISO days (yyyy-MM-dd). */
export type TodoPriority = 'high' | 'normal' | 'low'
export type TodoState = 'open' | 'done' | 'abandoned'

export interface ChecklistItemDto { id: string, label: string, done: boolean }

export interface TodoDto {
  id: string
  memberProfileId: string
  title: string
  notes: string | null
  dueOn: string | null
  durationMinutes: number | null
  priority: TodoPriority
  tags: string[]
  state: TodoState
  doneOn: string | null
  isLate: boolean
  hasImage: boolean
  checklist: ChecklistItemDto[]
  updatedAt: string
  projectId: string | null
  /** Name of its project, when it has one. */
  projectTitle: string | null
  /** Optional time on the due day, "hh:mm:ss" (ADR 0034). */
  dueAt: string | null
  /** With a time: notified 0, 15 or 60 minutes before; null for no notification. */
  remindMinutesBefore: number | null
  /** « Privé »: the calendars only say « Occupé » (ADR 0050). */
  private: boolean
}

export interface TodoRequest {
  memberProfileId?: string | null
  title: string
  notes: string | null
  dueOn: string | null
  durationMinutes: number | null
  priority: TodoPriority
  tags: string[]
  /** A project in progress (or the todo's current one); null for a loose todo. */
  projectId: string | null
  /** Optional time on the due day, "hh:mm:ss"; needs a due day. Omitted on an update, the time is cleared. */
  dueAt?: string | null
  remindMinutesBefore?: number | null
  /** Omitted on an update, it is kept. */
  private?: boolean
}

export type ProjectState = 'active' | 'done' | 'abandoned'

/**
 * `done` / `total`: done todos over the todos that are not abandoned, those of every sub-project included.
 * `parentId`: its parent project when it is a sub-project; `subProjects`: its direct sub-projects in progress.
 */
export interface TaskProjectDto {
  id: string
  title: string
  notes: string | null
  dueOn: string | null
  state: ProjectState
  hasImage: boolean
  updatedAt: string
  done: number
  total: number
  open: number
  parentId: string | null
  subProjects: number
}

export interface TaskProjectRefDto { id: string, title: string }
/** Its own todos, its direct sub-projects and its ancestors from the top project down to its parent. */
export interface TaskProjectDetailDto { project: TaskProjectDto, todos: TodoDto[], subProjects: TaskProjectDto[], ancestors: TaskProjectRefDto[] }
/** `parentId`: a project in progress (or the current parent), never itself nor one of its sub-projects; null at the top. */
export interface TaskProjectRequest { title: string, notes: string | null, dueOn: string | null, parentId: string | null }

export type RecurrenceKind = 'fixed' | 'delay'
export type RecurrenceUnit = 'day' | 'week' | 'month'
export type RoutineState = 'active' | 'paused' | 'stopped'

/** `days`: 1 (Monday) to 7 (Sunday), for a weekly recurrence. */
export interface RecurrenceDto { kind: RecurrenceKind, unit: RecurrenceUnit, every: number, days: number[], monthDay: number, delayDays: number }

export interface TaskRoutineDto {
  id: string
  memberProfileId: string
  title: string
  notes: string | null
  durationMinutes: number | null
  priority: TodoPriority
  tags: string[]
  recurrence: RecurrenceDto
  startOn: string
  state: RoutineState
  /** The open due day; none while paused or stopped. */
  nextDueOn: string | null
  isLate: boolean
  streak: number
  record: number
  lastDoneOn: string | null
  doneToday: boolean
  hasImage: boolean
  updatedAt: string
  moment: TaskMoment | null
  /** Optional time of its due days, "hh:mm:ss" (ADR 0034). */
  at: string | null
  remindMinutesBefore: number | null
  /** « Privé »: the calendars only say « Occupé » (ADR 0050). */
  private: boolean
}

export interface RoutinePassDto { id: string, kind: 'done' | 'skipped', day: string, dueOn: string, onTime: boolean, note: string | null }
export interface TaskRoutineDetailDto { routine: TaskRoutineDto, passes: RoutinePassDto[] }

export interface RecurrenceRequest {
  kind: RecurrenceKind
  unit: RecurrenceUnit | null
  every: number | null
  days: number[] | null
  monthDay: number | null
  delayDays: number | null
}

export interface TaskRoutineRequest {
  memberProfileId?: string | null
  title: string
  notes: string | null
  durationMinutes: number | null
  priority: TodoPriority
  tags: string[]
  recurrence: RecurrenceRequest
  startOn: string | null
  /** Moment of the day it is usually done (ADR 0023); null for « dans la journée ». */
  moment: TaskMoment | null
  /** Optional time of its due days, "hh:mm:ss" (ADR 0034). Omitted on an update, the time is cleared. */
  at?: string | null
  remindMinutesBefore?: number | null
  /** Omitted on an update, it is kept. */
  private?: boolean
}

export type TaskMoment = 'matin' | 'midi' | 'soir'

/** Open todos due within a week (late ones included), undated open todos and those done today; routines due within a week or done today. */
export interface TaskTodayDto { today: string, todos: TodoDto[], routines: TaskRoutineDto[] }

export type RoutineStateFilter = 'active' | 'stopped' | 'all'


export type TodoStateFilter = TodoState | 'all'

/** One thing to put in a « Prêt à partir » bag (ADR 0051). */
export interface BagItemDto { id: string, label: string, optional: boolean, packed: boolean }

/** `cardState`: its printed card was never generated, is `stale` (« à réimprimer ») or `current`; `cards`: how many its list takes. */
export interface BagDto {
  id: string
  name: string
  icon: string
  color: string
  items: BagItemDto[]
  cardState: 'never' | 'stale' | 'current'
  printedAt: string | null
  archived: boolean
  cards: number
}
export interface BagItemRequest { id: string | null, label: string, optional: boolean }
export interface BagRequest { name: string, icon: string, color: string, items: BagItemRequest[] }
