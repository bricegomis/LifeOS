/**
 * What is left to do today, read from the published Tasks, Sport and Health endpoints
 * (roadmap « Accueil Aujourd'hui », ADR 0021). The shapes below keep only the fields this page
 * reads; the modules own the full contracts.
 */

export interface TodayTodo {
  id: string
  title: string
  dueOn: string | null
  durationMinutes: number | null
  state: 'open' | 'done' | 'abandoned'
  doneOn: string | null
  isLate: boolean
  checklist: { done: boolean }[]
  projectTitle: string | null
  /** Optional time on the due day (ADR 0034), « HH:MM:SS ». */
  dueAt?: string | null
}

export interface TodayTaskRoutine {
  id: string
  title: string
  state: string
  nextDueOn: string | null
  isLate: boolean
  streak: number
  doneToday: boolean
  moment?: TodayMoment | null
  at?: string | null
  durationMinutes?: number | null
}

export interface TodayTasks { today: string, todos: TodayTodo[], routines: TodayTaskRoutine[] }

export interface TodaySportRoutine {
  routine: { id: string, name: string, lines: unknown[], moment?: TodayMoment | null }
  plannedToday: boolean
  completedToday: boolean
  streak: number
  todaySessions: { finished: boolean, exercisesDone: number, exercisesTotal: number }[]
}

export interface TodayChallenge {
  challenge: { id: string, name: string, unit: 'reps' | 'minutes', isActive: boolean }
  todayTotal: number
  todayTarget: number
  reachedToday: boolean
  streak: number
  todayEntries: { id: string, quantity: number, loggedAt: string }[]
  /** Paused challenges and weekly levels (ADR 0045); absent from a copy kept on the device before them. */
  pausedSince?: string | null
  week?: { total: number, target: number } | null
}

export type TodaySupplementMoment = 'matin' | 'midi' | 'soir' | 'choix'

export interface TodaySupplement {
  id: string
  name: string
  dose: number
  unit: string
  moment: TodaySupplementMoment
  isStopped: boolean
  status: { active: boolean }
  takenToday: boolean
}

/** A sport session of the Semainier (ADR 0036), as `/planning/sessions` returns it. */
export interface TodaySession {
  id: string
  date: string
  start: string
  end: string
  durationMinutes: number
  sport: string
  sportLabel: string
  templateName: string | null
  routineName: string | null
  distanceKm: number | null
  state: string
  doneBy: string | null
  doneSession: { id: string, sport: string, sportLabel: string, durationMinutes: number, distanceKm: number | null, source: string } | null
}

/** A done sport session of the day, as `/sport/sessions` returns it: those done without having been planned show too. */
export interface TodayDoneSession { id: string, sport: string, sportLabel: string, durationMinutes: number }

/** Days read back for the sessions left « à valider », as far as « À traiter » looks (ADR 0034). */
export const VALIDATE_DAYS = 28

export type TodayItemKind = 'todo' | 'task-routine' | 'sport-routine' | 'challenge' | 'supplement' | 'session'
/** Moment of a routine (ADR 0023); none means « dans la journée ». */
export type TodayMoment = 'matin' | 'midi' | 'soir'
/** Moment of the day, in its order. */
export type DayMoment = 'matin' | 'midi' | 'journee' | 'soir'
/** What an open item is: a sport session to validate (ADR 0036), something late, or something of today, in its moment. */
export type TodaySectionKey = 'validate' | 'late' | DayMoment

