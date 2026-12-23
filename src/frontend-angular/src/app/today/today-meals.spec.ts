import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { mealLines, type TodayMeal } from './today-meals.ts'

const today = '2026-11-26', tomorrow = '2026-11-27'
const meal = (over: Partial<TodayMeal>): TodayMeal => ({
  id: 'm', date: today, moment: 'lunch', start: '12:30:00', end: '13:30:00', place: 'home', nothing: false, nothingNote: null,
  elements: [{ kind: 'dish', label: 'Lasagnes', text: null }, { kind: 'food', label: 'Clémentine', text: null, quantity: 3, unit: 'pièce' }], state: 'planned', skipped: false, ...over,
})
const meals = [
  meal({ id: 'd', moment: 'dinner', start: '19:00:00', end: '20:00:00', elements: [{ kind: 'text', label: null, text: 'Soupe' }, { kind: 'choose', label: null, text: null }] }),
  meal({ id: 'l', place: 'work' }),
  meal({ id: 'b', moment: 'breakfast', start: '08:00:00', end: '08:30:00', nothing: true, nothingNote: 'hôtel', elements: [] }),
  meal({ id: 'p', state: 'pending' }),
  meal({ id: 't', date: tomorrow, moment: 'breakfast', start: '08:00:00', end: '08:30:00' }),
]
const ids = (list: TodayMeal[], time: string) => {
  const lines = mealLines(list, today, time)
  return [lines.next?.id, lines.others.map(m => m.id)]
}

describe('home: meals (ADR 0035)', () => {
  it('shows the meal of now, else the next one, tomorrow included', () => {
    assert.deepEqual(ids(meals, '07:00'), ['b', ['l', 'd', 't']])
    assert.deepEqual(ids(meals, '12:45'), ['l', ['b', 'd', 't']])
    assert.deepEqual(ids(meals, '13:30'), ['d', ['b', 'l', 't']])
    assert.deepEqual(ids(meals, '20:00'), ['t', ['b', 'l', 'd']])
    assert.deepEqual(ids([], '12:00'), [undefined, []])
  })

  it('leaves a meal noted « pas pris » among the others, to take it back', () => {
    assert.deepEqual(ids(meals.map(m => m.id === 'd' ? { ...m, skipped: true } : m), '13:30'), ['t', ['b', 'l', 'd']])
  })

  it('says what is eaten, when and where', () => {
    const { next, others } = mealLines(meals, today, '12:45')
    assert.deepEqual([next!.when, next!.main, next!.rest], ['Déjeuner, jusqu’à 13 h 30, au travail', 'Lasagnes', 'Clémentine\u00a0×\u00a03'])
    assert.deepEqual(others.map(m => [m.short, m.main, m.rest]), [
      ['8 h', 'Rien à prévoir : hôtel', ''], ['19 h', 'Soupe', 'À choisir'], ['Demain 8 h', 'Lasagnes', 'Clémentine\u00a0×\u00a03'],
    ])
    assert.equal(mealLines(meals, today, '14:00').next!.when, 'Dîner à 19 h')
    assert.equal(mealLines(meals, today, '21:00').next!.when, 'Demain, petit-déjeuner à 8 h')
  })
})
