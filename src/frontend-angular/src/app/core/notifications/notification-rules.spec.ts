import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { badgeCount, byDay, dayTimeLabel, leavesOnceSeen, openLabel, parisDay, pendingIcon, routeOf, withoutRemoved, type NotificationDto, type PendingItemDto } from './notification-rules.ts'

const item = (id: string, sentAt: string): NotificationDto => ({ id, kind: 'task', title: id, body: '', url: '#/tasks', sentAt, read: false })

describe('notification rules (ADR 0034)', () => {
  it('groups by Paris day, today and yesterday by name', () => {
    const days = byDay([item('a', '2026-12-09T20:00:00Z'), item('b', '2026-12-09T06:00:00Z'), item('c', '2026-12-08T22:30:00Z'), item('d', '2026-12-07T10:00:00Z')], '2026-12-09')
    assert.deepEqual(days.map(d => [d.label, d.items.map(i => i.id)]), [['Aujourd’hui', ['a', 'b']], ['Hier', ['c']], ['lundi 7 décembre', ['d']]])
  })

  it('reads the Paris day and opens only app pages', () => {
    assert.equal(parisDay('2026-12-08T23:30:00Z'), '2026-12-09')
    assert.equal(routeOf('#/tasks/todo/7'), '/tasks/todo/7')
    assert.equal(routeOf('https://example.com'), '/today')
  })

  it('says when a notification came and names the page it leads to', () => {
    assert.equal(dayTimeLabel('2026-12-09T19:00:00Z', '2026-12-09'), 'Aujourd’hui à 20:00')
    assert.equal(dayTimeLabel('2026-12-08T19:00:00Z', '2026-12-09'), 'Hier à 20:00')
    assert.equal(openLabel('#/tasks/todo/7'), 'Ouvrir la tâche')
    assert.equal(openLabel('#/tasks/routine/7'), 'Ouvrir la routine')
    assert.equal(openLabel('#/now'), 'Ouvrir Aujourd’hui')
    assert.equal(openLabel('#/recipes?tab=suggested'), 'Ouvrir la page concernée')
  })
})

it('hides the notifications just deleted, and counts them out when unread', () => {
  const state = { unread: 2, pending: [], items: [item('a', '2026-12-09T20:00:00Z'), item('b', '2026-12-09T06:00:00Z'), { ...item('c', '2026-12-08T06:00:00Z'), read: true }] }
  assert.equal(withoutRemoved(null, new Set(['a'])), null)
  assert.equal(withoutRemoved(state, new Set(['z'])), state)
  const left = withoutRemoved(state, new Set(['a', 'c']))
  assert.deepEqual([left?.unread, left?.items.map(i => i.id)], [1, ['b']])
})

it('the bell counts unread notifications and what waits to be treated', () => {
  assert.equal(badgeCount(null), 0)
  const pending: PendingItemDto = { key: 'games', group: 'proposals', title: '1 jeu de société suggéré', detail: 'Proposé par Claude', url: '#/games?tab=suggested' }
  assert.equal(badgeCount({ unread: 2, items: [], pending: [pending] }), 3)
  assert.equal(leavesOnceSeen(pending), true)
  assert.equal(leavesOnceSeen({ ...pending, key: 'planning', url: '#/planning' }), false)
  assert.equal(leavesOnceSeen({ ...pending, key: 'bank', group: 'bank' }), false)
  assert.equal(pendingIcon('garmin'), 'sync_problem')
  assert.equal(pendingIcon('garmin', 'sessions'), 'pending_actions')
  assert.equal(pendingIcon('garmin', 'outlook'), 'event_repeat')
  assert.equal(routeOf(pending.url), '/games?tab=suggested')
})
