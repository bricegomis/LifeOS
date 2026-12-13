import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { momentAt, nowSections, nowTiles } from './now-rules.ts'
import type { TodayItem } from './today-items.ts'

const item = (over: Partial<TodayItem>): TodayItem => ({ key: over.id ?? 'k', kind: 'todo', id: 'k', title: 't', sub: '', section: 'journee', done: false, link: '', ...over })

describe('now', () => {
  it('tells the moment of the day', () => {
    assert.equal(momentAt('07:30'), 'matin')
    assert.equal(momentAt('11:00'), 'midi')
    assert.equal(momentAt('15:10'), 'journee')
    assert.equal(momentAt('21:00'), 'soir')
  })

  it('shows what is late, the current moment and the rest of the day', () => {
    assert.deepEqual(nowSections('matin'), ['validate', 'late', 'matin', 'midi', 'journee', 'soir'])
    assert.deepEqual(nowSections('soir'), ['validate', 'late', 'soir'])
  })

  it('picks the routine of the moment, the open challenge and the supplements left', () => {
    const items = [
      item({ id: 'r1', kind: 'sport-routine', section: 'soir' }),
      item({ id: 'r2', kind: 'sport-routine', section: 'matin' }),
      item({ id: 'c1', kind: 'challenge', done: true }),
      item({ id: 'c2', kind: 'challenge' }),
      item({ id: 's1', kind: 'supplement', section: 'matin', done: true }),
      item({ id: 's2', kind: 'supplement', section: 'matin' }),
      item({ id: 's3', kind: 'supplement', section: 'soir' }),
    ]
    const tiles = nowTiles(items, 'matin')
    assert.equal(tiles.routine?.id, 'r2')
    assert.equal(tiles.challenge?.id, 'c2')
    assert.deepEqual(tiles.supplements, { left: 1, total: 2 })
    assert.equal(nowTiles(items, 'midi').routine?.id, 'r1')
    assert.equal(nowTiles([], 'midi').routine, null)
  })

  it('shows the meal of now, else the next one, and the one after it (ADR 0035)', () => {
    const meals = [
      item({ id: 'b', kind: 'meal', title: 'Tartines', start: '08:00', end: '08:30', done: true }),
      item({ id: 'l', kind: 'meal', title: 'Lasagnes', start: '12:30', end: '13:30' }),
      item({ id: 'd', kind: 'meal', title: 'Soupe', start: '19:00', end: '20:00' }),
    ]
    assert.deepEqual(nowTiles(meals, 'midi', '12:45').meal, { item: meals[1], when: 'Maintenant, jusqu’à 13 h 30', next: 'Ensuite à 19 h : Soupe' })
    assert.equal(nowTiles(meals, 'matin', '09:00').meal?.when, 'À 12 h 30')
    assert.deepEqual(nowTiles(meals, 'journee', '15:00').meal, { item: meals[2], when: 'À 19 h', next: null })
    assert.equal(nowTiles(meals, 'soir', '20:00').meal, null)
  })

  it('shows the sport session of now, else the next one of today, never one to validate (ADR 0036)', () => {
    const sessions = [
      item({ id: 'v', kind: 'session', section: 'validate', start: '18:00', end: '19:00' }),
      item({ id: 'm', kind: 'session', section: 'matin', start: '07:30', end: '08:00', done: true }),
      item({ id: 'e', kind: 'session', section: 'soir', start: '18:30', end: '19:15' }),
    ]
    assert.deepEqual(nowTiles(sessions, 'midi', '12:00').session, { item: sessions[2], when: 'À 18 h 30' })
    assert.equal(nowTiles(sessions, 'soir', '18:45').session?.when, 'Maintenant, jusqu’à 19 h 15')
    assert.equal(nowTiles(sessions, 'soir', '19:15').session, null)
  })
})
