import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { parisTime, postponedTodo, postponeOptions, quickDueOn, quickTodoRequest } from './quick-capture.ts'

describe('quick capture', () => {
  it('turns « when » into a due day', () => {
    // Thursday 26 November 2026.
    assert.equal(quickDueOn('today', '2026-11-26'), '2026-11-26')
    assert.equal(quickDueOn('tomorrow', '2026-11-30'), '2026-12-01')
    assert.equal(quickDueOn('weekend', '2026-11-26'), '2026-11-28')
    assert.equal(quickDueOn('weekend', '2026-11-28'), '2026-11-28')
    assert.equal(quickDueOn('weekend', '2026-11-29'), '2026-11-29')
    assert.equal(quickDueOn('none', '2026-11-26'), null)
  })

  it('creates a plain todo from a title', () => {
    assert.deepEqual(quickTodoRequest('  Rappeler le garage ', 'tomorrow', '2026-11-26'),
      { title: 'Rappeler le garage', notes: null, dueOn: '2026-11-27', durationMinutes: null, priority: 'normal', tags: [], projectId: null })
    assert.equal(quickTodoRequest('  ', 'today', '2026-11-26'), 'Écris d’abord le todo.')
  })

  it('gives the time in Paris', () => {
    assert.equal(parisTime(new Date('2026-11-26T08:41:30Z')), '09:41:00')
  })

  it('offers to postpone a todo and keeps its other fields', () => {
    // Saturday 28 November 2026.
    assert.deepEqual(postponeOptions('2026-11-28').map(o => o.date), ['2026-11-29', '2026-11-30', '2026-12-05', null])
    const todo = { title: 'A', notes: 'n', durationMinutes: 5, priority: 'high', tags: ['x'], projectId: 'p', dueOn: '2026-11-20' }
    assert.deepEqual(postponedTodo(todo, '2026-11-29'), { title: 'A', notes: 'n', dueOn: '2026-11-29', durationMinutes: 5, priority: 'high', tags: ['x'], projectId: 'p' })
  })
})
