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

export interface MealLine { id: string, date: string, title: string, when: string, sub: string, /** Being eaten now. */ now: boolean, skipped: boolean }

export interface MealLines {
  /** The meal of now, else the next one, tomorrow's included: what to prepare. */
  next: MealLine | null
  /** The one after it. */
  then: MealLine | null
  /** The other meals of today, to correct one or say it was not eaten. */
  others: MealLine[]
}

const MOMENTS = { breakfast: 'Petit-déjeuner', lunch: 'Déjeuner', dinner: 'Dîner' } as const
const PLACES = { home: 'Maison', work: 'Travail', away: 'À emporter' } as const

/** Title of a meal: its elements, or « Rien à prévoir » with its note. */
export function mealTitle(meal: Pick<TodayMeal, 'nothing' | 'nothingNote' | 'elements'>): string {
  if (meal.nothing) return meal.nothingNote ? `Rien à prévoir : ${meal.nothingNote}` : 'Rien à prévoir'
  return meal.elements.map(e => (e.label || e.text || 'À choisir') + (e.quantity && e.unit === 'pièce' ? `\u00a0×\u00a0${String(e.quantity).replace('.', ',')}` : '')).join(', ') || 'Rien de prévu'
}

/**
 * The meals of the home pages (ADR 0021), from those of today and tomorrow; `time` is the Paris time « HH:MM ». Nothing is ticked:
 * a planned meal counts as eaten unless noted « pas pris ». Proposed meals stay on the Semainier.
 */
export function mealLines(meals: TodayMeal[], today: string, time: string): MealLines {
  const plan = meals.filter(m => m.state === 'planned' && m.date >= today)
    .sort((a, b) => (a.date + a.start).localeCompare(b.date + b.start))
  const [next, then] = plan.filter(m => !m.skipped && (m.date > today || m.end.slice(0, 5) > time))
  const line = (m: TodayMeal): MealLine => {
    const start = m.start.slice(0, 5), end = m.end.slice(0, 5)
    const now = m === next && m.date === today && start <= time
    return {
      id: m.id, date: m.date, title: mealTitle(m), now, skipped: !!m.skipped, sub: `${MOMENTS[m.moment]} · ${PLACES[m.place]}`,
      when: now ? `Maintenant, jusqu’à ${hourLabel(end)}` : `${m.date > today ? 'demain à' : 'à'} ${hourLabel(start)}`,
    }
  }
  return {
    next: next ? line(next) : null,
    then: then ? line(then) : null,
    others: plan.filter(m => m.date === today && m !== next && m !== then).map(line),
  }
}
