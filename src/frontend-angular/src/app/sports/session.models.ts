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
