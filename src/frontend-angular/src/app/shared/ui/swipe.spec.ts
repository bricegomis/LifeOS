import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { SWIPE_MAX, swipeStep, swipeTicks } from './swipe.ts'

describe('swipe to tick', () => {
  it('waits for a clear direction, then follows a move to the left', () => {
    assert.deepEqual(swipeStep('pending', -5, 2), { mode: 'pending', offset: 0 })
    assert.deepEqual(swipeStep('pending', -30, 6), { mode: 'swipe', offset: 30 })
    assert.deepEqual(swipeStep('swipe', -400, 40), { mode: 'swipe', offset: SWIPE_MAX })
    assert.deepEqual(swipeStep('swipe', 20, 0), { mode: 'swipe', offset: 0 })
  })

  it('leaves a vertical move or a move to the right to the page', () => {
    assert.deepEqual(swipeStep('pending', -6, 30), { mode: 'scroll', offset: 0 })
    assert.deepEqual(swipeStep('pending', 30, 2), { mode: 'scroll', offset: 0 })
    assert.deepEqual(swipeStep('scroll', -200, 0), { mode: 'scroll', offset: 0 })
  })

  it('ticks past the threshold only', () => {
    assert.equal(swipeTicks('swipe', 100), true)
    assert.equal(swipeTicks('swipe', 60), false)
    assert.equal(swipeTicks('scroll', 200), false)
  })
})
