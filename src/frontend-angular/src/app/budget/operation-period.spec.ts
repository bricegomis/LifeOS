import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { ALL_DATES, covers, isInverted, monthsPeriod, periodLabel, presetPeriod } from './operation-period.ts'

const TODAY = '2027-01-15'

describe('the period of the operations', () => {
  it('turns a preset into whole months, the current one included', () => {
    assert.deepEqual(presetPeriod('all', ALL_DATES, TODAY), { from: null, to: null })
    assert.deepEqual(presetPeriod('month', ALL_DATES, TODAY), { from: '2027-01-01', to: '2027-01-31' })
    assert.deepEqual(presetPeriod('last', ALL_DATES, TODAY), { from: '2026-12-01', to: '2026-12-31' })
    assert.deepEqual(presetPeriod('3', ALL_DATES, TODAY), { from: '2026-11-01', to: '2027-01-31' })
    assert.deepEqual(presetPeriod('12', ALL_DATES, TODAY), { from: '2026-02-01', to: '2027-01-31' })
    assert.deepEqual(presetPeriod('year', ALL_DATES, TODAY), { from: '2027-01-01', to: '2027-12-31' })
    assert.deepEqual(presetPeriod('custom', { from: '2026-10-05', to: null }, TODAY), { from: '2026-10-05', to: null })
  })

  it('ends a month on its last day', () => {
    assert.equal(monthsPeriod('2028-02', '2028-02').to, '2028-02-29')
    assert.equal(monthsPeriod('2026-04', '2026-04').to, '2026-04-30')
  })

  it('knows the days it covers and one typed the wrong way round', () => {
    assert.ok(covers(ALL_DATES, '2020-01-01'))
    assert.ok(covers({ from: '2026-10-01', to: '2026-10-31' }, '2026-10-31'))
    assert.ok(!covers({ from: '2026-10-01', to: null }, '2026-09-30'))
    assert.ok(isInverted({ from: '2026-10-02', to: '2026-10-01' }))
    assert.ok(!isInverted({ from: '2026-10-02', to: null }))
  })

  it('names itself, with the year when it is not the current one', () => {
    assert.equal(periodLabel(ALL_DATES, TODAY), '')
    assert.equal(periodLabel({ from: '2026-11-01', to: '2027-01-31' }, TODAY), 'du 1 nov. 2026 au 31 janv.')
    assert.equal(periodLabel({ from: '2027-01-03', to: null }, TODAY), 'depuis le 3 janv.')
    assert.equal(periodLabel({ from: null, to: '2026-12-31' }, TODAY), 'jusqu’au 31 déc. 2026')
  })
})
