import type { DiscomfortDayDto, ExtraSessionDto, PlannedSessionDto, PlannedSessionRequest, PlannerGoalDto, SessionState, SportChoice, TemplateChoice } from './planning.models'
import { DAY_END, DAY_START, MIN_DURATION, minutesOf, STEP, timeOf } from './planner-rules.ts'

/** Sport sessions of the Semainier (ADR 0036): what a block shows, how blocks share a column, the goals strip and the window. */

export const STATE_LABELS: Record<SessionState, string> = {
  planned: 'Prévue', done: 'Faite', notdone: 'Pas faite', tovalidate: 'À valider', pending: 'Proposée', refused: 'Refusée', expired: 'Expirée',
}

/** The states drawn in the calendar: a refused or expired proposal is not. */
export function isShown(session: PlannedSessionDto): boolean { return session.state !== 'refused' && session.state !== 'expired' }

/** A session still to do (planned or proposed) warns of the meals it overlaps; a done or skipped one no longer does. */
export function isActive(session: PlannedSessionDto): boolean { return session.state === 'planned' || session.state === 'pending' }

/** Moved or resized by hand: what is still a plan, not a done or skipped session. */
export function isDraggable(session: PlannedSessionDto): boolean { return isActive(session) || session.state === 'tovalidate' }

const parisClock = new Intl.DateTimeFormat('fr-FR', { timeZone: 'Europe/Paris', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })

/** Paris minutes since midnight of an instant, whatever the device's time zone. */
export function parisMinutes(instant: string): number {
  const [h, m] = parisClock.format(new Date(instant)).split(':')
  return Number(h) * 60 + Number(m)
}

/** Where the block sits: at the done session's real time when one validated it (Garmin took over), else as planned. */
export function sessionSlot(session: PlannedSessionDto): { start: number, duration: number } {
  if (session.state === 'done' && session.doneSession) {
    const start = Math.max(DAY_START, Math.min(DAY_END - MIN_DURATION, parisMinutes(session.doneSession.startedAt)))
    return { start, duration: Math.max(MIN_DURATION, Math.min(DAY_END - start, session.doneSession.durationMinutes)) }
  }
  return { start: minutesOf(session.start), duration: session.durationMinutes }
}

/** The sport really done replaces the planned one when it differs; else the routine, the template or the sport. */
export function sessionTitle(session: PlannedSessionDto): string {
  const done = session.state === 'done' ? session.doneSession : null
  if (done && done.sport !== session.sport) return done.sportLabel
  return session.routineName ?? session.templateName ?? session.sportLabel
}

export function sessionIcon(session: PlannedSessionDto, sportIcon: (sport: string) => string): string {
  switch (session.state) {
    case 'done': return 'check_circle'
    case 'pending': return 'star_shine'
    case 'tovalidate': return 'pending_actions'
    case 'notdone': return 'cancel'
    default: return sportIcon(session.sport)
  }
}

/** « 8,2 » */
export function decimalText(value: number, digits = 1): string {
  return String(Math.round(value * 10 ** digits) / 10 ** digits).replace('.', ',')
}

/** « 45 min », « 1 h 15 » */
export function durationText(minutes: number): string {
  return minutes < 60 ? `${minutes} min` : `${Math.floor(minutes / 60)} h${minutes % 60 ? ' ' + String(minutes % 60).padStart(2, '0') : ''}`
}

export function doneByLabel(session: PlannedSessionDto): string {
  switch (session.doneBy) {
    case 'garmin': return 'Garmin'
    case 'session': return 'Saisie dans Sport'
    case 'routine': return 'Passage de routine'
    case 'hand': return 'À la main'
    default: return ''
  }
}

