import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { addDays, biggestLabel, compactValue, sessionBuckets, sessionRange, weekBuckets } from './progress-period.ts'
import { parisToday } from './sport-format.ts'
import type { SportSessionDto, WeekReportDto } from './sports.models.ts'

function session(date: string, patch: Partial<SportSessionDto> = {}): SportSessionDto {
  return {
    id: date, memberProfileId: 'p', date, startedAt: `${date}T08:00:00Z`, endedAt: `${date}T09:00:00Z`, sport: 'running', sportLabel: 'Course',
    templateId: null, templateName: null, durationMinutes: 60, distanceKm: 10, calories: 600, effort: null, feel: null, feelLabel: null,
    averageHeartRate: null, maxHeartRate: null, notes: '', source: 'manual', elevationGainMeters: null, averageSpeedKmh: null,
    aerobicTrainingEffect: null, anaerobicTrainingEffect: null, heartRateZoneSeconds: null, ...patch,
  } as SportSessionDto
}

describe('progress periods', () => {
  it('adds days across months and years', () => {
    assert.equal(addDays('2026-12-30', 3), '2027-01-02')
    assert.equal(addDays('2026-03-01', -1), '2026-02-28')
  })

  it('reads the last 7 days or the whole months of the period', () => {
    assert.deepEqual(sessionRange('7d', '2026-12-09'), { from: '2026-12-03', to: '2026-12-09' })
    assert.deepEqual(sessionRange('6m', '2026-12-09'), { from: '2026-07-01', to: '2026-12-31' })
    assert.deepEqual(sessionRange('12m', '2026-03-15'), { from: '2025-04-01', to: '2026-03-31' })
  })

  it('puts each session in its day, today last', () => {
    const buckets = sessionBuckets('7d', '2026-12-09', [session('2026-12-09'), session('2026-12-09', { calories: null }), session('2026-12-03'), session('2026-12-02')])
    assert.equal(buckets.length, 7)
    assert.deepEqual(buckets.map(b => b.sessionCount), [1, 0, 0, 0, 0, 0, 2])
    assert.equal(buckets[0].label, 'jeu. 3')
    assert.equal(buckets[6].title, 'Mercredi 9 décembre')
    assert.equal(buckets[6].current, true)
    assert.equal(buckets[6].calories, 600)
    assert.equal(buckets[6].caloriesComplete, false)
    assert.equal(buckets[6].distanceKm, 20)
    assert.equal(buckets[1].caloriesComplete, true)
  })

  it('sums each calendar month, across years', () => {
    const buckets = sessionBuckets('12m', '2026-02-10', [session('2025-03-01'), session('2025-03-31'), session('2026-02-10'), session('2025-02-28')])
    assert.equal(buckets.length, 12)
    assert.deepEqual([buckets[0].from, buckets[0].to], ['2025-03-01', '2025-03-31'])
    assert.equal(buckets[0].sessionCount, 2)
    assert.equal(buckets[0].durationMinutes, 120)
    assert.deepEqual([buckets[11].label, buckets[11].title, buckets[11].to], ['févr.', 'février 2026', '2026-02-28'])
    assert.equal(buckets[11].current, true)
    assert.equal(buckets.reduce((sum, b) => sum + b.sessionCount, 0), 3)
  })

  it('keeps the weeks of the API with their goals', () => {
    const week = { monday: '2026-12-07', sunday: '2026-12-13', sessionCount: 1, durationMinutes: 30, distanceKm: 0, calories: 0,
      sessionsWithoutCalories: 1, caloriesComplete: false, goalsReached: 0, goals: [], sessions: [] } as WeekReportDto
    const [bucket] = weekBuckets([week])
    assert.equal(bucket.label, '7 déc.')
    assert.equal(bucket.current, true)
    assert.equal(bucket.caloriesComplete, false)
  })

  it('shortens values for many bars', () => {
    assert.equal(compactValue('calories', 950), '950')
    assert.equal(compactValue('calories', 4520), '4,5k')
    assert.equal(compactValue('calories', 15_230), '15k')
    assert.equal(compactValue('distance', 152.4), '152')
    assert.equal(compactValue('distance', 42.25), '42,3')
    assert.equal(compactValue('duration', 450), '7,5 h')
    assert.equal(compactValue('duration', 2280), '38 h')
    assert.equal(compactValue('sessions', 12), '12')
  })

  it('names the biggest bar of each period', () => {
    assert.equal(biggestLabel('7d'), 'Plus grosse journée')
    assert.equal(biggestLabel('8w'), 'Plus grosse semaine')
    assert.equal(biggestLabel('12m'), 'Plus gros mois')
  })

  it('reads today in Paris', () => {
    assert.equal(parisToday(new Date('2026-12-31T23:30:00Z')), '2027-01-01')
  })
})
