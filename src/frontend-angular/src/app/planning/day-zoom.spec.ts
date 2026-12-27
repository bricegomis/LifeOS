import assert from 'node:assert/strict'
import test from 'node:test'
import { fitHour, PHONE_HOUR, pinchHour, tickStep } from './day-zoom.ts'

test('the whole day fits the screen, within bounds', () => {
  assert.equal(fitHour(626), 40)
  assert.equal(fitHour(100), 24)
  assert.equal(fitHour(5000), PHONE_HOUR)
})

test('two fingers change the hour between the whole day and quarter hours', () => {
  assert.equal(pinchHour(160, 200, 100, 40), 80)
  assert.equal(pinchHour(160, 300, 30, 40), 40)
  assert.equal(pinchHour(40, 100, 900, 40), PHONE_HOUR)
  assert.equal(pinchHour(90, 0, 50, 40), 90)
})

test('quarter hours are drawn only when the day is large', () => {
  assert.equal(tickStep(160), 15)
  assert.equal(tickStep(40), 60)
})