/** The second line of a block: the state, the sport under a template or routine, the distance; for a done session, what did it. */
export function sessionMeta(session: PlannedSessionDto, withNote = false): string {
  if (session.state === 'done') {
    const done = session.doneSession
    const bits = [doneByLabel(session)]
    if (done) {
      bits.push(`${done.durationMinutes} min`)
      if (done.distanceKm) bits.push(`${decimalText(done.distanceKm)} km`)
      if (done.sport !== session.sport) bits.push(`prévu : ${session.sportLabel}`)
    }
    return bits.filter(Boolean).join(' · ')
  }
  if (session.state === 'notdone') return ['Pas faite', session.notDoneReason ?? ''].filter(Boolean).join(' · ')
  const bits = [STATE_LABELS[session.state]]
  if (session.routineName || session.templateName) bits.push(session.sportLabel)
  if (session.distanceKm) bits.push(`${decimalText(session.distanceKm)} km`)
  if (withNote && session.note) bits.push(session.note)
  return bits.join(' · ')
}

// Done sessions that were not planned (« en plus »)

/**
 * Where an unplanned done session is drawn: at its real Paris start of its day, clamped to the calendar (6:00-21:00). A session
 * crossing midnight stays on the day it started, cut at the end of the calendar; the label gives its real times.
 */
export function extraSlot(extra: ExtraSessionDto): { start: number, duration: number } {
  const real = parisMinutes(extra.startedAt)
  const start = Math.max(DAY_START, Math.min(DAY_END - MIN_DURATION, real))
  const end = Math.max(start + MIN_DURATION, Math.min(DAY_END, real + extra.durationMinutes))
  return { start, duration: end - start }
}

/** « 8:14 – 8:35 », the real times; « 23:30 – 0:30 (+1 j) » when the session crosses midnight. */
export function extraRange(extra: ExtraSessionDto): string {
  const start = parisMinutes(extra.startedAt), end = start + extra.durationMinutes
  const clock = (m: number) => `${Math.floor(m / 60)}:${String(m % 60).padStart(2, '0')}`
  return end >= 24 * 60 ? `${clock(start)} – ${clock(end - 24 * 60)} (+1 j)` : `${clock(start)} – ${clock(end)}`
}

export function extraSourceLabel(extra: Pick<ExtraSessionDto, 'source'>): string { return extra.source === 'garmin' ? 'Garmin' : 'Manuelle' }

export function extraTitle(extra: ExtraSessionDto): string { return extra.templateName ?? extra.sportLabel }

/** « En plus · 21 min · 3,44 km · Garmin ». */
export function extraMeta(extra: ExtraSessionDto): string {
  return ['En plus', durationText(extra.durationMinutes), extra.distanceKm ? `${decimalText(extra.distanceKm, 2)} km` : '', extraSourceLabel(extra)]
    .filter(Boolean).join(' · ')
}

// Blocks sharing a day

export interface Span { id: string, start: number, duration: number }
export interface Lane { col: number, cols: number }

/**
 * Blocks whose times overlap sit side by side: each group of overlapping blocks is split in as many lanes as it needs, a block
 * taking the first lane free at its start.
 */
export function lanes(spans: Span[]): Map<string, Lane> {
  const sorted = [...spans].sort((a, b) => a.start - b.start || a.duration - b.duration || a.id.localeCompare(b.id))
  const result = new Map<string, Lane>()
  let group: { id: string, col: number }[] = [], ends: number[] = [], groupEnd = -1
  const close = () => { for (const g of group) result.set(g.id, { col: g.col, cols: ends.length }); group = []; ends = []; groupEnd = -1 }
  for (const span of sorted) {
    if (group.length && span.start >= groupEnd) close()
    let col = ends.findIndex(end => end <= span.start)
    if (col < 0) col = ends.length
    ends[col] = span.start + span.duration
    group.push({ id: span.id, col })
    groupEnd = Math.max(groupEnd, span.start + span.duration)
  }
  close()
  return result
}

// Goals of the week

export interface GoalLine { label: string, value: string, sub: string, donePct: number, planPct: number, missing: boolean }

function amount(goal: PlannerGoalDto, value: number): string {
  if (goal.kind !== 'volume') return decimalText(value)
  if (goal.unit === 'hours') return `${decimalText(value)} h`
  if (goal.unit === 'kcal') return `${Math.round(value)} kcal`
  return `${decimalText(value)} km`
}

