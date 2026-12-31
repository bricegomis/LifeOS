import type { DishUseDto, ElementKind, FoodChoice, MealDishDto, MealElementDto, MealElementInput, MealMoment, MealPlace, MealProfile, PlannedMealDto, PlannedMealRequest, RecipeChoice } from './planning.models'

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
  { id: 'dish', label: 'Plat', icon: 'skillet' },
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

/** Top of a block, in pixels from the first hour drawn, with <paramref name="hour"/> pixels per hour. */
export function topOf(minutes: number, hour: number, from = DAY_START): number { return (minutes - from) / 60 * hour }

export type DragMode = 'move' | 'top' | 'bottom'

export interface DragResult { dayShift: number, start: number, duration: number }

/**
 * Where a dragged block lands: moved by whole days (dx in columns) and onto quarter hours (dy in pixels), kept between 6:00
 * and 21:00 — or the hours drawn, for a task (ADR 0050); the top edge changes the start and keeps the end, the bottom edge
 * changes the end. A time to the minute stays as it is until the block moves by a quarter hour.
 */
export function dragTarget(start: number, duration: number, mode: DragMode, columns: number, dy: number, hour: number,
  dayIndex: number, dayCount: number, from = DAY_START, to = DAY_END): DragResult {
  const minutes = dy / hour * 60
  const still = Math.round(minutes / STEP) === 0
  const moved = (at: number) => still ? at : Math.round((at + minutes) / STEP) * STEP
  if (mode !== 'move' && still) return { dayShift: 0, start, duration }
  if (mode === 'top') {
    const next = Math.max(from, Math.min(start + duration - MIN_DURATION, moved(start)))
    return { dayShift: 0, start: next, duration: start + duration - next }
  }
  if (mode === 'bottom') {
    const end = Math.max(start + MIN_DURATION, Math.min(to, moved(start + duration)))
    return { dayShift: 0, start, duration: end - start }
  }
  const dayShift = Math.max(-dayIndex, Math.min(dayCount - 1 - dayIndex, columns))
  return { dayShift, start: Math.max(from, Math.min(to - duration, moved(start))), duration }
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

export interface WeekListRow { moment: (typeof MOMENTS)[number], meal: PlannedMealDto | null }

/** The week as a list (« Repas »): each day, its three moments, the meal shown in each. */
export function weekList(monday: string, meals: PlannedMealDto[]): { day: CalendarDay, rows: WeekListRow[] }[] {
  const shown = shownMeals(meals)
  return daysFrom(monday, 7).map(day => ({ day,
    rows: MOMENTS.map(moment => ({ moment, meal: shown.find(m => m.date === day.date && m.moment === moment.id) ?? null })) }))
}

// Texts

export function roleLabel(role: string | null): string { return ROLES.find(r => r.id === role)?.label ?? '' }

/** Names only (ADR 0049): « Lasagnes », and the count of a food in pieces, « Clémentine × 3 ». */
export function elementLabel(element: Pick<MealElementDto, 'kind' | 'label' | 'role' | 'text'> & Partial<Pick<MealElementDto, 'quantity' | 'unit'>>): string {
  if (element.kind !== 'choose') return counted(element.label || 'Sans nom', element.quantity, element.unit)
  const role = roleLabel(element.role)
  return 'À choisir' + (role ? ' : ' + role.toLowerCase() : '') + (element.text ? ` (${element.text})` : '')
}

/** « Clémentine × 3 », unbreakable; any other unit stays in the meal window. */
export function counted(name: string, quantity?: number | null, unit?: string | null): string {
  return quantity && unit === 'pièce' ? `${name}\u00a0×\u00a0${amountText(quantity)}` : name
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
    meta: [meal.skipped ? 'Pas pris' : '', place.label, peopleLabel(meal.profileIds, profiles), meal.note ?? ''].filter(Boolean).join(' · '),
    ready: ready.join(', '),
    icon: place.icon,
  }
}

/**
 * Lines left on a phone block, <paramref name="height"/> pixels tall, for what follows its time and a title of
 * two lines: the place, the people and the note of a meal, the state and the note of a session; always at least one.
 */
export function metaLines(height: number, ready: boolean): number {
  return Math.max(1, Math.floor((height - 74 - (ready ? 18 : 0)) / 16))
}

// The meal window

export interface IngredientDraft { foodId: string | null, name: string, quantity: string, unit: string }

/** The dish of an element, for the whole dish; `id` once it is planned, `changed` when its name or ingredients were edited here. */
export interface DishDraft { id: string | null, recipeId: string | null, name: string, ingredients: IngredientDraft[], changed: boolean }

