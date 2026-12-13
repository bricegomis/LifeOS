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

/** A meal of the Semainier (ADR 0035), as `/planning/meals` returns it. */
export interface TodayMeal {
  id: string
  date: string
  moment: 'breakfast' | 'lunch' | 'dinner'
  start: string
  end: string
  place: 'home' | 'work' | 'away'
  nothing: boolean
  nothingNote: string | null
  elements: { kind: string, label: string | null, text: string | null }[]
  state: string
  eaten: boolean
}

export type TodayItemKind = 'todo' | 'task-routine' | 'sport-routine' | 'challenge' | 'supplement' | 'meal'
/** Moment of a routine (ADR 0023); none means « dans la journée ». */
export type TodayMoment = 'matin' | 'midi' | 'soir'
/** The home is grouped by moment of the day (ADR 0023): late first, then morning, noon, the rest of the day, evening. */
export type TodaySectionKey = 'late' | 'matin' | 'midi' | 'journee' | 'soir'

export interface TodayItem {
  key: string
  kind: TodayItemKind
  id: string
  title: string
  sub: string
  section: TodaySectionKey
  done: boolean
  /** Page of the element, opened by the sport routines' button. */
  link: string
  moment?: TodaySupplementMoment
  /** Challenges: today's progress (0 to 100) and the proposed amounts for one set. */
  percent?: number
  steps?: number[]
  unit?: 'reps' | 'minutes'
  /** Challenges: quantity of the day's last set, offered again by « +n ». */
  lastQuantity?: number
  /** Sport routines: a pass is started and not finished. */
  inProgress?: boolean
  /** Meals: start and end « HH:MM ». */
  start?: string
  end?: string
}

export interface TodayGroup { label: string | null, items: TodayItem[] }
export interface TodaySection { key: TodaySectionKey, label: string, icon: string, groups: TodayGroup[], count: number }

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
  return days === 1 ? 'prévu hier' : `en retard de ${days} jours`
}

function durationLabel(minutes: number | null): string {
  if (!minutes) return ''
  return minutes < 60 ? `${minutes} min` : `${Math.floor(minutes / 60)} h${minutes % 60 ? ` ${String(minutes % 60).padStart(2, '0')}` : ''}`
}

function joined(parts: string[]): string { return parts.filter(Boolean).join(' · ') }

export function taskItems(tasks: TodayTasks): TodayItem[] {
  const today = tasks.today
  const todos = tasks.todos.flatMap((todo): TodayItem[] => {
    const done = todo.state === 'done' && todo.doneOn === today
    const due = todo.state === 'open' && todo.dueOn !== null && todo.dueOn <= today
    if (!done && !due) return []
    const late = !done && todo.dueOn !== null && todo.dueOn < today
    const checked = todo.checklist.filter(item => item.done).length
    const sub = joined([
      'Tâche',
      late ? lateLabel(todo.dueOn!, today) : '',
      durationLabel(todo.durationMinutes),
      todo.checklist.length ? `checklist ${checked}/${todo.checklist.length}` : '',
      todo.projectTitle ?? '',
    ])
    return [{ key: `todo-${todo.id}`, kind: 'todo', id: todo.id, title: todo.title, sub, section: late ? 'late' : 'journee', done, link: `/tasks/todo/${todo.id}` }]
  })
  const routines = tasks.routines.flatMap((routine): TodayItem[] => {
    const due = routine.state === 'active' && !routine.doneToday && routine.nextDueOn !== null && routine.nextDueOn <= today
    if (!routine.doneToday && !due) return []
    const late = due && routine.nextDueOn! < today
    const sub = joined([
      'Routine du foyer',
      late ? (daysBetween(routine.nextDueOn!, today) === 1 ? 'prévue hier' : `prévue le ${shortDay(routine.nextDueOn!)}`) : '',
      routine.streak > 0 ? `série ${routine.streak}` : '',
    ])
    return [{ key: `task-routine-${routine.id}`, kind: 'task-routine', id: routine.id, title: routine.title, sub, section: late ? 'late' : routine.moment ?? 'journee', done: routine.doneToday, link: `/tasks/routine/${routine.id}` }]
  })
  return [...todos, ...routines]
}

