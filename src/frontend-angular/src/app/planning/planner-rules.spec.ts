import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import type { DishUseDto, MealElementDto, PlannedMealDto } from './planning.models'
import { addDays, calendarDay, cookedOn, dishDraft, dishesLeft, dishOfRecipe, dishStatus, dragTarget, elementDraft, elementInput, elementLabel, freeMoments, mealDraft, mealRequest, mealSummary, measureOf, metaLines, momentAt, mondayOf, quantityOf,
  scaleDish, shownMeals, timeOf, weekTitle } from './planner-rules.ts'

const meal = (over: Partial<PlannedMealDto>): PlannedMealDto => ({
  id: 'm', date: '2026-12-14', moment: 'lunch', start: '12:30:00', end: '13:30:00', durationMinutes: 60, place: 'work', profileIds: ['me'],
  nothing: false, nothingNote: null, note: null, elements: [], state: 'planned', proposalId: null, refuseReason: null, skipped: false, sessionOverlaps: [], workday: null, cost: null, dishUses: [], ...over,
})

const element = (over: Partial<MealElementDto>): MealElementDto => ({
  kind: 'text', role: null, foodId: null, label: null, text: null, ready: false, readyNote: null, dish: null, share: null,
  quantity: null, unit: null, estimatedCost: null, estimateNote: null, cost: null, ...over,
})
const lasagne = { id: 'd', name: 'Lasagnes', recipeId: 'r', ingredients: [{ foodId: 'beef', name: 'Bœuf', quantity: 500, unit: 'g' }, { foodId: 'egg', name: 'Œuf', quantity: 1, unit: 'pièce' }] }

describe('planner days and times', () => {
  it('runs weeks from Monday and names them', () => {
    assert.equal(mondayOf('2026-12-13'), '2026-12-07')
    assert.equal(mondayOf('2026-12-14'), '2026-12-14')
    assert.equal(addDays('2026-12-31', 1), '2027-01-01')
    assert.equal(calendarDay('2026-12-12').label, 'samedi 12 déc.')
    assert.equal(weekTitle('2026-12-07'), 'Semaine du 7 au 13 déc.')
    assert.equal(weekTitle('2026-12-28'), 'Semaine du 28 déc. au 3 janv.')
  })

  it('decides the moment from the time', () => {
    assert.equal(momentAt(10 * 60 + 15), 'breakfast')
    assert.equal(momentAt(10 * 60 + 30), 'lunch')
    assert.equal(momentAt(16 * 60), 'dinner')
    assert.equal(timeOf(8 * 60 + 5), '08:05:00')
  })
})

describe('dragging a meal', () => {
  const hour = 72
  it('moves by quarter hours and whole days inside the calendar', () => {
    assert.deepEqual(dragTarget(750, 60, 'move', 1, 36, hour, 0, 7), { dayShift: 1, start: 780, duration: 60 })
    assert.deepEqual(dragTarget(750, 60, 'move', -3, 0, hour, 1, 7), { dayShift: -1, start: 750, duration: 60 })
    assert.deepEqual(dragTarget(1200, 60, 'move', 0, 200, hour, 0, 7), { dayShift: 0, start: 1200, duration: 60 })
  })
  it('resizes from the top or the bottom edge, 15 minutes at least', () => {
    assert.deepEqual(dragTarget(750, 60, 'top', 0, -36, hour, 0, 7), { dayShift: 0, start: 720, duration: 90 })
    assert.deepEqual(dragTarget(750, 60, 'top', 0, 200, hour, 0, 7), { dayShift: 0, start: 795, duration: 15 })
    assert.deepEqual(dragTarget(750, 60, 'bottom', 0, 54, hour, 0, 7), { dayShift: 0, start: 750, duration: 105 })
    assert.deepEqual(dragTarget(1200, 30, 'bottom', 0, 500, hour, 0, 7), { dayShift: 0, start: 1200, duration: 60 })
  })
})

