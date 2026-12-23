import type { ElementKind, MealElementDto, MealElementInput, MealMoment, MealPlace, MealProfile, PlannedMealDto, PlannedMealRequest } from './planning.models'

/** The calendar runs from 6:00 to 21:00 (ADR 0035); a meal moves by 15 minutes and lasts 15 minutes at least. */
export const DAY_START = 6 * 60
export const DAY_END = 21 * 60
export const STEP = 15
export const MIN_DURATION = 15
export const DEFAULT_DURATION = 60

export const MOMENTS: { id: MealMoment, label: string, start: number }[] = [
  { id: 'breakfast', label: 'Petit-déjeuner', start: 8 * 60 },
  { id: 'lunch', label: 'Midi', start: 12 * 60 + 30 },
  { id: 'dinner', label: 'Soir', start: 18 * 60 + 30 },
]

export const PLACES: { id: MealPlace, label: string, icon: string }[] = [
  { id: 'home', label: 'Maison', icon: 'home' },
  { id: 'work', label: 'Travail', icon: 'work' },
  { id: 'away', label: 'À emporter', icon: 'backpack' },
]

/** Food roles (ADR 0012), the same codes as the API. */
export const ROLES: { id: string, label: string }[] = [
  { id: 'protein', label: 'Protéine' },
  { id: 'starch', label: 'Féculent' },
  { id: 'vegetable', label: 'Légume' },
  { id: 'fat', label: 'Matière grasse' },
  { id: 'seasoning', label: 'Assaisonnement' },
  { id: 'sweet', label: 'Sucré' },
]

export const KINDS: { id: ElementKind, label: string, icon: string }[] = [
  { id: 'recipe', label: 'Recette', icon: 'menu_book' },
  { id: 'food', label: 'Aliment', icon: 'nutrition' },
  { id: 'text', label: 'Texte libre', icon: 'edit_note' },
  { id: 'choose', label: 'À choisir', icon: 'shuffle' },
]

const DOW = ['lundi', 'mardi', 'mercredi', 'jeudi', 'vendredi', 'samedi', 'dimanche']
const MONTHS = ['janv.', 'févr.', 'mars', 'avr.', 'mai', 'juin', 'juil.', 'août', 'sept.', 'oct.', 'nov.', 'déc.']

// Days and times

/** "HH:mm[:ss]" → minutes since midnight. */
export function minutesOf(time: string): number {
  const [h, m] = time.split(':')
  return Number(h) * 60 + Number(m)
}

/** Minutes → "HH:mm:ss", as the API takes it. */
export function timeOf(minutes: number): string {
  return `${String(Math.floor(minutes / 60)).padStart(2, '0')}:${String(minutes % 60).padStart(2, '0')}:00`
}

/** Minutes → "8:00", as shown. */
export function clock(minutes: number): string {
  return `${Math.floor(minutes / 60)}:${String(minutes % 60).padStart(2, '0')}`
}

/** Minutes → "08:00", the value of a time field. */
export function fieldTime(minutes: number): string { return timeOf(minutes).slice(0, 5) }

function dateOf(day: string): Date { return new Date(`${day}T12:00:00Z`) }
function dayOf(date: Date): string { return date.toISOString().slice(0, 10) }

export function addDays(day: string, days: number): string {
  const date = dateOf(day)
  date.setUTCDate(date.getUTCDate() + days)
  return dayOf(date)
}

/** Monday of the day's week; the planner's week runs from Monday to Sunday. */
export function mondayOf(day: string): string {
  return addDays(day, -((dateOf(day).getUTCDay() + 6) % 7))
}

export interface CalendarDay { date: string, dow: string, short: string, num: number, label: string }

export function calendarDay(day: string): CalendarDay {
  const date = dateOf(day)
  const dow = DOW[(date.getUTCDay() + 6) % 7]!
  return { date: day, dow, short: dow.slice(0, 3) + '.', num: date.getUTCDate(), label: `${dow} ${date.getUTCDate()} ${MONTHS[date.getUTCMonth()]}` }
}

export function daysFrom(first: string, count: number): CalendarDay[] {
  return Array.from({ length: count }, (_, i) => calendarDay(addDays(first, i)))
}

/** « Semaine du 7 au 13 déc. » */
export function weekTitle(monday: string): string {
  const first = calendarDay(monday), last = calendarDay(addDays(monday, 6))
  const month = (day: string) => MONTHS[dateOf(day).getUTCMonth()]
  return month(monday) === month(last.date)
    ? `Semaine du ${first.num} au ${last.num} ${month(monday)}`
    : `Semaine du ${first.num} ${month(monday)} au ${last.num} ${month(last.date)}`
}

