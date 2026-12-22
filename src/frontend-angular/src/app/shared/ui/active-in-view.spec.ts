import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { scrollToShow } from './active-in-view.ts'

describe('active item in view', () => {
  it('leaves the row alone when the item shows', () => {
    assert.equal(scrollToShow(0, 80, 0, 300), null)
    assert.equal(scrollToShow(150, 80, 0, 300), null)
    assert.equal(scrollToShow(420, 80, 300, 300), null)
  })

  it('centres an item out of the screen, on either side, without going below zero', () => {
    assert.equal(scrollToShow(400, 100, 0, 300), 300)
    assert.equal(scrollToShow(260, 80, 0, 300), 150)
    assert.equal(scrollToShow(20, 80, 200, 300), 0)
  })

  it('waits for a row that is laid out', () => { assert.equal(scrollToShow(400, 100, 0, 0), null) })
})
