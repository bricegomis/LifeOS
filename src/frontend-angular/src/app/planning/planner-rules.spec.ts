import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import type { PlannedMealDto } from './planning.models'
import { addDays, calendarDay, dragTarget, elementDraft, elementLabel, freeMoments, mealDraft, mealRequest, mealSummary, measureOf, momentAt, mondayOf, quantityOf,
  shownMeals, timeOf, weekTitle } from './planner-rules.ts'

const meal = (over: Partial<PlannedMealDto>): PlannedMealDto => ({
  id: 'm', date: '2026-12-14', moment: 'lunch', start: '12:30:00', end: '13:30:00', durationMinutes: 60, place: 'work', profileIds: ['me'],
  nothing: false, nothingNote: null, note: null, elements: [], state: 'planned', proposalId: null, refuseReason: null, sessionOverlaps: [], workday: null, cost: null, ...over,
})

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
      { kind: 'recipe', role: null, recipeId: 'r', foodId: null, label: 'Lasagnes', text: null, ready: true, readyNote: 'batch du dimanche', servings: 8, ingredients: [] },
      { kind: 'choose', role: 'vegetable', recipeId: null, foodId: null, label: null, text: 'crudités', ready: false, readyNote: null, servings: null, ingredients: null },
    ] })
    assert.deepEqual(mealSummary(m, [{ id: 'me', displayName: 'Moi' }]),
      { title: 'Lasagnes, À choisir : légume (crudités)', meta: 'Travail · Moi', ready: 'batch du dimanche', icon: 'work' })
    assert.equal(mealSummary(meal({ nothing: true, nothingNote: 'au restaurant' }), []).title, 'Rien à prévoir')
    assert.equal(elementLabel({ kind: 'text', label: 'Omelette', role: null, text: null }), 'Omelette')
  })
})

describe('the meal window', () => {
  it('starts an empty moment at its default time for the main profile', () => {
    const draft = mealDraft(null, '2026-12-14', 'dinner', 'me')
    assert.deepEqual([draft.start, draft.end, draft.profileIds], ['18:30', '19:30', ['me']])
  })
  it('builds the request and says what is missing', () => {
    const draft = mealDraft(meal({ elements: [
      { kind: 'text', role: 'protein', recipeId: null, foodId: null, label: 'Omelette', text: null, ready: false, readyNote: null, servings: null, ingredients: null },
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
  it('sends the quantity of a food in its unit, of a recipe in portions, and keeps the estimate', () => {
    assert.deepEqual(measureOf({ ...food, quantity: '1,5', unit: 'pièce' }), { quantity: 1.5, unit: 'pièce', estimatedCost: null, estimateNote: null })
    assert.deepEqual(measureOf({ ...food, kind: 'recipe', quantity: '2' }), { quantity: 2, unit: null, estimatedCost: null, estimateNote: null })
    assert.deepEqual(measureOf({ ...food, kind: 'text', quantity: '80', estimatedCost: 0.35, estimateNote: '80 g' }), { quantity: null, unit: null, estimatedCost: 0.35, estimateNote: '80 g' })
  })
  it('refuses a quantity that is not a positive number', () => {
    const draft = { ...mealDraft(null, '2026-12-14', 'lunch', 'me'), elements: [{ ...food, quantity: 'deux' }] }
    assert.match(mealRequest(draft) as string, /Quantité/)
    assert.ok(typeof mealRequest({ ...draft, elements: [{ ...food, quantity: '' }] }) !== 'string')
    assert.ok(Number.isNaN(quantityOf('0')))
  })
})