/** The time decides the moment: before 10:30 breakfast, until 16:00 lunch, then dinner. */
export function momentAt(minutes: number): MealMoment {
  return minutes < 10 * 60 + 30 ? 'breakfast' : minutes < 16 * 60 ? 'lunch' : 'dinner'
}

export function momentLabel(moment: MealMoment): string { return MOMENTS.find(m => m.id === moment)!.label }

// Calendar geometry and dragging

/** Top of a block, in pixels from 6:00, with <paramref name="hour"/> pixels per hour. */
export function topOf(minutes: number, hour: number): number { return (minutes - DAY_START) / 60 * hour }

export type DragMode = 'move' | 'top' | 'bottom'

export interface DragResult { dayShift: number, start: number, duration: number }

/**
 * Where a dragged meal lands: moved by whole days (dx in columns) and 15-minute steps (dy in pixels), kept between 6:00
 * and 21:00; the top edge changes the start and keeps the end, the bottom edge changes the end.
 */
export function dragTarget(start: number, duration: number, mode: DragMode, columns: number, dy: number, hour: number,
  dayIndex: number, dayCount: number): DragResult {
  const step = Math.round(dy / hour * 60 / STEP) * STEP
  if (mode === 'top') {
    const next = Math.max(DAY_START, Math.min(start + duration - MIN_DURATION, start + step))
    return { dayShift: 0, start: next, duration: start + duration - next }
  }
  if (mode === 'bottom') {
    const end = Math.max(start + MIN_DURATION, Math.min(DAY_END, start + duration + step))
    return { dayShift: 0, start, duration: end - start }
  }
  const dayShift = Math.max(-dayIndex, Math.min(dayCount - 1 - dayIndex, columns))
  return { dayShift, start: Math.max(DAY_START, Math.min(DAY_END - duration, start + step)), duration }
}

/** What the calendar shows: the plan, a proposed meal waiting taking the place of the plan's meal of its moment. */
export function shownMeals(meals: PlannedMealDto[]): PlannedMealDto[] {
  const pending = new Set(meals.filter(m => m.state === 'pending').map(m => `${m.date}|${m.moment}`))
  return meals.filter(m => m.state === 'pending' || (m.state === 'planned' && !pending.has(`${m.date}|${m.moment}`)))
}

/** The moments of a day with nothing shown, for the « + Ajouter » blocks. */
export function freeMoments(day: string, meals: PlannedMealDto[]): (typeof MOMENTS)[number][] {
  return MOMENTS.filter(moment => !meals.some(m => m.date === day && m.moment === moment.id))
}

// Texts

export function roleLabel(role: string | null): string { return ROLES.find(r => r.id === role)?.label ?? '' }

export function elementLabel(element: Pick<MealElementDto, 'kind' | 'label' | 'role' | 'text'>): string {
  if (element.kind !== 'choose') return element.label || 'Sans nom'
  const role = roleLabel(element.role)
  return 'À choisir' + (role ? ' : ' + role.toLowerCase() : '') + (element.text ? ` (${element.text})` : '')
}

export function peopleLabel(ids: string[], profiles: MealProfile[]): string {
  return profiles.filter(p => ids.includes(p.id)).map(p => p.displayName).join(', ')
}

export interface MealSummary { title: string, meta: string, ready: string, icon: string }

export function mealSummary(meal: PlannedMealDto, profiles: MealProfile[]): MealSummary {
  if (meal.nothing) return { title: 'Rien à prévoir', meta: meal.nothingNote ?? '', ready: '', icon: 'block' }
  const place = PLACES.find(p => p.id === meal.place)!
  const ready = meal.elements.filter(e => e.ready).map(e => e.readyNote || elementLabel(e))
  return {
    title: meal.elements.map(elementLabel).join(', ') || 'Rien de prévu',
    meta: [place.label, peopleLabel(meal.profileIds, profiles), meal.note ?? ''].filter(Boolean).join(' · '),
    ready: ready.join(', '),
    icon: place.icon,
  }
}

// The meal window

export interface ElementDraft {
  kind: ElementKind
  recipeId: string | null
  foodId: string | null
  /** The library name, the free text or the hint of « À choisir ». */
  name: string
  text: string
  role: string
  ready: boolean
  readyNote: string
  /** What is eaten, as typed: of a food in `unit`, of a recipe in portions. */
  quantity: string
  unit: string
  /** Claude's estimate, kept until the element changes. */
  estimatedCost: number | null
  estimateNote: string | null
}

/** Units a food is measured in; none is converted into another. */
export const UNITS = ['g', 'ml', 'pièce']

export interface MealDraft {
  date: string
  start: string
  end: string
  place: MealPlace
  profileIds: string[]
  nothing: boolean
  nothingNote: string
  note: string
  elements: ElementDraft[]
}