export interface TodayItem {
  key: string
  kind: TodayItemKind
  id: string
  title: string
  /** One short useful detail; the card already says what kind of thing it is. */
  sub: string
  section: TodaySectionKey
  done: boolean
  /** Page of the element, opened by the sport routines' button. */
  link: string
  moment?: TodaySupplementMoment
  /** Challenges: today's progress (0 to 100) and the proposed amounts for one set. */
  percent?: number
  steps?: number[]
  total?: number
  target?: number
  unit?: 'reps' | 'minutes'
  /** Challenges: quantity of the day's last set, offered again by « +n ». */
  lastQuantity?: number
  /** Sport routines: a pass is started and not finished. */
  inProgress?: boolean
  /** Start « HH:MM » of a session, time of a todo or a routine. */
  start?: string
  /** Sessions to validate: « de mardi », « du 2 déc. ». */
  day?: string
  /** What « Fait aujourd'hui » says instead of the title: « Course, 32 min ». */
  doneTitle?: string
  /** Sessions: marked « Faite » by hand, so it can be undone; the done session « Faite » created, removed with it. */
  byHand?: boolean
  createdSessionId?: string
}

const DAY_MS = 86_400_000
const MONTHS = ['janv.', 'févr.', 'mars', 'avr.', 'mai', 'juin', 'juil.', 'août', 'sept.', 'oct.', 'nov.', 'déc.']

