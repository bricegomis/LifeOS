/** Sport module models (ADR 0013), mirroring the API DTOs. */

export interface SportOption { code: string, label: string, hasDistance: boolean }
export interface SportCatalog { sports: SportOption[], today: string }

export interface SportTemplateRequest {
  name: string
  sport: string
  durationMinutes: number
  distanceKm: number | null
  calories: number
}

export interface SportTemplateDto extends SportTemplateRequest {
  id: string
  sportLabel: string
  isArchived: boolean
}

/** The five feelings asked by the watch at the end of a session (ADR 0019). */
export type SessionFeel = 'very_weak' | 'weak' | 'normal' | 'strong' | 'very_strong'

export interface SportSessionRequest {
  memberProfileId?: string | null
  /** Paris day of the start. */
  date: string
  /** Paris times, HH:mm; an end before the start is on the next day. */
  startTime: string
  endTime: string
  sport: string
  templateId: string | null
  /** Active time; end minus start when null. */
  durationMinutes: number | null
  distanceKm: number | null
  calories: number | null
  /** 1 (very easy) to 10 (maximal). */
  effort: number | null
  feel: SessionFeel | null
  averageHeartRate: number | null
  maxHeartRate: number | null
  notes: string
}

export interface SportSessionDto {
  id: string
  memberProfileId: string
  date: string
  startedAt: string
  endedAt: string
  sport: string
  sportLabel: string
  templateId: string | null
  templateName: string | null
  durationMinutes: number
  distanceKm: number | null
  calories: number | null
  effort: number | null
  feel: SessionFeel | null
  feelLabel: string | null
  averageHeartRate: number | null
  maxHeartRate: number | null
  notes: string
  source: 'manual' | 'garmin'
  elevationGainMeters: number | null
  averageSpeedKmh: number | null
  aerobicTrainingEffect: number | null
  anaerobicTrainingEffect: number | null
  /** Seconds in heart rate zones 1 to 5; Garmin only. */
  heartRateZoneSeconds: number[] | null
  garminActivityId: number | null
  garminType: string | null
  garminName: string | null
  sportOverridden: boolean
  /** Follow-up of a done session (ADR 0036). */
  photoCount: number
  loadCount: number
  aftermath: SessionAftermathDto | null
  /** Only when one session is read. */
  photos?: SessionPhotoDto[] | null
  loads?: SessionLoadDto[] | null
  /** The WOD of a CrossFit session (ADR 0040) with its history; only when one session is read. */
  wod?: SessionWodDto | null
}

export type WodFormat = 'fortime' | 'amrap' | 'emom' | 'tabata' | 'force' | 'other'

export interface WodMovementDto {
  id: string
  exerciseId: string
  exerciseName: string
  /** Acronyms of the exercise (T2B). */
  aliases: string[]
  /** As the board writes them: « 21-15-9 ». */
  reps: string | null
  loadKg: number | null
  scaled: boolean
}

export interface WodHistoryDto { sessionId: string, date: string, format: WodFormat, scoreLabel: string | null, rx: boolean }

/** The latest earlier WOD of the same name; `trend` only when both have the same format and the same Rx or scaled. */
export interface WodComparisonDto { sessionId: string, date: string, scoreLabel: string | null, rx: boolean, comparable: boolean, trend: 'better' | 'worse' | 'same' | null }

export interface SessionWodRequest {
  name: string
  format: WodFormat
  timeCapMinutes: number | null
  scoreSeconds: number | null
  scoreRounds: number | null
  scoreReps: number | null
  scoreLoadKg: number | null
  scoreText: string | null
  note: string | null
  movements: { exerciseId: string, reps: string | null, loadKg: number | null, scaled: boolean }[]
}

export interface SessionWodDto extends Omit<SessionWodRequest, 'movements'> {
  formatLabel: string
  /** Every movement as prescribed. */
  rx: boolean
  scoreLabel: string | null
  movements: WodMovementDto[]
  history: WodHistoryDto[]
  comparison: WodComparisonDto | null
}

export interface SessionPhotoDto { id: string, position: number, contentType: string, addedAt: string }

export interface SessionLoadLastDto { sessionId: string, date: string, loadKg: number | null, sets: number | null, reps: number | null, note: string | null }

/** A line of loads and results: always an exercise of the library (ADR 0036). */
export interface SessionLoadDto {
  id: string
  exerciseId: string
  exerciseName: string
  loadKg: number | null
  sets: number | null
  reps: number | null
  note: string | null
  last: SessionLoadLastDto | null
  loadDeltaKg: number | null
}

export interface SessionLoadRequest { exerciseId: string, loadKg: number | null, sets: number | null, reps: number | null, note: string | null }

/** « Suites de la séance »: zones of the exercise card, intensity 1-10, days it bothered after the session. */
export interface SessionAftermathRequest { zones: string[], maxIntensity: number, days: number, preventedTraining: boolean, note: string | null }

export interface SessionAftermathDto extends SessionAftermathRequest { zoneLabels: string[], lastDay: string, notedAt: string }

/** « Consignes pour Claude » of the main profile (ADR 0036). */
export interface SportGuidelinesDto { memberProfileId: string, text: string, updatedBy: 'user' | 'assistant' | null, updatedAt: string | null }

/** VO2max estimated by the watch on one day (ADR 0019). */
export interface Vo2MaxDto { date: string, sport: 'running' | 'cycling', sportLabel: string, value: number }

export type GarminState = 'never' | 'ok' | 'mfa_requested' | 'code_refused' | 'code_expired' | 'credentials_refused' | 'error'

/** The Garmin connection of the account, reported by the garmin-sync service. */
export interface GarminStatusDto {
  state: GarminState
  stateLabel: string
  message: string | null
  waitsForCode: boolean
  lastSeenAt: string | null
  lastSuccessAt: string | null
  lastSuccessSummary: string | null
  lastErrorAt: string | null
  lastError: string | null
  nextSyncAt: string | null
  syncRequested: boolean
  reconnectRequested: boolean
  codePending: boolean
}

export interface ImportTokenDto { id: string, name: string, hint: string, memberProfileId: string, createdAt: string, lastUsedAt: string | null }
/** The secret is shown once. */
export interface CreatedImportTokenDto { info: ImportTokenDto, token: string }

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
