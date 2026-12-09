/** API models of the Health module (ADR 0018). Dates are ISO days (yyyy-MM-dd). */
export type SupplementUnit = 'gelule' | 'comprime' | 'g' | 'ml' | 'goutte' | 'dose'
export type SupplementMoment = 'matin' | 'midi' | 'soir' | 'choix'
export type PeriodUnit = 'week' | 'month'

export interface SupplementLinkDto { label: string, url: string }
export interface SupplementPeriodDto { kind: 'year' | 'cure', startOn: string, cureLength: number, cureUnit: PeriodUnit, pauseLength: number, pauseUnit: PeriodUnit }
export interface SupplementStatusDto { active: boolean, dayInCure: number | null, cureDays: number | null, daysLeft: number | null, nextCureOn: string | null, ended: boolean }
export interface SupplementDayDto { day: string, taken: boolean, active: boolean }

export interface SupplementDto {
  id: string
  name: string
  notes: string | null
  dose: number
  unit: SupplementUnit
  moment: SupplementMoment
  packageContent: number
  packagePrice: number | null
  shop: string | null
  links: SupplementLinkDto[]
  period: SupplementPeriodDto
  isStopped: boolean
  hasImage: boolean
  updatedAt: string
  /** price × dose × 30 / contents, for the share of days in cure; null without a price. */
  monthlyCost: number | null
  status: SupplementStatusDto
  takenToday: boolean
  streak: number
  /** The last 14 days, oldest first. */
  recentDays: SupplementDayDto[]
}

export interface SupplementListDto { today: string, monthlyTotal: number, supplements: SupplementDto[] }

export interface SupplementRequest {
  name: string
  notes: string | null
  dose: number
  unit: SupplementUnit
  moment: SupplementMoment
  packageContent: number
  packagePrice: number | null
  shop: string | null
  links: { label: string | null, url: string }[]
  period: { kind: 'year' | 'cure', startOn: string | null, cureLength: number | null, cureUnit: PeriodUnit | null, pauseLength: number | null, pauseUnit: PeriodUnit | null }
}

export type SymptomKind = 'physique' | 'mental'
export interface SymptomTypeDto { id: string, name: string, kind: SymptomKind, isArchived: boolean }
/** `time` is "HH:mm:ss" when given. */
export interface SymptomEntryDto { id: string, symptomTypeId: string, symptomName: string, kind: SymptomKind, day: string, time: string | null, intensity: number, note: string | null }
export interface SymptomDayDto { day: string, calm: boolean, maxIntensity: number | null, entries: SymptomEntryDto[] }
/** Days from `from` to `today`, newest first, only those with something noted. */
export interface SymptomJournalDto { today: string, from: string, days: SymptomDayDto[], types: SymptomTypeDto[] }
export interface SymptomEntryRequest { symptomTypeId: string, day: string | null, time: string | null, intensity: number, note: string | null }
export interface CheckinRequest { day: string | null, calm: boolean, symptoms: { symptomTypeId: string, intensity: number }[] }

/** in_lab: in the lab range while no personal target is set. */
export type MarkerStatus = 'below_lab' | 'above_lab' | 'in_target' | 'normal' | 'in_lab'
export type MarkerTrend = 'better' | 'worse' | 'stable' | 'in_target' | 'in_lab'
/**
 * A value as read for a marker (ADR 0033): `value` in the marker's unit (null when the report's unit cannot be converted),
 * `rawValue` and `rawUnit` as written on the report; the range that placed it (`report` = printed on the report, in `rawUnit`).
 */
