import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import { keyBytes, nextNudge, nudgeTimes, pushBlocker, timeField, timesInOrder, timeValue } from './reminder-rules.ts'

describe('reminder rules', () => {
  it('turns API times into fields and back', () => {
    assert.equal(timeField('07:30:00'), '07:30')
    assert.equal(timeField(null), '')
    assert.equal(timeValue('21:05'), '21:05:00')
    assert.equal(timeValue(''), null)
  })

  it('wants the moments in order, empty ones ignored', () => {
    assert.equal(timesInOrder('07:30', '', '21:00'), true)
    assert.equal(timesInOrder('12:00', '08:00', ''), false)
    assert.equal(timesInOrder('', '', ''), true)
  })

  it('sends the routine nudges in order, once each, and proposes the next one', () => {
    assert.deepEqual(nudgeTimes(['15:00', '', '09:30', '15:00']), ['09:30:00', '15:00:00'])
    assert.equal(nextNudge([]), '12:00')
    assert.equal(nextNudge(['15:30', '12:00']), '16:00')
    assert.equal(nextNudge(['22:15']), '22:00')
  })

  it('says why a device cannot receive notifications', () => {
    const ok = { serviceWorker: true, pushManager: true, standalone: true, ios: true, native: false }
    assert.equal(pushBlocker(ok), null)
    assert.match(pushBlocker({ ...ok, standalone: false })!, /écran d’accueil/)
    assert.match(pushBlocker({ ...ok, native: true })!, /Xcode/)
    assert.match(pushBlocker({ ...ok, ios: false, pushManager: false })!, /navigateur/)
    assert.equal(pushBlocker({ ...ok, ios: false, standalone: false }), null)
  })

  it('decodes a base64url key', () => {
    assert.deepEqual([...keyBytes('AQID_-8')], [1, 2, 3, 255, 239])
  })
})