function daysBetween(from: string, to: string): number {
  return Math.round((Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / DAY_MS)
}

function shortDay(iso: string): string {
  const date = new Date(`${iso}T00:00:00Z`)
  return `${date.getUTCDate()} ${MONTHS[date.getUTCMonth()]}`
}

function lateLabel(dueOn: string, today: string): string {
  const days = daysBetween(dueOn, today)
  return days === 1 ? 'Prévu hier' : `En retard de ${days} jours`
}

function durationLabel(minutes: number | null): string {
  if (!minutes) return ''
  return minutes < 60 ? `${minutes} min` : `${Math.floor(minutes / 60)} h${minutes % 60 ? ` ${String(minutes % 60).padStart(2, '0')}` : ''}`
}

function joined(parts: string[]): string { return parts.filter(Boolean).join(' · ') }

const MOMENT_LABELS: Record<TodayMoment, string> = { matin: 'Ce matin', midi: 'Ce midi', soir: 'Ce soir' }

/** « À 20 h », « Ce soir à 20 h » or « Ce soir ». */
function momentText(moment: TodayMoment | null | undefined, at: string | null | undefined): string {
  const hour = at ? hourLabel(at) : ''
  if (!moment) return hour && `À ${hour}`
  return hour ? `${MOMENT_LABELS[moment]} à ${hour}` : MOMENT_LABELS[moment]
}

export function taskItems(tasks: TodayTasks): TodayItem[] {
  const today = tasks.today
  const todos = tasks.todos.flatMap((todo): TodayItem[] => {
    const done = todo.state === 'done' && todo.doneOn === today
    const due = todo.state === 'open' && todo.dueOn !== null && todo.dueOn <= today
    if (!done && !due) return []
    const late = !done && todo.dueOn !== null && todo.dueOn < today
    const steps = todo.checklist.length
    const checked = todo.checklist.filter(item => item.done).length
    const sub = (late ? lateLabel(todo.dueOn!, today) : momentText(null, todo.dueAt))
      || (steps ? `${checked} étape${checked > 1 ? 's' : ''} sur ${steps}` : '') || durationLabel(todo.durationMinutes) || (todo.projectTitle ?? '')
    const at = todo.dueAt?.slice(0, 5)
    return [{ key: `todo-${todo.id}`, kind: 'todo', id: todo.id, title: todo.title, sub, start: at, section: late ? 'late' : at ? momentAt(at) : 'journee', done, link: `/tasks/todo/${todo.id}` }]
  })
  const routines = tasks.routines.flatMap((routine): TodayItem[] => {
    const due = routine.state === 'active' && !routine.doneToday && routine.nextDueOn !== null && routine.nextDueOn <= today
    if (!routine.doneToday && !due) return []
    const late = due && routine.nextDueOn! < today
    const sub = (late ? (daysBetween(routine.nextDueOn!, today) === 1 ? 'Prévue hier' : `Prévue le ${shortDay(routine.nextDueOn!)}`) : momentText(routine.moment, routine.at))
      || durationLabel(routine.durationMinutes ?? null) || (routine.streak > 1 ? `${routine.streak} fois de suite` : '')
    const at = routine.at?.slice(0, 5)
    const section = late ? 'late' : routine.moment ?? (at ? momentAt(at) : 'journee')
    return [{ key: `task-routine-${routine.id}`, kind: 'task-routine', id: routine.id, title: routine.title, sub, start: at, section, done: routine.doneToday, link: `/tasks/routine/${routine.id}` }]
  })
  return [...todos, ...routines]
}

export function sportRoutineItems(reports: TodaySportRoutine[]): TodayItem[] {
  return reports.flatMap((report): TodayItem[] => {
    if (!report.plannedToday && !report.completedToday) return []
    const open = report.todaySessions.find(session => !session.finished)
    const exercises = report.routine.lines.length
    const sub = open
      ? `${open.exercisesDone} exercice${open.exercisesDone > 1 ? 's' : ''} sur ${open.exercisesTotal}`
      : joined([`${exercises} exercice${exercises > 1 ? 's' : ''}`, momentText(report.routine.moment, null).toLowerCase()])
    return [{
      key: `sport-routine-${report.routine.id}`, kind: 'sport-routine', id: report.routine.id, title: report.routine.name, sub,
      section: report.routine.moment ?? 'journee', done: report.completedToday, link: `/sports/routine/${report.routine.id}`, inProgress: Boolean(open),
    }]
  })
}

export function challengeAmount(unit: 'reps' | 'minutes', value: number): string {
  return unit === 'reps' ? `${value} rép.` : `${value} min`
}

/** Amounts proposed for one set; the same steps as the Sport page. */
export function challengeSteps(unit: 'reps' | 'minutes', target: number): number[] {
  if (unit === 'minutes') return [5, 10, 20]
  if (target >= 50) return [10, 20, 25]
  if (target >= 20) return [5, 10]
  return [1, 5]
}

export function challengeItems(reports: TodayChallenge[]): TodayItem[] {
  return reports.filter(report => report.challenge.isActive && !report.pausedSince).map((report): TodayItem => {
    const { unit } = report.challenge
    const total = unit === 'reps' ? `${report.todayTotal} / ${report.todayTarget} rép.` : `${report.todayTotal} / ${report.todayTarget} min`
    return {
      key: `challenge-${report.challenge.id}`, kind: 'challenge', id: report.challenge.id, title: report.challenge.name,
      sub: joined([`${total} aujourd’hui`, report.week ? `semaine ${report.week.total} / ${report.week.target}` : report.streak > 0 ? `série ${report.streak} j` : '']),
      section: 'journee', done: report.reachedToday, link: '/sports',
      percent: Math.min(100, Math.round(report.todayTotal * 100 / Math.max(1, report.todayTarget))),
      steps: challengeSteps(unit, report.todayTarget), unit, total: report.todayTotal, target: report.todayTarget,
      doneTitle: `${report.challenge.name}, ${challengeAmount(unit, report.todayTotal)}`,
      lastQuantity: report.todayEntries.reduce<{ quantity: number, loggedAt: string } | null>((last, e) => !last || e.loggedAt >= last.loggedAt ? e : last, null)?.quantity,
    }
  })
}

/** Amount of the compact « +n » button: the day's last set again, else the middle proposed amount. */
export function quickSetAmount(item: Pick<TodayItem, 'lastQuantity' | 'steps'>): number {
  const steps = item.steps ?? []
  return item.lastQuantity ?? steps[Math.floor((steps.length - 1) / 2)] ?? steps[0] ?? 1
}

const UNITS: Record<string, [string, string]> = {
  gelule: ['gélule', 'gélules'], comprime: ['comprimé', 'comprimés'], goutte: ['goutte', 'gouttes'], dose: ['dose', 'doses'], g: ['g', 'g'], ml: ['ml', 'ml'],
}

function doseText(dose: number, unit: string): string {
  const [one, many] = UNITS[unit] ?? [unit, unit]
  return `${String(dose).replace('.', ',')} ${dose > 1 ? many : one}`
}

export function supplementItems(supplements: TodaySupplement[]): TodayItem[] {
  return supplements.filter(s => !s.isStopped && s.status.active).map((s): TodayItem => ({
    key: `supplement-${s.id}`, kind: 'supplement', id: s.id, title: s.name, sub: doseText(s.dose, s.unit),
    section: s.moment === 'choix' ? 'journee' : s.moment, done: s.takenToday, link: `/health/supplement/${s.id}`, moment: s.moment,
  }))
}

/** « 12 h 30 », « 19 h ». */
export function hourLabel(time: string): string {
  const [h, m] = time.split(':')
  return `${Number(h)} h${m && m !== '00' ? ` ${m}` : ''}`
}

/** Moment of the day at a Paris time « HH:MM » (ADR 0024): before 11 h matin, before 14 h midi, before 18 h the day, then soir. */
export function momentAt(time: string): DayMoment {
  if (time < '11:00') return 'matin'
  if (time < '14:00') return 'midi'
  if (time < '18:00') return 'journee'
  return 'soir'
}

const WEEKDAYS = ['dimanche', 'lundi', 'mardi', 'mercredi', 'jeudi', 'vendredi', 'samedi']

/** « d'hier », « de mardi », then « du 2 déc. » once the weekday alone would be unclear. */
function dayOf(iso: string, today: string): string {
  const days = daysBetween(iso, today)
  if (days === 1) return 'd’hier'
  return days < 7 ? `de ${WEEKDAYS[new Date(`${iso}T00:00:00Z`).getUTCDay()]}` : `du ${shortDay(iso)}`
}

/** « 45 min », « 1 h 30 » and « 8 km »: what a session is. */
function sessionSize(minutes: number, km: number | null): string {
  return joined([durationLabel(minutes), km ? `${String(km).replace('.', ',')} km` : ''])
}

/**
 * The Semainier's sport sessions on the home page (ADR 0036): those whose day passed with nothing to validate them come first,
 * as « à valider » ; today's planned ones sit in their moment and fold into « Fait aujourd'hui » once done (by Garmin, a routine pass
 * or by hand). Proposed, refused and « pas faite » sessions are left out.
 */
export function sessionItems(sessions: TodaySession[], today: string): TodayItem[] {
  return sessions
    .filter(s => s.state === 'tovalidate' ? s.date < today : s.date === today && (s.state === 'planned' || s.state === 'done'))
    .sort((a, b) => (a.date + a.start).localeCompare(b.date + b.start))
    .map((s): TodayItem => {
      const start = s.start.slice(0, 5)
      const done = s.state === 'done'
      const real = done && s.doneBy !== 'routine' ? s.doneSession : null
      const title = s.routineName ?? s.templateName ?? real?.sportLabel ?? s.sportLabel
      const past = s.state === 'tovalidate'
      return {
        key: `session-${s.id}`, kind: 'session', id: s.id, title, section: past ? 'validate' : momentAt(start), done, start,
        sub: past ? `${s.distanceKm ? sessionSize(0, s.distanceKm) : sessionSize(s.durationMinutes, null)} à ${hourLabel(start)}`
          : joined([`À ${hourLabel(start)}`, sessionSize(s.durationMinutes, s.distanceKm)]),
        day: past ? dayOf(s.date, today) : undefined,
        doneTitle: real ? `${title}, ${durationLabel(real.durationMinutes)}` : undefined,
        link: real ? `/sports/session/${real.id}` : '/planning', byHand: s.doneBy === 'hand',
        createdSessionId: s.doneBy === 'hand' && s.doneSession?.source === 'manual' ? s.doneSession.id : undefined,
      }
    })
}

/** The day's done sessions that no planned one already shows. */
export function freeSessionItems(done: TodayDoneSession[], planned: TodaySession[]): TodayItem[] {
  const shown = new Set(planned.map(s => s.doneSession?.id))
  return done.filter(s => !shown.has(s.id)).map((s): TodayItem => ({
    key: `sport-session-${s.id}`, kind: 'session', id: s.id, title: s.sportLabel, sub: '', section: 'journee', done: true,
    doneTitle: `${s.sportLabel}, ${durationLabel(s.durationMinutes)}`, link: `/sports/session/${s.id}`,
  }))
}

export interface SupplementGroup { label: string, items: TodayItem[] }

/** The cards of the home page (ADR 0021), each kind of thing always in the same one. */
export interface DayCards {
  validate: TodayItem[]
  late: TodayItem[]
  /** Todos and household routines of today, in the order of the day. */
  todo: TodayItem[]
  sessions: TodayItem[]
  sportRoutines: TodayItem[]
  /** Reached ones stay: their full ring, and one more set. */
  challenges: TodayItem[]
  supplements: SupplementGroup[]
}

const MOMENTS: DayMoment[] = ['matin', 'midi', 'journee', 'soir']

/** In the order of the day; inside a moment, what has a time in its order, then the rest as it came. */
function byMoment(items: TodayItem[]): TodayItem[] {
  const rank = (item: TodayItem) => MOMENTS.indexOf(item.section as DayMoment)
  return [...items].sort((a, b) => rank(a) - rank(b) || (a.start ?? '99').localeCompare(b.start ?? '99'))
}

/** `kept` are the supplements ticked since the page opened: they stay in place, so nothing moves under the finger. */
export function dayCards(items: TodayItem[], now: DayMoment, kept: ReadonlySet<string> = new Set()): DayCards {
  const open = items.filter(item => !item.done)
  const today = byMoment(open.filter(item => item.section !== 'late' && item.section !== 'validate'))
  return {
    validate: open.filter(item => item.section === 'validate'),
    late: open.filter(item => item.section === 'late'),
    todo: today.filter(item => item.kind === 'todo' || item.kind === 'task-routine'),
    sessions: today.filter(item => item.kind === 'session'),
    sportRoutines: today.filter(item => item.kind === 'sport-routine'),
    challenges: items.filter(item => item.kind === 'challenge'),
    supplements: supplementGroups(items.filter(item => item.kind === 'supplement' && (!item.done || kept.has(item.key))), now),
  }
}

/** « À prendre » holds what is due by now and what has no moment; what comes later in the day waits in its own group. */
function supplementGroups(items: TodayItem[], now: DayMoment): SupplementGroup[] {
  const later = (item: TodayItem) => item.moment !== 'choix' && MOMENTS.indexOf(item.section as DayMoment) > MOMENTS.indexOf(now)
  const group = (moment: TodayMoment): SupplementGroup => ({ label: MOMENT_LABELS[moment], items: items.filter(item => later(item) && item.moment === moment) })
  return [{ label: 'À prendre', items: items.filter(item => !later(item)) }, group('midi'), group('soir')].filter(g => g.items.length)
}

/**
 * Ticks shown before the server answers: an item ticked or unticked moves at once, then the module's
 * fresh data replaces the mark (or the mark is dropped when the request fails).
 */
export function withMarks(items: TodayItem[], marks: ReadonlyMap<string, boolean>): TodayItem[] {
  if (!marks.size) return items
  return items.map(item => marks.has(item.key) ? { ...item, done: marks.get(item.key)! } : item)
}

export function doneItems(items: TodayItem[]): TodayItem[] { return items.filter(item => item.done) }

export function daySummary(items: TodayItem[]): { open: number, done: number, percent: number, text: string } {
  const done = items.filter(item => item.done).length
  const open = items.length - done
  const text = !items.length ? 'Rien de prévu aujourd’hui' : !open ? 'Tout est fait pour aujourd’hui' : `Encore ${open} chose${open > 1 ? 's' : ''} à faire`
  return { open, done, percent: items.length ? Math.round(done * 100 / items.length) : 0, text }
}
