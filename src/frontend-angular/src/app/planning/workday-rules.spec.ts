import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import type { WorkdayDto } from './planning.models'
import { isAwayDay, mainWorkdays, workdayChoice, workdayTitle } from './workday-rules.ts'

const day = (over: Partial<WorkdayDto>): WorkdayDto => ({
  id: 'w', date: '2026-12-24', profileId: 'me', profileName: 'Moi', main: true, status: 'remote', statusLabel: 'Télétravail',
  note: null, updatedAt: '2026-12-20T10:00:00Z', ...over,
})

describe('workday statuses', () => {
  it('keeps only the main profile, one status per day', () => {
    const map = mainWorkdays([day({}), day({ id: 'x', profileId: 'kid', main: false, status: 'off' }), day({ id: 'y', date: '2026-12-25', status: 'off' })])
    assert.deepEqual([...map.entries()].map(([d, w]) => [d, w.id]), [['2026-12-24', 'w'], ['2026-12-25', 'y']])
  })

  it('tints the days away from the office only', () => {
    assert.equal(isAwayDay(undefined), false)
    assert.equal(isAwayDay(day({ status: 'office' })), false)
    assert.equal(isAwayDay(day({ status: 'travel' })), true)
  })

  it('names the status with its note', () => {
    assert.equal(workdayChoice('off').icon, 'beach_access')
    assert.equal(workdayTitle(day({})), 'Télétravail')
    assert.equal(workdayTitle(day({ note: 'retour 14 h' })), 'Télétravail · retour 14 h')
  })
})