/** One goal of the strip: done over target, then planned, proposed and what is missing (ADR 0036: fait / prévu / proposé). */
export function goalLine(goal: PlannerGoalDto): GoalLine {
  const count = goal.kind !== 'volume'
  const target = goal.target || 1
  const left = Math.round((goal.target - goal.achieved - goal.planned - goal.proposed) * 10) / 10
  const bits: string[] = []
  if (goal.planned > 0) bits.push(count ? `${decimalText(goal.planned)} prévue${goal.planned > 1 ? 's' : ''}` : `${amount(goal, goal.planned)} prévus`)
  if (goal.proposed > 0) bits.push(count ? `${decimalText(goal.proposed)} proposée${goal.proposed > 1 ? 's' : ''}` : `${amount(goal, goal.proposed)} proposés`)
  if (goal.reached) bits.push('atteint')
  else if (left > 0.05) bits.push(count ? `il en manque ${decimalText(left)}` : `il manque ${amount(goal, left)}`)
  else if (!bits.length) bits.push('rien de prévu')
  const donePct = Math.min(100, Math.round(goal.achieved / target * 100))
  const value = count ? `${decimalText(goal.achieved)} / ${decimalText(goal.target)}` : `${amount(goal, goal.achieved).split(' ')[0]} / ${amount(goal, goal.target)}`
  return {
    label: goal.label, value, sub: bits.join(' · '),
    donePct, planPct: Math.min(100 - donePct, Math.round((goal.planned + goal.proposed) / target * 100)),
    missing: !goal.reached && left > 0.05,
  }
}

/** « cuisses, fessiers 8 », the pink note of a day still bothered after a session. */
export function discomfortText(days: DiscomfortDayDto[]): string {
  if (!days.length) return ''
  const zones = [...new Set(days.flatMap(d => d.zoneLabels.map(z => z.toLocaleLowerCase('fr'))))]
  return `${zones.join(', ') || 'gêne'} ${Math.max(...days.map(d => d.maxIntensity))}`
}

/** The day head's note: proposed sessions first, else those to validate. */
export function dayNote(sessions: PlannedSessionDto[]): string {
  const proposed = sessions.filter(s => s.state === 'pending').length
  if (proposed) return `${proposed} proposée${proposed > 1 ? 's' : ''}`
  return sessions.some(s => s.state === 'tovalidate') ? 'À valider' : ''
}

// The session window

export type ContentKind = 'none' | 'template' | 'routine'
export type RemindChoice = 'none' | '0' | '15' | '60'

export const REMIND_CHOICES: { id: RemindChoice, label: string }[] = [
  { id: 'none', label: 'Non' }, { id: '0', label: 'À l’heure' }, { id: '15', label: '15 min avant' }, { id: '60', label: '1 h avant' },
]

export const CONTENT_KINDS: { id: ContentKind, label: string, icon: string }[] = [
  { id: 'none', label: 'Aucun', icon: 'block' },
  { id: 'template', label: 'Séance type', icon: 'bookmark' },
  { id: 'routine', label: 'Routine', icon: 'format_list_numbered' },
]

/** The sport of a routine when none fits better: « Renforcement » (poids du corps). */
export const ROUTINE_SPORT = 'bodyweight'
const ROUTINE_SPORTS = ['bodyweight', 'strength', 'mobility']

/** Durations offered, every 15 minutes up to 4 h, plus the current one when longer. */
export function durationChoices(current: number): { value: number, label: string }[] {
  const values = Array.from({ length: 16 }, (_, i) => (i + 1) * STEP)
  if (!values.includes(current)) values.push(current)
  return values.sort((a, b) => a - b).map(value => ({ value, label: durationText(value) }))
}

/** Walking is never planned: it is an « en plus » (ADR 0036). */
export function plannableSports(sports: SportChoice[]): SportChoice[] { return sports.filter(s => s.code !== 'walking') }

export interface SessionDraft {
  date: string
  start: string
  duration: number
  sport: string
  kind: ContentKind
  templateId: string
  routineId: string
  distance: string
  note: string
  remind: RemindChoice
}

