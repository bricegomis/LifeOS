import { decimal } from './sport-format.ts'
import type { SessionWodDto, SessionWodRequest, WodComparisonDto, WodFormat } from './sports.models.ts'

/**
 * Rules of the WOD of a CrossFit session (ADR 0040, lot 2): the formats and the score fields each one takes, the draft the
 * window edits, its conversion to a request, and how a comparison with the last time reads.
 */

export type ScoreField = 'time' | 'rounds' | 'minutes' | 'reps' | 'load' | 'text'

export interface WodFormatInfo { value: WodFormat, label: string, hint: string, fields: readonly ScoreField[] }

export const WOD_FORMATS: readonly WodFormatInfo[] = [
  { value: 'fortime', label: 'For Time', hint: 'Un travail fixé, le score est le temps.', fields: ['time'] },
  { value: 'amrap', label: 'AMRAP', hint: 'Le time cap est la durée ; le score compte les tours et les répétitions.', fields: ['rounds', 'reps'] },
  { value: 'emom', label: 'EMOM', hint: 'Une série par minute ; le score est le nombre de minutes réussies.', fields: ['minutes'] },
  { value: 'tabata', label: 'Tabata', hint: '8 tours de 20 s d’effort et 10 s de repos ; le score est le pire tour.', fields: ['reps'] },
  { value: 'force', label: 'Force', hint: 'Une charge pour des répétitions ; le score est la charge la plus lourde.', fields: ['load', 'reps'] },
  { value: 'other', label: 'Autre', hint: 'Un résultat en texte libre.', fields: ['text'] },
]

const OTHER: WodFormatInfo = { value: 'other', label: 'Autre', hint: 'Un résultat en texte libre.', fields: ['text'] }
export function formatInfo(format: WodFormat): WodFormatInfo { return WOD_FORMATS.find(f => f.value === format) ?? OTHER }

export interface WodMovementDraft { exerciseId: string, name: string, aliases: string[], reps: string, loadKg: string, scaled: boolean }

/** Everything typed in the window, as text. */
export interface WodDraft {
  name: string
  format: WodFormat
  timeCap: string
  time: string
  rounds: string
  minutes: string
  reps: string
  load: string
  text: string
  note: string
  movements: WodMovementDraft[]
}

export function emptyWodDraft(): WodDraft {
  return { name: '', format: 'fortime', timeCap: '', time: '', rounds: '', minutes: '', reps: '', load: '', text: '', note: '', movements: [] }
}

/** « 5:12 » (or « 1:05:00 ») to seconds; null when it is not a time. */
export function parseTime(text: string): number | null {
  const match = /^(?:(\d{1,2}):)?(\d{1,3}):([0-5]\d)$/.exec(text.trim())
  if (!match) return null
  return Number(match[1] ?? 0) * 3600 + Number(match[2]) * 60 + Number(match[3])
}

/** Seconds as « 5:12 », or « 1:05:00 » from an hour. */
export function formatTime(seconds: number): string {
  const h = Math.floor(seconds / 3600), m = Math.floor(seconds % 3600 / 60), s = seconds % 60
  return h ? `${h}:${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}` : `${m}:${String(s).padStart(2, '0')}`
}

export function wodDraftOf(wod: SessionWodDto): WodDraft {
  return {
    name: wod.name, format: wod.format, timeCap: wod.timeCapMinutes?.toString() ?? '',
    time: wod.scoreSeconds != null ? formatTime(wod.scoreSeconds) : '',
    rounds: wod.format === 'amrap' ? wod.scoreRounds?.toString() ?? '' : '', minutes: wod.format === 'emom' ? wod.scoreRounds?.toString() ?? '' : '',
    reps: wod.scoreReps?.toString() ?? '', load: wod.scoreLoadKg?.toString().replace('.', ',') ?? '', text: wod.scoreText ?? '', note: wod.note ?? '',
    movements: wod.movements.map(m => ({
      exerciseId: m.exerciseId, name: m.exerciseName, aliases: m.aliases, reps: m.reps ?? '',
      loadKg: m.loadKg?.toString().replace('.', ',') ?? '', scaled: m.scaled,
    })),
  }
}

