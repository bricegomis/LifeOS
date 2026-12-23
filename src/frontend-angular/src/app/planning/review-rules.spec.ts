import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import type { ReviewDto } from './planning.models.ts'
import { duration, reviewCards } from './review-rules.ts'

const review: ReviewDto = {
  monday: '2026-12-14', sunday: '2026-12-20', current: false, note: '', comment: '', commentedAt: null,
  sport: { sessions: 2, minutes: 90, distanceKm: 14.25, bySport: [{ sport: 'running', label: 'Course', sessions: 1, minutes: 32, distanceKm: 14.25 },
    { sport: 'crossfit', label: 'Crossfit', sessions: 1, minutes: 58, distanceKm: 0 }], planned: 6, plannedDone: 5, upcoming: 0, previousSessions: 1, previousMinutes: 45 },
  sleep: { nights: 2, averageSeconds: 30600, averageScore: 82, shortestDate: '2026-12-20', shortestSeconds: 22800, restingHeartRate: 51, hrv: null,
    previousAverageSeconds: null, previousAverageScore: null },
  meals: { planned: 17, skipped: 2 },
  tasks: null,
}

describe('week review', () => {
  it('writes durations in minutes or hours', () => {
    assert.equal(duration(45), '45 min')
    assert.equal(duration(229), '3 h 49')
  })

  it('shows a card per usage that is on, with the distance or the time of each sport', () => {
    const cards = reviewCards(review)
    assert.deepEqual(cards.map(card => card.id), ['sport', 'sleep', 'meals'])
    assert.deepEqual(cards[0]!.lines, [{ label: 'Course', value: '1 · 14,3 km' }, { label: 'Crossfit', value: '1 · 58 min' }, { label: 'Prévues faites', value: '5 sur 6' }])
    assert.deepEqual(cards[2]!.lines, [{ label: 'Pas pris', value: '2' }])
    assert.equal(cards[1]!.big, '8 h 30')
    assert.deepEqual(cards[1]!.lines[0], { label: 'Nuit la plus courte', value: '6 h 20 (dimanche)' })
    assert.equal(cards[1]!.note, '')
  })

  it('never counts a missing night as zero', () => {
    const sleep = { ...review.sleep!, nights: 0, averageSeconds: null, averageScore: null, shortestDate: null, shortestSeconds: null, restingHeartRate: null }
    const card = reviewCards({ ...review, sport: null, meals: null, sleep })[0]!
    assert.equal(card.big, 'Aucune nuit')
    assert.deepEqual(card.lines, [])
  })
})
