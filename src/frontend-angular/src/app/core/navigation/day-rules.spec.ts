import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { followMonth, mustReload } from './day-rules.ts'

describe('a page left open', () => {
  it('reloads when the day turned or after five minutes away', () => {
    assert.equal(mustReload('2026-12-21', '2026-12-22', null, 0), true)
    assert.equal(mustReload('2026-12-22', '2026-12-22', null, 0), false)
    assert.equal(mustReload('2026-12-22', '2026-12-22', 1_000, 61_000), false)
    assert.equal(mustReload('2026-12-22', '2026-12-22', 1_000, 301_000), true)
  })

  it('follows the current month but keeps a month chosen by hand', () => {
    assert.equal(followMonth('2026-12', '2026-12-31', '2027-01-01'), '2027-01')
    assert.equal(followMonth('2026-10', '2026-12-31', '2027-01-01'), '2026-10')
    assert.equal(followMonth('2026-12', '2026-12-21', '2026-12-22'), '2026-12')
  })
})
