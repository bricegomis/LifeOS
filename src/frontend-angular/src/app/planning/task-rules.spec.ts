import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import type { PlannedTaskDto } from './planning.models'
import { dragTarget, topOf } from './planner-rules.ts'
import { type Busy, busyTasks, busyText, calendarLine, canTick, gridSpan, isMovable, nextQuarter, overlaps, overlapsOfDay, taskDraft, taskDurations, taskFields, taskMeta, taskRange, taskSlot } from './task-rules.ts'

const task = (over: Partial<PlannedTaskDto> = {}): PlannedTaskDto => ({
  kind: 'todo', id: 't', title: 'Laverie', date: '2026-12-21', at: '15:00:00', durationMinutes: 75, remindMinutesBefore: 0, state: 'open', canTick: true, passId: null,
  private: false, main: true, ...over,
})
const busy = (key: string, start: number, duration: number | null, kind: Busy['kind'] = 'task'): Busy => ({ key, kind, label: key, start, duration })

describe('a task in the calendar', () => {
  it('has a slot, half an hour high when its duration is unknown, cut at midnight', () => {
    assert.deepEqual(taskSlot(task()), { start: 900, duration: 75 })
    assert.deepEqual(taskSlot(task({ durationMinutes: null })), { start: 900, duration: 30 })
    assert.deepEqual(taskSlot(task({ at: '23:30:00', durationMinutes: 60 })), { start: 1410, duration: 30 })
    assert.equal(taskRange(task()), '15:00 – 16:15')
    assert.equal(taskRange(task({ durationMinutes: null })), '15:00 · durée inconnue')
    assert.equal(taskRange(task({ at: '23:30:00', durationMinutes: 60 })), '23:30 – 0:30 (+1 j)')
  })
  it('says what it is and what can be done with it', () => {
    assert.equal(taskMeta(task()), '')
    assert.equal(taskMeta(task({ kind: 'routine', state: 'late' })), 'En retard · Routine')
    assert.equal(taskMeta(task({ at: null })), '1 h 15')
    assert.deepEqual([isMovable(task()), isMovable(task({ state: 'done' })), isMovable(task({ kind: 'routine' }))], [true, false, false])
    assert.deepEqual([canTick(task({ canTick: false })), canTick(task({ canTick: false, state: 'done' }))], [false, true])
  })
  it('widens the hours only when needed, by whole hours and until midnight', () => {
    assert.deepEqual(gridSpan([]), { from: 360, to: 1260 })
    assert.deepEqual(gridSpan([taskSlot(task())]), { from: 360, to: 1260 })
    assert.deepEqual(gridSpan([{ start: 345, duration: 15 }, { start: 1230, duration: 60 }]), { from: 300, to: 1320 })
    assert.deepEqual(gridSpan([{ start: 1410, duration: 30 }]), { from: 360, to: 1440 })
    assert.equal(topOf(360, 60, 300), 60)
  })
  it('moves by quarter hours within the hours drawn, and keeps a time to the minute until then', () => {
    assert.deepEqual(dragTarget(1200, 60, 'move', 0, 120, 60, 0, 7, 360, 1440), { dayShift: 0, start: 1320, duration: 60 })
    assert.deepEqual(dragTarget(905, 60, 'move', 1, 3, 60, 0, 7), { dayShift: 1, start: 905, duration: 60 })
    assert.deepEqual(dragTarget(905, 60, 'move', 0, 15, 60, 0, 7), { dayShift: 0, start: 915, duration: 60 })
    assert.deepEqual(dragTarget(905, 20, 'bottom', 0, 2, 60, 0, 7), { dayShift: 0, start: 905, duration: 20 })
  })
})

describe('what overlaps', () => {
  it('compares times; without a duration, only the start', () => {
    assert.ok(overlaps(busy('a', 600, 60), busy('b', 645, 30)))
    assert.ok(!overlaps(busy('a', 600, 60), busy('b', 660, 30)))
    assert.ok(overlaps(busy('a', 610, null), busy('b', 600, 60)))
    assert.ok(!overlaps(busy('a', 590, null), busy('b', 600, 60)))
    assert.ok(overlaps(busy('a', 600, null), busy('b', 600, null)))
    assert.ok(!overlaps(busy('a', 600, null), busy('b', 605, null)))
  })
  it('counts only the open tasks of the main profile with a time', () => {
    const list = [task({ id: 'a' }), task({ id: 'b', state: 'done' }), task({ id: 'c', main: false }), task({ id: 'd', at: null }), task({ id: 'e', state: 'late' }), task({ id: 'f', date: '2026-12-22' })]
    assert.deepEqual(busyTasks(list, '2026-12-21').map(b => b.key), ['task:todo-a-2026-12-21'])
  })
  it('tells each block what it overlaps, a meal and a session being told by the API', () => {
    const found = overlapsOfDay([busy('repas', 750, 60, 'meal'), busy('course', 780, 60, 'session'), busy('laverie', 800, 75)])
    assert.deepEqual([...found].map(([key, list]) => [key, list.map(b => b.key)]), [['repas', ['laverie']], ['course', ['laverie']], ['laverie', ['repas', 'course']]])
    assert.equal(busyText([busy('« A »', 750, 60), busy('« B »', 900, null)]), '« A » (12:30–13:30) et « B » (15:00)')
  })
})

describe('the task window', () => {
  it('starts from the task, or from the time clicked', () => {
    assert.deepEqual(taskDraft(task({ private: true, remindMinutesBefore: null }), '', null, null),
      { title: 'Laverie', timed: true, date: '2026-12-21', start: '15:00', duration: 75, remind: 'none', isPrivate: true })
    assert.deepEqual(taskDraft(task({ at: null, remindMinutesBefore: null }), '', null, null, 615).remind, '0')
    const added = taskDraft(null, '2026-12-22', 900, null)
    assert.deepEqual([added.timed, added.start, added.duration], [true, '15:00', null])
    assert.deepEqual([taskDraft(null, '2026-12-22', null, null, 615).timed, taskDraft(null, '2026-12-22', null, null, 615).start], [false, '10:15'])
  })
  it('gives the fields of the todo, or what is missing', () => {
    const draft = taskDraft(task(), '', null, null)
    assert.deepEqual(taskFields(draft), { title: 'Laverie', dueOn: '2026-12-21', dueAt: '15:00:00', durationMinutes: 75, remindMinutesBefore: 0, private: false })
    assert.deepEqual(taskFields({ ...draft, timed: false }), { title: 'Laverie', dueOn: '2026-12-21', dueAt: null, durationMinutes: 75, remindMinutesBefore: null, private: false })
    assert.equal(taskFields({ ...draft, title: ' ' }), 'Donne un titre à la tâche.')
    assert.equal(taskFields({ ...draft, date: '' }), 'Choisis le jour.')
    assert.equal(taskFields({ ...draft, start: '' }), 'Donne l’heure de début.')
  })
  it('offers « Inconnue » and the task’s own duration', () => {
    assert.equal(taskDurations(null)[0]!.label, 'Inconnue')
    assert.ok(taskDurations(100).some(d => d.value === 100))
  })
  it('says what Outlook shows, and offers the next quarter hour', () => {
    assert.match(calendarLine({ title: 'Laverie', timed: true, isPrivate: false }), /« Laverie »/)
    assert.match(calendarLine({ title: 'Laverie', timed: true, isPrivate: true }), /« Occupé »/)
    assert.match(calendarLine({ title: 'Laverie', timed: false, isPrivate: true }), /ne part pas/)
    assert.deepEqual([nextQuarter(601), nextQuarter(600), nextQuarter(1439)], [615, 600, 1425])
  })
})