export function sportRoutineItems(reports: TodaySportRoutine[]): TodayItem[] {
  return reports.flatMap((report): TodayItem[] => {
    if (!report.plannedToday && !report.completedToday) return []
    const open = report.todaySessions.find(session => !session.finished)
    const exercises = report.routine.lines.length
    const sub = report.completedToday
      ? joined(['Routine sportive', report.streak > 0 ? `série ${report.streak} j` : ''])
      : open
        ? `Passage en cours · ${open.exercisesDone}/${open.exercisesTotal} exercices`
        : joined([`${exercises} exercice${exercises > 1 ? 's' : ''}`, report.streak > 0 ? `série ${report.streak} j` : ''])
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
  return reports.filter(report => report.challenge.isActive).map((report): TodayItem => {
    const { unit } = report.challenge
    const total = unit === 'reps' ? `${report.todayTotal} / ${report.todayTarget} rép.` : `${report.todayTotal} / ${report.todayTarget} min`
    return {
      key: `challenge-${report.challenge.id}`, kind: 'challenge', id: report.challenge.id, title: report.challenge.name,
      sub: joined([`${total} aujourd’hui`, report.streak > 0 ? `série ${report.streak} j` : '']),
      section: 'journee', done: report.reachedToday, link: '/sports',
      percent: Math.min(100, Math.round(report.todayTotal * 100 / Math.max(1, report.todayTarget))),
      steps: challengeSteps(unit, report.todayTarget), unit,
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
    key: `supplement-${s.id}`, kind: 'supplement', id: s.id, title: s.name, sub: `Complément · ${doseText(s.dose, s.unit)}`,
    section: s.moment === 'choix' ? 'journee' : s.moment, done: s.takenToday, link: `/health/supplement/${s.id}`, moment: s.moment,
  }))
}

const MEAL_MOMENTS = { breakfast: ['Petit-déjeuner', 'matin'], lunch: ['Déjeuner', 'midi'], dinner: ['Dîner', 'soir'] } as const
const MEAL_PLACES = { home: 'Maison', work: 'Travail', away: 'À emporter' } as const

/** « 12 h 30 », « 19 h ». */
export function hourLabel(time: string): string {
  const [h, m] = time.split(':')
  return `${Number(h)} h${m && m !== '00' ? ` ${m}` : ''}`
}

/** Title of a meal: its elements, or « Rien à prévoir » with its note. */
export function mealTitle(meal: Pick<TodayMeal, 'nothing' | 'nothingNote' | 'elements'>): string {
  if (meal.nothing) return meal.nothingNote ? `Rien à prévoir : ${meal.nothingNote}` : 'Rien à prévoir'
  return meal.elements.map(e => e.label || e.text || 'À choisir').join(', ') || 'Rien de prévu'
}

/** Today's meals of the plan (ADR 0035), each in its moment, ticked when eaten; proposed meals stay on the Semainier. */
export function mealItems(meals: TodayMeal[], today: string): TodayItem[] {
  return meals.filter(m => m.state === 'planned' && m.date === today).sort((a, b) => a.start.localeCompare(b.start)).map((m): TodayItem => {
    const [label, section] = MEAL_MOMENTS[m.moment]
    const start = m.start.slice(0, 5), end = m.end.slice(0, 5)
    return {
      key: `meal-${m.id}`, kind: 'meal', id: m.id, title: mealTitle(m), sub: joined([label, hourLabel(start), MEAL_PLACES[m.place]]),
      section, done: m.eaten, link: '/planning', start, end,
    }
  })
}

const SECTIONS: { key: TodaySectionKey, label: string, icon: string }[] = [
  { key: 'late', label: 'En retard', icon: 'schedule' },
  { key: 'matin', label: 'Matin', icon: 'wb_twilight' },
  { key: 'midi', label: 'Midi', icon: 'lunch_dining' },
  { key: 'journee', label: 'Dans la journée', icon: 'light_mode' },
  { key: 'soir', label: 'Soir', icon: 'bedtime' },
]

/** Open items by moment of the day, in the page's order (ADR 0023); empty moments are left out. */
export function openSections(items: TodayItem[]): TodaySection[] {
  const open = items.filter(item => !item.done)
  return SECTIONS.flatMap((section): TodaySection[] => {
    const list = open.filter(item => item.section === section.key)
    return list.length ? [{ ...section, groups: [{ label: null, items: list }], count: list.length }] : []
  })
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
  const text = !items.length ? 'rien de prévu' : !open ? 'tout est fait' : `${open} à faire, ${done} fait${done > 1 ? 's' : ''}`
  return { open, done, percent: items.length ? Math.round(done * 100 / items.length) : 0, text }
}