describe('what the calendar shows', () => {
  it('shows a proposed meal in place of the plan’s meal of its moment, and free moments', () => {
    const planned = meal({ id: 'a' }), proposed = meal({ id: 'b', state: 'pending', proposalId: 'p' }), dinner = meal({ id: 'c', moment: 'dinner' })
    assert.deepEqual(shownMeals([planned, proposed, dinner, meal({ id: 'd', state: 'refused' })]).map(m => m.id), ['b', 'c'])
    assert.deepEqual(freeMoments('2026-12-14', [planned, dinner]).map(m => m.id), ['breakfast'])
  })
  it('sums up a meal', () => {
    const m = meal({ elements: [
      element({ kind: 'dish', label: 'Lasagnes', dish: lasagne, share: 0.5, ready: true, readyNote: 'batch du dimanche' }),
      element({ kind: 'food', foodId: 'c', label: 'Clémentine', quantity: 3, unit: 'pièce' }),
      element({ kind: 'choose', role: 'vegetable', text: 'crudités' }),
    ] })
    assert.deepEqual(mealSummary(m, [{ id: 'me', displayName: 'Moi' }]),
      { title: 'Lasagnes, Clémentine\u00a0×\u00a03, À choisir : légume (crudités)', meta: 'Travail · Moi', ready: 'batch du dimanche', icon: 'work' })
    assert.equal(mealSummary(meal({ nothing: true, nothingNote: 'au restaurant' }), []).title, 'Rien à prévoir')
    assert.equal(elementLabel({ kind: 'text', label: 'Omelette', role: null, text: null }), 'Omelette')
  })

  it('gives the note of a meal the lines left in its phone block', () => {
    assert.equal(metaLines(160, false), 5)
    assert.equal(metaLines(160, true), 4)
    assert.equal(metaLines(80, false), 1)
    assert.equal(metaLines(40, true), 1)
  })
})

describe('the meal window', () => {
  it('starts an empty moment at its default time for the main profile', () => {
    const draft = mealDraft(null, '2026-12-14', 'dinner', 'me')
    assert.deepEqual([draft.start, draft.end, draft.profileIds], ['18:30', '19:30', ['me']])
  })
  it('builds the request and says what is missing', () => {
    const draft = mealDraft(meal({ elements: [
      element({ role: 'protein', label: 'Omelette' }),
    ] }), '', 'lunch', null)
    const request = mealRequest(draft)
    assert.ok(typeof request !== 'string')
    assert.deepEqual([request.start, request.durationMinutes, request.elements[0]!.text, request.elements[0]!.role], ['12:30:00', 60, 'Omelette', 'protein'])
    assert.match(mealRequest({ ...draft, elements: [] }) as string, /au moins un élément/)
    assert.ok(typeof mealRequest({ ...draft, elements: [], nothing: true }) !== 'string')
    assert.match(mealRequest({ ...draft, end: '21:15' }) as string, /6:00 et 21:00/)
    assert.match(mealRequest({ ...draft, start: '12:10' }) as string, /quart d’heure/)
    assert.match(mealRequest({ ...draft, elements: [{ ...draft.elements[0]!, kind: 'choose', role: '' }] }) as string, /rôle/)
  })
})

describe('what an element of the meal window says of its price', () => {
  const food = { ...elementDraft('food'), foodId: 'f', name: 'Riz' }
  it('sends the quantity of a food in its unit and keeps the estimate', () => {
    assert.deepEqual(measureOf({ ...food, quantity: '1,5', unit: 'pièce' }), { quantity: 1.5, unit: 'pièce', estimatedCost: null, estimateNote: null })
    assert.deepEqual(measureOf({ ...food, kind: 'text', quantity: '80', estimatedCost: 0.35, estimateNote: '80 g' }), { quantity: null, unit: null, estimatedCost: 0.35, estimateNote: '80 g' })
  })
  it('refuses a quantity that is not a positive number', () => {
    const draft = { ...mealDraft(null, '2026-12-14', 'lunch', 'me'), elements: [{ ...food, quantity: 'deux' }] }
    assert.match(mealRequest(draft) as string, /Quantité/)
    assert.ok(typeof mealRequest({ ...draft, elements: [{ ...food, quantity: '' }] }) !== 'string')
    assert.ok(Number.isNaN(quantityOf('0')))
  })
})

