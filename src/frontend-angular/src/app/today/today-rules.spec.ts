import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { goalAmount, hrvText, nightLine, sleepText, stepsText, type TodayGoal, type TodayNight } from './today-rules.ts'

const night: TodayNight = { sleepSeconds: 22380, sleepScore: 68, sleepQuality: 'FAIR', restingHeartRate: 49, hrvNightAverage: 43, hrvStatusLabel: 'Équilibré',
  hrvBaselineLow: 37, hrvBaselineHigh: 47, bodyBatteryWake: 62, stressAverage: 30, steps: 8775 }

describe('today at a glance', () => {
  it('says the night in words', () => {
    assert.deepEqual(sleepText(night), { value: '6 h 13', sub: 'score 68 · correct' })
    assert.deepEqual(sleepText(null), { value: '—', sub: 'pas de données' })
    assert.deepEqual(hrvText(night), { value: '43 ms', sub: 'Équilibré (37–47)' })
    assert.equal(stepsText(8775), '8 775')
    assert.equal(stepsText(null), '—')
  })

  it('says the night in one line under the date', () => {
    assert.equal(nightLine(night), 'Nuit 6 h 13 · Body Battery 62 · HRV 43 ms')
    assert.equal(nightLine({ ...night, sleepSeconds: null, hrvNightAverage: null }), 'Body Battery 62')
    assert.equal(nightLine(null), '')
  })

  it('writes a week goal as the Sport pages do, French decimals and unit', () => {
    const goal = (kind: string, unit: string | null, achieved: number, target: number, partial = false): TodayGoal =>
      ({ goal: { id: 'g', label: '', kindLabel: '', kind, unit }, achieved, target, reached: false, partial })
    assert.equal(goalAmount(goal('sessions', null, 2, 3)), '2 / 3')
    assert.equal(goalAmount(goal('volume', 'km', 10.2, 30)), '10,2 / 30,0 km')
    assert.equal(goalAmount(goal('volume', 'kcal', 1540, 2500, true)), '1 540 / 2 500 kcal (partiel)')
    assert.equal(goalAmount(goal('volume', 'hours', 1.25, 3)), '1,3 / 3,0 h')
  })
})
