import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { effectiveOff, enabledCount, isPageOn, toggled, USAGES, usagesOfPage } from './usages.ts'

describe('usages (ADR 0044)', () => {
  it('switches the planner off with food and sport together only', () => {
    assert.ok(!effectiveOff(['food', 'sport']).has('planning'))
    assert.ok(effectiveOff(['food', 'sport', 'tasks']).has('planning'))
    assert.equal(enabledCount(['food', 'sport', 'tasks']), USAGES.length - 4)
  })

  it('never leaves nothing on', () => {
    assert.deepEqual(toggled([], 'sport'), ['sport'])
    assert.deepEqual(toggled(['sport'], 'sport'), [])
    assert.equal(toggled(USAGES.filter(u => u.id !== 'tasks').map(u => u.id), 'tasks'), null)
  })

  it('knows the usage of each page, details included', () => {
    assert.deepEqual(usagesOfPage('/recipes/12?x=1'), ['food'])
    assert.deepEqual(usagesOfPage('/today'), [])
    assert.ok(!isPageOn('/sports/session/1', new Set(['sport'])))
    assert.ok(isPageOn('/sports/garmin', new Set(['sport'])))
    assert.ok(!isPageOn('/sports/garmin', new Set(['sport', 'health'])))
    assert.ok(isPageOn('/settings/usages', new Set(['food'])))
  })
})
