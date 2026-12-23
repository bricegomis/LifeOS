import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { goalAmount, nightText, type TodayGoal } from './today-rules.ts'

describe('today at a glance', () => {
  it('says the night in a few characters, and in full for screen readers', () => {
    assert.deepEqual(nightText({ sleepSeconds: 22380, bodyBatteryWake: 62 }), { short: '6 h 13', full: 'Ta nuit : 6 h 13 de sommeil, Body Battery 62' })
    assert.deepEqual(nightText({ sleepSeconds: null, bodyBatteryWake: 62 }), { short: 'Body Battery 62', full: 'Ta nuit : Body Battery 62' })
    assert.equal(nightText({ sleepSeconds: null, bodyBatteryWake: null }), null)
    assert.equal(nightText(null), null)
  })

  it('writes a week goal in short, French decimals and unit', () => {
    const goal = (kind: string, unit: string | null, achieved: number, target: number, partial = false): TodayGoal =>
      ({ goal: { id: 'g', label: '', kindLabel: '', kind, unit }, achieved, target, reached: false, partial })
    assert.equal(goalAmount(goal('sessions', null, 2, 3)), '2 sur 3')
    assert.equal(goalAmount(goal('volume', 'km', 10.2, 30)), '10,2 sur 30 km')
    assert.equal(goalAmount(goal('volume', 'kcal', 1540, 2500, true)), '1 540 sur 2 500 kcal (partiel)')
    assert.equal(goalAmount(goal('volume', 'hours', 1.25, 3)), '1,3 sur 3 h')
  })
})