export interface ElementDraft {
  kind: ElementKind
  dish: DishDraft | null
  /** The part of the dish eaten at this meal; null while nobody said it. */
  share: number | null
  foodId: string | null
  /** The food's name. */
  name: string
  /** The free text or the hint of « À choisir ». */
  text: string
  role: string
  ready: boolean
  readyNote: string
  /** The food eaten by all present, as typed, in `unit`. */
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
  return { kind, dish: null, share: null, foodId: null, name: '', text: '', role: '', ready: false, readyNote: '', quantity: '', unit: 'g', estimatedCost: null, estimateNote: null }
}

export function mealDraft(meal: PlannedMealDto | null, date: string, moment: MealMoment, mainProfile: string | null, at?: number): MealDraft {
  if (!meal) {
    const start = at ?? MOMENTS.find(m => m.id === moment)!.start
    return { date, start: fieldTime(start), end: fieldTime(Math.min(DAY_END, start + DEFAULT_DURATION)), place: 'home', profileIds: mainProfile ? [mainProfile] : [],
      nothing: false, nothingNote: '', note: '', elements: [] }
  }
  return {
    date: meal.date, start: meal.start.slice(0, 5), end: meal.end.slice(0, 5), place: meal.place, profileIds: [...meal.profileIds],
    nothing: meal.nothing, nothingNote: meal.nothingNote ?? '', note: meal.note ?? '',
    elements: meal.elements.map(e => ({ kind: e.kind, dish: e.dish ? dishDraft(e.dish) : null, share: e.share, foodId: e.foodId, name: e.kind === 'food' ? e.label ?? '' : '',
      text: e.kind === 'text' ? e.label ?? '' : e.text ?? '', role: e.role ?? '', ready: e.ready, readyNote: e.readyNote ?? '',
      quantity: e.quantity == null ? '' : amountText(e.quantity), unit: e.unit ?? 'g', estimatedCost: e.estimatedCost ?? null, estimateNote: e.estimateNote ?? null })),
  }
}

/** 1.5 → « 1,5 » */
export function amountText(value: number): string { return String(value).replace('.', ',') }

/** « 1,5 » → 1.5, "" → null, anything not a positive number → NaN. */
export function quantityOf(text: string): number | null {
  const clean = text.trim().replace(',', '.')
  if (!clean) return null
  return /^\d+(\.\d+)?$/.test(clean) && Number(clean) > 0 ? Number(clean) : Number.NaN
}

/** What an element says of its price: the quantity of a food, and Claude's estimate. */
export function measureOf(e: ElementDraft): Pick<MealElementInput, 'quantity' | 'unit' | 'estimatedCost' | 'estimateNote'> {
  const quantity = e.kind === 'food' ? quantityOf(e.quantity) : null
  const valid = quantity !== null && !Number.isNaN(quantity) ? quantity : null
  return { quantity: valid, unit: valid !== null ? e.unit : null, estimatedCost: e.estimatedCost, estimateNote: e.estimateNote }
}

// Dishes (ADR 0049)

/** A dish already planned, as the window edits it. */
export function dishDraft(dish: MealDishDto): DishDraft {
  return { id: dish.id, recipeId: dish.recipeId, name: dish.name, changed: false,
    ingredients: dish.ingredients.map(i => ({ foodId: i.foodId, name: i.name, quantity: amountText(i.quantity), unit: i.unit })) }
}

/** A new dish: a copy of the recipe's ingredients. */
export function dishOfRecipe(recipe: RecipeChoice, foods: FoodChoice[]): DishDraft {
  return { id: null, recipeId: recipe.id, name: recipe.name, changed: false,
    ingredients: recipe.ingredients.map(i => ({ foodId: i.foodId, name: foods.find(f => f.id === i.foodId)?.name ?? 'Aliment', quantity: amountText(i.quantity), unit: i.unit })) }
}

/** Halves or doubles the whole dish, to the hundredth; a quantity not typed yet stays as it is. */
export function scaleDish(dish: DishDraft, factor: number): void {
  for (const i of dish.ingredients) {
    const quantity = quantityOf(i.quantity)
    if (quantity) i.quantity = amountText(Math.max(0.01, Math.round(quantity * factor * 100) / 100))
  }
  dish.changed = true
}

export const SHARES: { value: number, label: string, name: string }[] = [
  { value: 0.25, label: '¼', name: 'Un quart du plat' },
  { value: 0.5, label: '½', name: 'La moitié du plat' },
  { value: 0.75, label: '¾', name: 'Les trois quarts du plat' },
  { value: 1, label: 'Tout', name: 'Tout le plat' },
]

export function shareLabel(share: number | null): string {
  if (share === null) return 'Part à préciser'
  return SHARES.find(s => s.value === share)?.name ?? `${Math.round(share * 100)} % du plat`
}

