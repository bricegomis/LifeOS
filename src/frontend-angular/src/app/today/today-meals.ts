import { hourLabel } from './today-items.ts'

/** A meal of the Semainier (ADR 0035), as `/planning/meals` returns it; the home pages keep only these fields. */
export interface TodayMeal {
  id: string
  date: string
  moment: 'breakfast' | 'lunch' | 'dinner'
  start: string
  end: string
  place: 'home' | 'work' | 'away'
  nothing: boolean
  nothingNote: string | null
  elements: { kind: string, label: string | null, text: string | null, quantity?: number | null, unit?: string | null }[]
  state: string
  /** « Pas pris »; absent from a copy kept on the device before it. */
  skipped?: boolean
}

export interface MealLine {
  id: string
  date: string
  /** « Dîner à 18 h 15 », « Déjeuner, jusqu'à 13 h 30 », « Demain, petit-déjeuner à 8 h »; with its place away from home. */
  when: string
  /** « 18 h 15 », « Demain 8 h ». */
  short: string
  /** What is eaten: the first element, then the others. */
  main: string
  rest: string
  skipped: boolean
}

export interface MealLines {
  /** The meal of now, else the next one, tomorrow's included: what to prepare. */
  next: MealLine | null
  /** The other meals of today and tomorrow, to know them, correct one or say it was not eaten. */
  others: MealLine[]
}

const MOMENTS = { breakfast: 'Petit-déjeuner', lunch: 'Déjeuner', dinner: 'Dîner' } as const
const PLACES = { home: '', work: ', au travail', away: ', à emporter' } as const

/** The elements of a meal, or « Rien à prévoir » with its note. */
export function mealParts(meal: Pick<TodayMeal, 'nothing' | 'nothingNote' | 'elements'>): string[] {
  if (meal.nothing) return [meal.nothingNote ? `Rien à prévoir : ${meal.nothingNote}` : 'Rien à prévoir']
  const parts = meal.elements.map(e => (e.label || e.text || 'À choisir') + (e.quantity && e.unit === 'pièce' ? `\u00a0×\u00a0${String(e.quantity).replace('.', ',')}` : ''))
  return parts.length ? parts : ['Rien de prévu']
}

/**
 * The meals of the home page (ADR 0021), from those of today and tomorrow; `time` is the Paris time « HH:MM ». Nothing is ticked:
 * a planned meal counts as eaten unless noted « pas pris ». Proposed meals stay on the Semainier.
 */
export function mealLines(meals: TodayMeal[], today: string, time: string): MealLines {
  const plan = meals.filter(m => m.state === 'planned' && m.date >= today)
    .sort((a, b) => (a.date + a.start).localeCompare(b.date + b.start))
  const next = plan.find(m => !m.skipped && (m.date > today || m.end.slice(0, 5) > time))
  const line = (m: TodayMeal): MealLine => {
    const start = m.start.slice(0, 5), later = m.date > today
    const [main = '', ...rest] = mealParts(m)
    const name = later ? `Demain, ${MOMENTS[m.moment].toLowerCase()}` : MOMENTS[m.moment]
    const hour = m === next && !later && start <= time ? `, jusqu’à ${hourLabel(m.end.slice(0, 5))}` : ` à ${hourLabel(start)}`
    return {
      id: m.id, date: m.date, main, rest: rest.join(' · '), skipped: !!m.skipped,
      when: name + hour + PLACES[m.place], short: later ? `Demain ${hourLabel(start)}` : hourLabel(start),
    }
  }
  return { next: next ? line(next) : null, others: plan.filter(m => m !== next).map(line) }
}
