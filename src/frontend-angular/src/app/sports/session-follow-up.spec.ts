import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { aftermathMeta, aftermathTitle, growthPreview, lastTimeText, loadText, mondayOf, optionalNumber, upcomingTargets, weekTarget } from './session-follow-up.ts'

const running = { target: 30, unit: 'km' as const, growthPercent: 5, growthFrom: '2026-12-07' }

describe('session follow-up and growing goals', () => {
  it('grows a volume target each week from its starting monday, like the API', () => {
    assert.deepEqual(['2026-11-30', '2026-12-07', '2026-12-14', '2026-12-21', '2026-12-28'].map(m => weekTarget(running, m)), [30, 30, 31.5, 33.1, 34.7])
    assert.equal(weekTarget({ ...running, growthPercent: null, growthFrom: null }, '2027-03-01'), 30)
    assert.equal(mondayOf('2026-12-13'), '2026-12-07')
    assert.deepEqual(upcomingTargets(running, '2026-12-16', 2).map(w => w.label), ['14 déc. · 31,5 km', '21 déc. · 33,1 km'])
    assert.equal(growthPreview(running), 'Semaine du 7 déc. : 30 km · 14 déc. : 31,5 km · 21 déc. : 33,1 km · 28 déc. : 34,7 km')
    assert.equal(growthPreview({ ...running, growthPercent: 0 }), 'Sans progression, la cible reste la même chaque semaine.')
  })

  it('writes load lines with the last time and the load gap', () => {
    assert.equal(loadText({ loadKg: 40, sets: 5, reps: 8, note: null }), '40 kg · 5 × 8')
    assert.equal(loadText({ loadKg: null, sets: 3, reps: 15, note: 'en 4 min' }), '3 × 15 · en 4 min')
    assert.equal(loadText({ loadKg: 37.5, sets: null, reps: null, note: null }), '37,5 kg')
    const last = { sessionId: 's', date: '2026-12-03', loadKg: 37.5, sets: 5, reps: 8, note: null }
    assert.equal(lastTimeText({ last, loadDeltaKg: 2.5 }), 'Dernière fois (3 déc.) : 37,5 kg · 5 × 8 · +2,5 kg')
    assert.equal(lastTimeText({ last, loadDeltaKg: -5 }), 'Dernière fois (3 déc.) : 37,5 kg · 5 × 8 · −5 kg')
    assert.equal(lastTimeText({ last: null, loadDeltaKg: null }), '')
  })

  it('sums up the aftermath sheet', () => {
    const sheet = { days: 3, zoneLabels: ['Fessiers', 'Quadriceps'], maxIntensity: 8, preventedTraining: true, note: 'escaliers' }
    assert.equal(aftermathTitle(sheet), '3 jours de gêne · Fessiers, Quadriceps · 8/10')
    assert.equal(aftermathMeta(sheet), 'M’a empêché de m’entraîner · escaliers')
    assert.equal(aftermathTitle({ ...sheet, days: 1 }), '1 jour de gêne · Fessiers, Quadriceps · 8/10')
  })

  it('reads optional numbers typed with a comma', () => {
    assert.equal(optionalNumber(' 37,5 '), 37.5)
    assert.equal(optionalNumber(''), null)
    assert.equal(optionalNumber(null), null)
    assert.ok(Number.isNaN(optionalNumber('abc')))
  })
})