export const DEFAULT_SESSION_START = 18 * 60 + 30
export const DEFAULT_SESSION_DURATION = 45

export function sessionDraft(session: PlannedSessionDto | null, date: string, start: number, duration: number): SessionDraft {
  if (!session) {
    return { date, start: timeOf(start).slice(0, 5), duration, sport: 'running', kind: 'none', templateId: '', routineId: '', distance: '', note: '',
      remind: 'none' }
  }
  return {
    date: session.date, start: session.start.slice(0, 5), duration: session.durationMinutes, sport: session.sport,
    kind: session.routineId ? 'routine' : session.templateId ? 'template' : 'none',
    templateId: session.templateId ?? '', routineId: session.routineId ?? '',
    distance: session.distanceKm == null ? '' : String(session.distanceKm), note: session.note ?? '',
    remind: session.remindMinutesBefore == null ? 'none' : String(session.remindMinutesBefore) as RemindChoice,
  }
}

/** Picking a template copies its sport, duration (by quarter hours) and distance; a routine keeps a fitting sport. */
export function applyKind(draft: SessionDraft, kind: ContentKind, templates: TemplateChoice[], routines: { id: string }[]): void {
  draft.kind = kind
  if (kind === 'template') { const first = templates.find(t => t.id === draft.templateId) ?? templates[0]; if (first) applyTemplate(draft, first) }
  if (kind === 'routine') {
    draft.routineId ||= routines[0]?.id ?? ''
    if (!ROUTINE_SPORTS.includes(draft.sport)) draft.sport = ROUTINE_SPORT
    draft.distance = ''
  }
}

export function applyTemplate(draft: SessionDraft, template: TemplateChoice): void {
  draft.templateId = template.id
  draft.sport = template.sport
  draft.duration = Math.max(STEP, Math.ceil(template.durationMinutes / STEP) * STEP)
  draft.distance = template.distanceKm == null ? '' : String(template.distanceKm)
}

export function hasDistance(draft: SessionDraft, sports: SportChoice[]): boolean {
  return draft.kind !== 'routine' && !!sports.find(s => s.code === draft.sport)?.hasDistance
}

/** The request of a draft, or the message saying what is missing. */
export function sessionRequest(draft: SessionDraft, sports: SportChoice[]): PlannedSessionRequest | string {
  if (!draft.start) return 'Donne l’heure de début.'
  const start = minutesOf(draft.start)
  if (start % STEP) return 'L’heure va par quart d’heure (18:00, 18:15, 18:30…).'
  if (start < DAY_START || start + draft.duration > DAY_END) return 'Une séance se tient entre 6:00 et 21:00.'
  if (draft.kind === 'template' && !draft.templateId) return 'Choisis la séance type.'
  if (draft.kind === 'routine' && !draft.routineId) return 'Choisis la routine.'
  let distanceKm: number | null = null
  if (hasDistance(draft, sports) && draft.distance.trim()) {
    distanceKm = Number(draft.distance.trim().replace(',', '.'))
    if (!Number.isFinite(distanceKm) || distanceKm < 0 || distanceKm > 1000) return 'La distance est un nombre de kilomètres, de 0 à 1000.'
  }
  return {
    date: draft.date, start: timeOf(start), durationMinutes: draft.duration, sport: draft.sport,
    templateId: draft.kind === 'template' ? draft.templateId : null, routineId: draft.kind === 'routine' ? draft.routineId : null,
    distanceKm, note: draft.note.trim() || null, remindMinutesBefore: draft.remind === 'none' ? null : Number(draft.remind),
  }
}

/**
 * The done session « Faite » created for a session marked done by hand: « Annuler « Faite » » removes it with the mark, as the
 * home page does, so Garmin and the routine decide again. Null when the session was not marked by hand or created nothing.
 */
export function createdByHand(s: Pick<PlannedSessionDto, 'doneBy' | 'doneSession'>): string | null {
  return s.doneBy === 'hand' && s.doneSession?.source === 'manual' ? s.doneSession.id : null
}