function number(text: string, label: string, max: number, whole: boolean): number | null | string {
  const value = text.trim().replace(',', '.')
  if (value === '') return null
  const n = Number(value)
  if (Number.isNaN(n) || n < 0 || n > max || (whole && !Number.isInteger(n))) return `${label} : ${whole ? 'un nombre entier' : 'un nombre'} de 0 à ${max}.`
  return n
}

/** The request for the API, or the message to show. Only the score fields of the format are sent. */
export function wodRequest(draft: WodDraft): SessionWodRequest | string {
  const name = draft.name.trim()
  if (!name) return 'Donne un nom au WOD (« Fran », « WOD du jour »…).'
  if (name.length > 60) return 'Nom du WOD : 60 caractères au plus.'
  const fields = formatInfo(draft.format).fields
  const cap = number(draft.timeCap, 'Time cap', 240, true)
  if (typeof cap === 'string') return cap
  if (cap === 0) return 'Time cap : 1 à 240 minutes.'
  let seconds: number | null = null
  if (fields.includes('time') && draft.time.trim()) {
    seconds = parseTime(draft.time)
    if (seconds === null || seconds < 1) return 'Temps : minutes:secondes, par exemple 5:12.'
  }
  const rounds = fields.includes('rounds') ? number(draft.rounds, 'Tours', 1000, true) : fields.includes('minutes') ? number(draft.minutes, 'Minutes', 1000, true) : null
  const reps = fields.includes('reps') ? number(draft.reps, 'Répétitions', 10000, true) : null
  const load = fields.includes('load') ? number(draft.load, 'Charge', 1000, false) : null
  for (const value of [rounds, reps, load]) if (typeof value === 'string') return value
  const movements = draft.movements.map(m => ({ exerciseId: m.exerciseId, reps: m.reps.trim() || null, loadKg: number(m.loadKg, 'Charge', 1000, false), scaled: m.scaled }))
  for (const m of movements) if (typeof m.loadKg === 'string') return m.loadKg
  if (draft.movements.some(m => m.reps.trim().length > 40)) return 'Répétitions d’un mouvement : 40 caractères au plus.'
  return {
    name, format: draft.format, timeCapMinutes: cap, scoreSeconds: seconds, scoreRounds: rounds as number | null, scoreReps: reps as number | null,
    scoreLoadKg: load as number | null, scoreText: fields.includes('text') ? draft.text.trim() || null : null, note: draft.note.trim() || null,
    movements: movements as SessionWodRequest['movements'],
  }
}

/** How the comparison with the last WOD of the same name reads, or null when there is none. */
export function comparisonText(comparison: WodComparisonDto | null, dayLabel: (iso: string) => string): string | null {
  if (!comparison) return null
  const last = `${dayLabel(comparison.date)}${comparison.scoreLabel ? ` (${comparison.scoreLabel}, ${comparison.rx ? 'Rx' : 'scaled'})` : ''}`
  if (!comparison.comparable || !comparison.trend) return `Dernière fois : ${last}. Pas comparable : format, Rx ou scaled différent, ou score manquant.`
  const word = comparison.trend === 'better' ? 'Mieux' : comparison.trend === 'worse' ? 'Moins bien' : 'Pareil'
  return `${word} que le ${last}.`
}

/** « 21-15-9 · 43 kg · scaled »; a missing value is left out. */
export function movementText(m: { reps: string | null, loadKg: number | null, scaled: boolean }): string {
  return [m.reps, m.loadKg != null ? `${decimal(m.loadKg, Number.isInteger(m.loadKg) ? 0 : 1)} kg` : null, m.scaled ? 'scaled' : null].filter(Boolean).join(' · ')
}
