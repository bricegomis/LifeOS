import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { comparisonText, emptyWodDraft, formatTime, movementText, parseTime, wodRequest } from './wod-rules.ts'

const thruster = { exerciseId: 't', name: 'Thruster', aliases: ['THR'], reps: '21-15-9', loadKg: '43', scaled: false }

describe('WOD rules (ADR 0040)', () => {
  it('reads and writes times', () => {
    assert.equal(parseTime('5:12'), 312)
    assert.equal(parseTime(' 12:05 '), 725)
    assert.equal(parseTime('1:05:00'), 3900)
    assert.equal(parseTime('5:75'), null)
    assert.equal(parseTime('cinq'), null)
    assert.equal(formatTime(312), '5:12')
    assert.equal(formatTime(3900), '1:05:00')
  })

  it('builds the request with the score fields of the format only', () => {
    const request = wodRequest({ ...emptyWodDraft(), name: ' Fran ', timeCap: '10', time: '5:12', rounds: '3', note: ' ok ', movements: [thruster] })
    assert.deepEqual(request, {
      name: 'Fran', format: 'fortime', timeCapMinutes: 10, scoreSeconds: 312, scoreRounds: null, scoreReps: null, scoreLoadKg: null,
      scoreText: null, note: 'ok', movements: [{ exerciseId: 't', reps: '21-15-9', loadKg: 43, scaled: false }],
    })
    const amrap = wodRequest({ ...emptyWodDraft(), name: 'Cindy', format: 'amrap', timeCap: '20', rounds: '18', reps: '5', time: '9:99' })
    assert.ok(typeof amrap === 'object' && amrap.scoreRounds === 18 && amrap.scoreReps === 5 && amrap.scoreSeconds === null)
    const force = wodRequest({ ...emptyWodDraft(), name: 'Squat', format: 'force', load: '102,5', reps: '5' })
    assert.ok(typeof force === 'object' && force.scoreLoadKg === 102.5 && force.scoreReps === 5)
  })

  it('refuses what the API would refuse', () => {
    assert.equal(wodRequest(emptyWodDraft()), 'Donne un nom au WOD (« Fran », « WOD du jour »…).')
    assert.equal(wodRequest({ ...emptyWodDraft(), name: 'Fran', time: '5:99' }), 'Temps : minutes:secondes, par exemple 5:12.')
    assert.equal(wodRequest({ ...emptyWodDraft(), name: 'Fran', timeCap: '0' }), 'Time cap : 1 à 240 minutes.')
    assert.equal(wodRequest({ ...emptyWodDraft(), name: 'Cindy', format: 'amrap', rounds: '1,5' }), 'Tours : un nombre entier de 0 à 1000.')
    assert.match(String(wodRequest({ ...emptyWodDraft(), name: 'Fran', movements: [{ ...thruster, loadKg: 'lourd' }] })), /^Charge/)
  })

  it('reads a comparison and a movement', () => {
    const day = (iso: string) => iso
    const base = { sessionId: 's', date: '2026-10-11', scoreLabel: '4:52', rx: true }
    assert.equal(comparisonText(null, day), null)
    assert.equal(comparisonText({ ...base, comparable: true, trend: 'better' }, day), 'Mieux que le 2026-10-11 (4:52, Rx).')
    assert.match(comparisonText({ ...base, comparable: false, trend: null }, day) ?? '', /Pas comparable/)
    assert.equal(movementText({ reps: '21-15-9', loadKg: 43, scaled: true }), '21-15-9 · 43 kg · scaled')
    assert.equal(movementText({ reps: null, loadKg: null, scaled: false }), '')
  })
})