describe('dishes (ADR 0049)', () => {
  const use = (over: Partial<DishUseDto>): DishUseDto => ({ dishId: 'd', mealId: 'x', date: '2026-12-13', moment: 'dinner', share: 0.5, ...over })
  const monday = { date: '2026-12-14', moment: 'lunch' as const }

  it('sends a planned dish alone, and its ingredients once they were changed', () => {
    const e = { ...elementDraft('dish'), dish: dishDraft(lasagne), share: 0.5 }
    const sent = elementInput(e)
    assert.deepEqual([sent.dishId, sent.share, sent.ingredients, sent.recipeId], ['d', 0.5, undefined, undefined])
    scaleDish(e.dish, 0.5)
    assert.deepEqual(elementInput(e).ingredients, [{ foodId: 'beef', name: 'Bœuf', quantity: 250, unit: 'g' }, { foodId: 'egg', name: 'Œuf', quantity: 0.5, unit: 'pièce' }])
  })
  it('copies a recipe into a new dish', () => {
    const dish = dishOfRecipe({ id: 'r', name: 'Dhal', ingredients: [{ foodId: 'l', quantity: 200, unit: 'g' }] }, [{ id: 'l', name: 'Lentilles', unit: 'g', archived: true }])
    assert.deepEqual(dish.ingredients, [{ foodId: 'l', name: 'Lentilles', quantity: '200', unit: 'g' }])
    const e = { ...elementDraft('dish'), dish, share: 1 }
    assert.deepEqual([elementInput(e).recipeId, elementInput(e).ingredients], ['r', undefined])
    dish.ingredients[0]!.quantity = ''
    assert.match(mealRequest({ ...mealDraft(null, '2026-12-14', 'lunch', 'me'), elements: [e] }) as string, /quantité de chaque ingrédient de « Dhal »/)
  })
  it('says when it was cooked and what is left', () => {
    assert.equal(cookedOn([use({})], monday), 'dimanche soir')
    assert.equal(cookedOn([use({ date: '2026-12-14' })], monday), '')
    assert.equal(cookedOn([use({ date: '2026-12-05' })], monday), 'samedi 5 déc., soir')
    assert.equal(dishStatus(0.25, [use({})], monday), 'Aussi prévu dimanche soir (la moitié). Il reste un quart du plat à prévoir.')
    assert.equal(dishStatus(1, [], monday), 'Le plat est entièrement réparti.')
    assert.match(dishStatus(0.75, [use({})], monday), /dépassent le plat/)
    assert.equal(dishStatus(null, [], monday), 'Dis quelle part est mangée à ce repas.')
  })
  it('offers the dishes around that still have something left', () => {
    const eats = (id: string, share: number | null, over: Partial<PlannedMealDto> = {}) => meal({ id, elements: [element({ kind: 'dish', dish: lasagne, share })], ...over })
    assert.deepEqual(dishesLeft([eats('a', 0.5), eats('b', 0.25, { moment: 'dinner' })]).map(d => [d.dish.id, d.left, d.uses.length]), [['d', 0.25, 2]])
    assert.deepEqual(dishesLeft([eats('a', 0.5), eats('b', 0.5, { moment: 'dinner' })]), [])
    assert.deepEqual(dishesLeft([eats('a', null)]), [])
    assert.deepEqual(dishesLeft([eats('a', 0.5, { state: 'refused' })]), [])
  })
})