export interface MarkerValueDto {
  analysisId: string, day: string, value: number | null, status: MarkerStatus | null, rawValue: number, rawUnit: string,
  labMin: number | null, labMax: number | null, labOrigin: 'report' | 'catalog' | 'own' | null
}
export interface MarkerSourceDto { title: string, url: string | null, kind: string, supports: string[], note: string | null }
export interface MarkerDto {
  id: string
  /** own: the profile's own marker; common: an entry of the shared catalogue (ADR 0033), read-only but for the personal settings. */
  kind: 'own' | 'common'
  catalogKey: string | null
  /** Shown by default and counted in to do; a common marker not followed stays available. */
  followed: boolean
  name: string
  aliases: string[]
  unit: string
  /** Accepted units, the marker's own first. */
  units: string[]
  /** Today's lab range for the profile, in `unit`. */
  labMin: number | null
  labMax: number | null
  /** The catalogue band it comes from ("homme, dès 18 ans"). */
  labBand: string | null
  targetMin: number | null
  targetMax: number | null
  targetOrigin: 'own' | 'personal' | 'catalog' | null
  targetBand: string | null
  targetReason: string | null
  /** 0: once. */
  frequencyMonths: number
  /** Common marker: the profile's own frequency, null = the catalogue's. */
  personalFrequencyMonths: number | null
  panels: string[]
  isArchived: boolean
  /** Oldest first. */
  values: MarkerValueDto[]
  status: MarkerStatus | null
  trend: MarkerTrend | null
  nextDueOn: string | null
  due: boolean
  late: boolean
  /** What it measures and what it is used for. */
  description: string | null
  /** What a value below the range can mean. */
  whenLow: string | null
  /** What a value above the range can mean. */
  whenHigh: string | null
  sources: MarkerSourceDto[]
  /** Last review of the catalogue card; null until the sourcing pass. */
  reviewedOn: string | null
  /** The catalogue has a range for a sex or an age the profile has not given. */
  needsFacts: boolean
}
/** `sex` and `birthDate`: the health profile's, which the catalogue's ranges need. */
export interface MarkerListDto { today: string, markers: MarkerDto[], panels: string[], sex: 'homme' | 'femme' | null, birthDate: string | null }
export interface MarkerRequest {
  name: string, unit: string, labMin: number | null, labMax: number | null, targetMin: number | null, targetMax: number | null, frequencyMonths: number, panels: string[],
  description: string | null, whenLow: string | null, whenHigh: string | null
}
/** Personal settings of a common marker: a target replacing the catalogue's (none = the catalogue's) and a frequency (null = the catalogue's). */
export interface MarkerSettingsRequest { targetMin: number | null, targetMax: number | null, targetReason: string | null, frequencyMonths: number | null }
/** `value` in the marker's `unit` (null when it cannot be converted); `rawValue`, `rawUnit` and the range as written on the report. */
export interface AnalysisValueDto {
  markerId: string, markerName: string, unit: string, value: number | null, status: MarkerStatus | null, rawValue: number, rawUnit: string,
  labMin: number | null, labMax: number | null
}
export interface AnalysisDto { id: string, day: string, laboratory: string | null, notes: string | null, documentId: string | null, values: AnalysisValueDto[] }
export interface AnalysisValueRequest { markerId: string, value: number, unit: string | null, labMin: number | null, labMax: number | null }
export interface AnalysisRequest { day: string | null, laboratory: string | null, notes: string | null, documentId: string | null, values: AnalysisValueRequest[] }
export type MeasureStatus = 'below_target' | 'in_target' | 'above_target'
/** A hand-typed value (`manual`, with its id) or a day read from Garmin (`garmin`, no id, not deletable here). */
export interface MeasurementDto { id: string | null, day: string, value: number, note: string | null, status: MeasureStatus | null, source: 'manual' | 'garmin' }
/** A kind of body measure with an optional personal target; status is the last value's, null without a target. */
export interface MeasureTypeDto {
  id: string, name: string, unit: string, targetMin: number | null, targetMax: number | null, isArchived: boolean, values: MeasurementDto[], status: MeasureStatus | null,
  /** The Garmin value it follows (garmin_resting_heart_rate) and its label, or null. */
  source: MeasureSource | null, sourceLabel: string | null
}
export type MeasureSource = 'garmin_resting_heart_rate'
export interface MeasureTypeRequest { name: string, unit: string, targetMin: number | null, targetMax: number | null, source: MeasureSource | null }

export type HealthDocumentType = 'ordonnance' | 'compte_rendu' | 'resultat' | 'bilan' | 'autre'
export interface HealthDocumentFileDto { id: string, contentType: string, size: number, originalName: string | null }
export interface HealthDocumentDto {
  id: string, type: HealthDocumentType, title: string, day: string, who: string | null, notes: string | null, files: HealthDocumentFileDto[], analysisIds: string[]
}
export interface HealthDocumentRequest { type: HealthDocumentType, title: string, day: string | null, who: string | null, notes: string | null }
/** `time` is "HH:mm:ss" when given. */
export interface AppointmentDto {
  id: string, day: string, time: string | null, who: string, reason: string | null, place: string | null, notes: string | null, bookingUrl: string | null,
  reportDocumentId: string | null, reportTitle: string | null
}
export interface AppointmentListDto { today: string, upcoming: AppointmentDto[], past: AppointmentDto[] }
export interface AppointmentRequest {
  day: string, time: string | null, who: string, reason: string | null, place: string | null, notes: string | null, bookingUrl: string | null, reportDocumentId: string | null
}

/** One day of sleep and recovery imported from Garmin (ADR 0019); private like all health data. */
export interface WellnessDto {
  date: string
  sleepStart: string | null
  sleepEnd: string | null
  sleepSeconds: number | null
  deepSleepSeconds: number | null
  lightSleepSeconds: number | null
  remSleepSeconds: number | null
  awakeSeconds: number | null
  sleepScore: number | null
  sleepQuality: string | null
  restingHeartRate: number | null
  hrvNightAverage: number | null
  hrvWeeklyAverage: number | null
  hrvBaselineLow: number | null
  hrvBaselineHigh: number | null
  hrvStatus: string | null
  hrvStatusLabel: string | null
  respiration: number | null
  spO2: number | null
  bodyBatteryWake: number | null
  bodyBatteryHigh: number | null
  bodyBatteryLow: number | null
  stressAverage: number | null
  steps: number | null
  updatedAt: string
}

/** ADR 0026: a followed genetic variant; status unread, not_found, no_call or found. */
export type VariantStatus = 'unread' | 'not_found' | 'no_call' | 'found'
export interface GeneticVariantDto {
  id: string, rsid: string, gene: string, name: string, group: string, watchAllele: string | null, genotype: string | null, status: VariantStatus,
  copies: number | null, readAt: string | null, about: string | null, means: string | null, todo: string | null, markerIds: string[]
}
export interface GenotypeSourceDto { documentId: string, fileId: string, documentTitle: string, fileName: string | null, size: number, chosenAt: string }
export interface GenotypeDto {
  source: GenotypeSourceDto | null, variants: GeneticVariantDto[], groups: string[], apoE: { label: string | null, rs429358: string | null, rs7412: string | null }
}
export interface GeneticVariantRequest {
  rsid: string, gene: string | null, name: string | null, group: string | null, watchAllele: string | null, markerIds: string[],
  about: string | null, means: string | null, todo: string | null
}
export interface GenotypeLookupDto { rsid: string, genotype: string | null }