export function elementDraft(kind: ElementKind): ElementDraft {
  return { kind, recipeId: null, foodId: null, name: '', text: '', role: '', ready: false, readyNote: '', quantity: '', unit: 'g', estimatedCost: null, estimateNote: null }
}

export function mealDraft(meal: PlannedMealDto | null, date: string, moment: MealMoment, mainProfile: string | null): MealDraft {
  if (!meal) {
    const start = MOMENTS.find(m => m.id === moment)!.start
    return { date, start: fieldTime(start), end: fieldTime(start + DEFAULT_DURATION), place: 'home', profileIds: mainProfile ? [mainProfile] : [],
      nothing: false, nothingNote: '', note: '', elements: [] }
  }
  return {
    date: meal.date, start: meal.start.slice(0, 5), end: meal.end.slice(0, 5), place: meal.place, profileIds: [...meal.profileIds],
    nothing: meal.nothing, nothingNote: meal.nothingNote ?? '', note: meal.note ?? '',
    elements: meal.elements.map(e => ({ kind: e.kind, recipeId: e.recipeId, foodId: e.foodId, name: e.kind === 'text' ? '' : e.label ?? '',
      text: e.kind === 'text' ? e.label ?? '' : e.text ?? '', role: e.role ?? '', ready: e.ready, readyNote: e.readyNote ?? '',
      quantity: e.quantity == null ? '' : String(e.quantity).replace('.', ','), unit: e.unit ?? 'g', estimatedCost: e.estimatedCost ?? null, estimateNote: e.estimateNote ?? null })),
  }
}

/** « 1,5 » → 1.5, "" → null, anything not a positive number → NaN. */
export function quantityOf(text: string): number | null {
  const clean = text.trim().replace(',', '.')
  if (!clean) return null
  return /^\d+(\.\d+)?$/.test(clean) && Number(clean) > 0 ? Number(clean) : Number.NaN
}

/** What an element says of its price: the quantity of a food or a recipe, and Claude's estimate. */
export function measureOf(e: ElementDraft): Pick<MealElementInput, 'quantity' | 'unit' | 'estimatedCost' | 'estimateNote'> {
  const quantity = e.kind === 'food' || e.kind === 'recipe' ? quantityOf(e.quantity) : null
  const valid = quantity !== null && !Number.isNaN(quantity) ? quantity : null
  return { quantity: valid, unit: valid !== null && e.kind === 'food' ? e.unit : null, estimatedCost: e.estimatedCost, estimateNote: e.estimateNote }
}

/** The request of a draft, or the message saying what is missing. */
export function mealRequest(draft: MealDraft): PlannedMealRequest | string {
  if (!draft.start || !draft.end) return 'Donne l’heure de début et de fin.'
  const start = minutesOf(draft.start), end = minutesOf(draft.end)
  if (start % STEP || end % STEP) return 'Les heures vont par quart d’heure (8:00, 8:15, 8:30…).'
  if (start < DAY_START || end > DAY_END) return 'Un repas se tient entre 6:00 et 21:00.'
  if (end - start < MIN_DURATION) return 'Un repas dure au moins 15 minutes.'
  const elements: MealElementInput[] = []
  if (!draft.nothing) {
    for (const e of draft.elements) {
      if (e.kind === 'recipe' && !e.recipeId) return 'Choisis la recette dans la bibliothèque.'
      if (e.kind === 'food' && !e.foodId) return 'Choisis l’aliment dans la bibliothèque.'
      if (e.kind === 'text' && !e.text.trim()) return 'Écris l’élément en texte libre.'
      if (e.kind === 'choose' && !e.role) return '« À choisir » demande un rôle (protéine, féculent, légume…).'
      if ((e.kind === 'food' || e.kind === 'recipe') && Number.isNaN(quantityOf(e.quantity))) return 'Quantité : un nombre positif, ou rien.'
      elements.push({ kind: e.kind, recipeId: e.recipeId, foodId: e.foodId, text: e.text.trim() || null, role: e.role || null,
        ready: e.ready, readyNote: e.ready ? e.readyNote.trim() || null : null, ...measureOf(e) })
    }
    if (elements.length === 0) return 'Ajoute au moins un élément, ou coche « Rien à prévoir ».'
  }
  return {
    date: draft.date, start: timeOf(start), durationMinutes: end - start, place: draft.place, profileIds: draft.profileIds,
    nothing: draft.nothing, nothingNote: draft.nothing ? draft.nothingNote.trim() || null : null, note: draft.note.trim() || null, elements,
  }
}

/** « 3 repas à valider » */
export function pendingLabel(count: number): string { return `${count} repas à valider` }
