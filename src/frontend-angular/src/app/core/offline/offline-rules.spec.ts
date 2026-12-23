import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { isCachedRead, offlineTick, pruneReads, queuedMarks, readKey, replayOutcome, type QueuedTick, waitingText } from './offline-rules.ts'

describe('offline', () => {
  it('keeps the reads of the home page only', () => {
    assert.equal(isCachedRead('/tasks/today'), true)
    assert.equal(isCachedRead('/health/supplements'), true)
    assert.equal(isCachedRead('/recipes'), false)
    assert.equal(isCachedRead('/planning/meals?from=2026-12-13'), true)
    assert.equal(isCachedRead('/planning/sessions?from=2026-11-16&to=2026-12-13'), true)
    assert.equal(readKey('/sport/routines', { calendarWeeks: 1, b: undefined, a: false }), '/sport/routines?a=false&calendarWeeks=1')
    assert.equal(readKey('/tasks/today'), '/tasks/today')
  })

  it('queues the ticks of the home page with the day they were made', () => {
    assert.deepEqual(offlineTick('todo', 't1', true, '2026-11-29'), { path: '/tasks/todos/t1/complete', body: { doneOn: '2026-11-29' } })
    assert.deepEqual(offlineTick('supplement', 's', false, '2026-11-29'), { path: '/health/supplements/s/intakes', body: { day: '2026-11-29', taken: false } })
    assert.deepEqual(offlineTick('meal', 'm', true, '2026-11-29'), { path: '/planning/meals/m/eaten', body: { eaten: true } })
    assert.deepEqual(offlineTick('task-routine', 'r', true, '2026-11-29'), { path: '/tasks/routines/r/done', body: { day: '2026-11-29', note: null } })
    // Removing a routine's pass needs its id from the server.
    assert.deepEqual(offlineTick('session', 'p', true, '2026-11-29'), { path: '/planning/sessions/p/done', body: {} })
    assert.deepEqual(offlineTick('session-not-done', 'p', true, '2026-11-29'), { path: '/planning/sessions/p/not-done', body: { reason: null } })
    assert.equal(offlineTick('session', 'p', false, '2026-11-29'), null)
    assert.equal(offlineTick('task-routine', 'r', false, '2026-11-29'), null)
    assert.equal(offlineTick('challenge', 'c', true, '2026-11-29'), null)
  })

  it('says what waits for the network', () => {
    assert.equal(waitingText([]), '')
    assert.equal(waitingText([{ itemKey: 'todo-1' }, { itemKey: 'todo-2' }, { itemKey: 'note-3' }]), '2 coches et 1 note en attente')
    assert.equal(waitingText([{ itemKey: 'note-3' }]), '1 note en attente')
  })

  it('shows the last queued state of each item and decides what a replay does', () => {
    const tick = (itemKey: string, done: boolean): QueuedTick => ({ id: itemKey + done, method: 'POST', path: '', body: {}, itemKey, done, label: '', createdAt: '' })
    assert.deepEqual([...queuedMarks([tick('todo-1', true), tick('todo-1', false), tick('supplement-2', true)])], [['todo-1', false], ['supplement-2', true]])
    const now = Date.parse('2026-12-22T08:00:00Z')
    const outcome = (status: number | null, createdAt = '2026-12-21T20:00:00Z') => replayOutcome(status, createdAt, now)
    assert.equal(outcome(null), 'sent')
    // No network, session to renew, API restarting: the queue waits.
    for (const status of [0, 401, 408, 429, 502, 503, 504]) assert.equal(outcome(status), 'retry', String(status))
    // The API fails on this very tick: kept a week, without holding the others back.
    assert.equal(outcome(500), 'later')
    assert.equal(outcome(500, '2026-12-15T20:00:00Z'), 'later')
    assert.equal(outcome(500, '2026-12-14T07:00:00Z'), 'dropped')
    for (const status of [400, 403, 404, 409]) assert.equal(outcome(status), 'dropped', String(status))
  })

  it('forgets the copies of past days and never keeps more than the newest ones', () => {
    const now = Date.parse('2026-12-22T08:00:00Z')
    const at = (savedAt: string) => ({ savedAt, body: null })
    const reads = { old: at('2026-12-18T08:00:00Z'), yesterday: at('2026-12-21T08:00:00Z'), today: at('2026-12-22T07:00:00Z') }
    assert.deepEqual(Object.keys(pruneReads(reads, now)), ['today', 'yesterday'])
    assert.deepEqual(Object.keys(pruneReads(reads, now, 1)), ['today'])
  })
})