const lower = (text: string) => text.charAt(0).toLowerCase() + text.slice(1)
const WHEN: Record<MealMoment, string> = { breakfast: 'matin', lunch: 'midi', dinner: 'soir' }
const RANK: Record<MealMoment, number> = { breakfast: 0, lunch: 1, dinner: 2 }
type Slot = Pick<DishUseDto, 'date' | 'moment'>

/** « samedi soir », or « samedi 19 déc., soir » when the day is a week away or more. */
export function slotLabel(slot: Slot, near: string): string {
  const day = calendarDay(slot.date)
  const days = Math.abs(dateOf(slot.date).getTime() - dateOf(near).getTime()) / 86_400_000
  return days < 7 ? `${day.dow} ${WHEN[slot.moment]}` : `${day.label}, ${WHEN[slot.moment]}`
}

const compareSlots = (a: Slot, b: Slot) => a.date.localeCompare(b.date) || RANK[a.moment] - RANK[b.moment]

/** When the dish was cooked, if an earlier meal eats it: « samedi soir », else empty. */
export function cookedOn(uses: DishUseDto[], meal: Slot): string {
  const first = [...uses].sort(compareSlots)[0]
  return first && compareSlots(first, meal) < 0 ? slotLabel(first, meal.date) : ''
}

/** « Aussi prévu dimanche soir (la moitié). Il reste un quart du plat à prévoir. » */
export function dishStatus(share: number | null, uses: DishUseDto[], meal: Slot): string {
  const others = [...uses].sort(compareSlots).map(u => `${slotLabel(u, meal.date)}${u.share === null ? '' : ` (${lower(shareLabel(u.share)).replace(' du plat', '')})`}`)
  const also = others.length ? `Aussi prévu ${others.join(', ')}. ` : ''
  if (share === null || uses.some(u => u.share === null)) return `${also}${share === null ? 'Dis quelle part est mangée à ce repas.' : 'La part d’un autre repas n’est pas précisée.'}`
  const left = Math.round((1 - share - uses.reduce((sum, u) => sum + u.share!, 0)) * 100) / 100
  if (left > 0.01) return `${also}Il reste ${lower(shareLabel(left))} à prévoir.`
  return also + (left < -0.01 ? 'Les repas prévus dépassent le plat : cuisine-en plus ou réduis une part.' : 'Le plat est entièrement réparti.')
}

export interface PlannedDish { dish: MealDishDto, uses: DishUseDto[], left: number }

/** The dishes of the meals around that still have something left, for another meal; `meals` leaves out the meal being edited. */
export function dishesLeft(meals: PlannedMealDto[]): PlannedDish[] {
  const found = new Map<string, PlannedDish>()
  for (const meal of shownMeals(meals)) for (const e of meal.elements) {
    if (!e.dish) continue
    const entry = found.get(e.dish.id) ?? { dish: e.dish, uses: [], left: 1 }
    entry.uses.push({ dishId: e.dish.id, mealId: meal.id, date: meal.date, moment: meal.moment, share: e.share })
    entry.left = Math.round((entry.left - (e.share ?? 0)) * 100) / 100
    found.set(e.dish.id, entry)
  }
  return [...found.values()].filter(d => d.left > 0.01 && d.uses.every(u => u.share !== null))
}

/** An element as the API takes it. A planned dish goes with its ingredients only when they were changed here. */
export function elementInput(e: ElementDraft): MealElementInput {
  const input: MealElementInput = { kind: e.kind, foodId: e.foodId, text: e.text.trim() || null, role: e.role || null,
    ready: e.ready, readyNote: e.ready ? e.readyNote.trim() || null : null, ...measureOf(e) }
  if (!e.dish) return input
  const { id, recipeId, name, changed, ingredients } = e.dish
  Object.assign(input, { share: e.share }, id ? { dishId: id } : { recipeId })
  if (changed || (!id && !recipeId)) Object.assign(input, { name: name.trim(),
    ingredients: ingredients.map(i => ({ foodId: i.foodId, name: i.name, quantity: quantityOf(i.quantity) || 0, unit: i.unit })) })
  return input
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
      if (e.dish && !e.dish.name.trim()) return 'Donne un nom au plat.'
      if (e.dish?.ingredients.some(i => !quantityOf(i.quantity))) return `Donne la quantité de chaque ingrédient de « ${e.dish.name} ».`
      if (e.kind === 'food' && !e.foodId) return 'Choisis l’aliment dans la bibliothèque.'
      if (e.kind === 'text' && !e.text.trim()) return 'Écris l’élément en texte libre.'
      if (e.kind === 'choose' && !e.role) return '« À choisir » demande un rôle (protéine, féculent, légume…).'
      if (e.kind === 'food' && Number.isNaN(quantityOf(e.quantity))) return 'Quantité : un nombre positif, ou rien.'
      elements.push(elementInput(e))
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
