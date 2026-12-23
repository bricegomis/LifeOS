import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import {
  challengeItems, dayCards, daySummary, doneItems, freeSessionItems, momentAt, sportRoutineItems, supplementItems, taskItems, withMarks, quickSetAmount,
  sessionItems, type TodayChallenge, type TodaySession, type TodaySportRoutine, type TodaySupplement, type TodayTodo, type TodayTaskRoutine,
} from './today-items.ts'

const today = '2026-11-26'
const todo = (over: Partial<TodayTodo>): TodayTodo => ({
  id: 't', title: 'Todo', dueOn: today, durationMinutes: null, state: 'open', doneOn: null, isLate: false, checklist: [], projectTitle: null, ...over,
})
const routine = (over: Partial<TodayTaskRoutine>): TodayTaskRoutine => ({
  id: 'r', title: 'Routine', state: 'active', nextDueOn: today, isLate: false, streak: 0, doneToday: false, ...over,
})

describe('today: tasks', () => {
  it('keeps todos due today or late and those done today, and leaves the rest out', () => {
    const items = taskItems({ today, routines: [], todos: [
      todo({ id: 'a', dueOn: '2026-11-24', isLate: true, durationMinutes: 30 }),
      todo({ id: 'b', checklist: [{ done: true }, { done: false }], projectTitle: 'Chambre' }),
      todo({ id: 'c', dueOn: '2026-11-27' }),
      todo({ id: 'd', dueOn: null }),
      todo({ id: 'e', state: 'done', doneOn: today, dueOn: '2026-11-20' }),
      todo({ id: 'f', state: 'done', doneOn: '2026-11-25' }),
    ] })
    assert.deepEqual(items.map(i => [i.id, i.section, i.done]), [['a', 'late', false], ['b', 'journee', false], ['e', 'journee', true]])
    assert.deepEqual(items.map(i => i.sub), ['En retard de 2 jours', '1 étape sur 2', ''])
  })

  it('gives one short detail: what is late, else its time, its steps, its length, its project', () => {
    const sub = (over: Partial<TodayTodo>) => taskItems({ today, routines: [], todos: [todo(over)] })[0]!.sub
    assert.equal(sub({ dueOn: '2026-11-25', dueAt: '18:00:00' }), 'Prévu hier')
    assert.equal(sub({ dueAt: '18:30:00', durationMinutes: 10 }), 'À 18 h 30')
    assert.equal(sub({ durationMinutes: 75, projectTitle: 'Chambre' }), '1 h 15')
    assert.equal(sub({ projectTitle: 'Chambre' }), 'Chambre')
  })

  it('keeps household routines due today, late or done today', () => {
    const items = taskItems({ today, todos: [], routines: [
      routine({ id: 'a', nextDueOn: '2026-11-25', streak: 3 }),
      routine({ id: 'b' }),
      routine({ id: 'c', doneToday: true, nextDueOn: '2026-12-03' }),
      routine({ id: 'd', nextDueOn: '2026-11-28' }),
      routine({ id: 'e', state: 'paused', nextDueOn: null }),
    ] })
    assert.deepEqual(items.map(i => [i.id, i.section, i.done]), [['a', 'late', false], ['b', 'journee', false], ['c', 'journee', true]])
    assert.equal(items[0]!.sub, 'Prévue hier')
    const evening = taskItems({ today, todos: [], routines: [routine({ moment: 'soir', at: '20:00:00' }), routine({ moment: 'soir' }), routine({ streak: 3 })] })
    assert.deepEqual(evening.map(i => i.sub), ['Ce soir à 20 h', 'Ce soir', '3 fois de suite'])
  })
})

describe('today: sport', () => {
  const report = (over: Partial<TodaySportRoutine>): TodaySportRoutine => ({
    routine: { id: 's', name: 'Gainage', lines: [1, 2, 3] }, plannedToday: true, completedToday: false, streak: 12, todaySessions: [], ...over,
  })

  it('shows routines planned today, with the pass in progress', () => {
    const items = sportRoutineItems([
      report({}),
      report({ routine: { id: 'p', name: 'Mobilité', lines: [1] }, streak: 0, todaySessions: [{ finished: false, exercisesDone: 2, exercisesTotal: 5 }] }),
      report({ routine: { id: 'n', name: 'Repos', lines: [] }, plannedToday: false }),
      report({ routine: { id: 'd', name: 'Faite', lines: [1] }, completedToday: true }),
    ])
    assert.deepEqual(items.map(i => [i.id, i.done, i.inProgress]), [['s', false, false], ['p', false, true], ['d', true, false]])
    assert.equal(items[0]!.sub, '3 exercices')
    assert.equal(items[1]!.sub, '2 exercices sur 5')
    assert.equal(items[0]!.link, '/sports/routine/s')
  })

  it('shows challenges with today’s progress; reached ones are done', () => {
    const challenge = (over: Partial<TodayChallenge>): TodayChallenge => ({
      challenge: { id: 'c', name: 'Pompes', unit: 'reps', isActive: true }, todayTotal: 40, todayTarget: 100, reachedToday: false, streak: 12, todayEntries: [], ...over,
    })
    assert.deepEqual(challengeItems([challenge({ pausedSince: '2026-11-20' })]), [])
    assert.match(challengeItems([challenge({ week: { total: 12, target: 35 } })])[0]!.sub!, /semaine 12 \/ 35$/)
    const items = challengeItems([challenge({}), challenge({ challenge: { id: 'm', name: 'Planche', unit: 'minutes', isActive: true }, todayTotal: 6, todayTarget: 5, reachedToday: true, streak: 0 })])
    assert.equal(items[0]!.sub, '40 / 100 rép. aujourd’hui · série 12 j')
    assert.equal(items[0]!.percent, 40)
    assert.deepEqual(items[0]!.steps, [10, 20, 25])
    assert.deepEqual([items[1]!.done, items[1]!.total, items[1]!.target, items[1]!.doneTitle], [true, 6, 5, 'Planche, 6 min'])
    assert.equal(items[1]!.percent, 100)
  })
})

describe('today: supplements and cards', () => {
  const supplement = (over: Partial<TodaySupplement>): TodaySupplement => ({
    id: 's', name: 'Zinc', dose: 1, unit: 'gelule', moment: 'soir', isStopped: false, status: { active: true }, takenToday: false, ...over,
  })

  it('keeps active supplements, those of later apart, and those just ticked in their place', () => {
    const items = supplementItems([
      supplement({ id: 'z' }),
      supplement({ id: 'o', name: 'Oméga-3', dose: 2, moment: 'matin' }),
      supplement({ id: 'd', name: 'D3', unit: 'goutte', moment: 'matin', takenToday: true }),
      supplement({ id: 'c', moment: 'choix' }),
      supplement({ id: 'p', status: { active: false } }),
      supplement({ id: 'x', isStopped: true }),
    ])
    assert.deepEqual(items.map(i => i.id), ['z', 'o', 'd', 'c'])
    assert.equal(items[1]!.sub, '2 gélules')
    const groups = (now: 'matin' | 'soir', kept?: Set<string>) => dayCards(items, now, kept).supplements.map(g => [g.label, g.items.map(i => i.id)])
    assert.deepEqual(groups('matin'), [['À prendre', ['o', 'c']], ['Ce soir', ['z']]])
    assert.deepEqual(groups('soir'), [['À prendre', ['z', 'o', 'c']]])
    assert.deepEqual(groups('matin', new Set(['supplement-d'])), [['À prendre', ['o', 'd', 'c']], ['Ce soir', ['z']]])
    assert.deepEqual(doneItems(items).map(i => i.id), ['d'])
  })

  it('puts what is late apart and summarises the day', () => {
    const items = [
      ...supplementItems([supplement({})]),
      ...taskItems({ today, todos: [todo({ id: 'l', dueOn: '2026-11-20' }), todo({ id: 'k', state: 'done', doneOn: today })], routines: [] }),
    ]
    const cards = dayCards(items, 'matin')
    assert.deepEqual([cards.late.map(i => i.id), cards.todo], [['l'], []])
    assert.deepEqual(daySummary(items), { open: 2, done: 1, percent: 33, text: 'Encore 2 choses à faire' })
    assert.equal(daySummary(items.slice(2)).text, 'Tout est fait pour aujourd’hui')
    assert.equal(daySummary([]).text, 'Rien de prévu aujourd’hui')
  })

  it('tells the moment of the day', () => {
    assert.deepEqual(['07:30', '11:00', '15:10', '21:00'].map(momentAt), ['matin', 'midi', 'journee', 'soir'])
  })

  it('shows a tick at once, before the server answers', () => {
    const items = supplementItems([
      { id: 'a', name: 'D3', dose: 1, unit: 'gelule', moment: 'matin', isStopped: false, status: { active: true }, takenToday: false },
      { id: 'b', name: 'Oméga 3', dose: 1, unit: 'gelule', moment: 'matin', isStopped: false, status: { active: true }, takenToday: true },
    ])
    assert.equal(withMarks(items, new Map()), items)
    const marked = withMarks(items, new Map([['supplement-a', true], ['supplement-b', false]]))
    assert.deepEqual(marked.map(item => item.done), [true, false])
    assert.deepEqual(doneItems(marked).map(item => item.id), ['a'])
    assert.equal(items[0]!.done, false)
  })

  it('offers the day’s last set again, else the middle proposed amount', () => {
    assert.equal(quickSetAmount({ steps: [10, 20, 25] }), 20)
    assert.equal(quickSetAmount({ steps: [5, 10] }), 5)
    assert.equal(quickSetAmount({ steps: [10, 20, 25], lastQuantity: 15 }), 15)
    assert.equal(quickSetAmount({}), 1)
  })

  it('orders todos and routines as the day goes', () => {
    const tasks = taskItems({ today, todos: [todo({ id: 't' }), todo({ id: 'h', dueAt: '15:00:00' })], routines: [
      { id: 'm', title: 'Plantes', state: 'active', nextDueOn: today, isLate: false, streak: 0, doneToday: false, moment: 'matin' },
      { id: 'n', title: 'Draps', state: 'active', nextDueOn: today, isLate: false, streak: 0, doneToday: false, moment: null },
      { id: 'l', title: 'Poubelles', state: 'active', nextDueOn: '2026-11-20', isLate: true, streak: 0, doneToday: false, moment: 'soir' },
    ] })
    const sport = sportRoutineItems([
      { routine: { id: 'r', name: 'Étirements', lines: [1], moment: 'soir' }, plannedToday: true, completedToday: false, streak: 0, todaySessions: [] },
    ])
    const cards = dayCards([...tasks, ...sport], 'matin')
    assert.deepEqual([cards.late, cards.todo, cards.sportRoutines].map(list => list.map(i => i.id)), [['l'], ['m', 'h', 't', 'n'], ['r']])
    assert.equal(sport[0]!.sub, '1 exercice · ce soir')
  })
})

describe('today: sport sessions of the Semainier (ADR 0036)', () => {
  const session = (over: Partial<TodaySession>): TodaySession => ({
    id: 's', date: today, start: '18:30:00', end: '19:15:00', durationMinutes: 45, sport: 'running', sportLabel: 'Course',
    templateName: null, routineName: null, distanceKm: null, state: 'planned', doneBy: null, doneSession: null, ...over,
  })

  it('puts the sessions to validate first, today\'s in their moment, done ones ticked', () => {
    const items = sessionItems([
      session({ id: 'e', templateName: 'Footing 45', distanceKm: 7.5 }),
      session({ id: 'v', date: '2026-11-24', start: '12:00:00', end: '13:00:00', durationMinutes: 60, sport: 'crossfit', sportLabel: 'Crossfit', state: 'tovalidate' }),
      session({ id: 'g', start: '07:00:00', end: '07:30:00', durationMinutes: 30, sport: 'cycling', sportLabel: 'Vélo', state: 'done', doneBy: 'garmin',
        doneSession: { id: 'x', sport: 'cycling', sportLabel: 'Vélo', durationMinutes: 28, distanceKm: 9.2, source: 'garmin' } }),
      session({ id: 'h', start: '12:00:00', end: '12:45:00', state: 'done', doneBy: 'hand',
        doneSession: { id: 'y', sport: 'running', sportLabel: 'Course', durationMinutes: 45, distanceKm: null, source: 'manual' } }),
      session({ id: 'r', routineName: 'Gainage', sport: 'bodyweight', sportLabel: 'Renforcement', start: '20:00:00', end: '20:15:00', durationMinutes: 15,
        state: 'done', doneBy: 'routine' }),
      session({ id: 'n', state: 'notdone' }),
      session({ id: 'p', state: 'pending' }),
      session({ id: 'f', date: '2026-11-27' }),
    ], today)
    assert.deepEqual(items.map(i => [i.id, i.section, i.title, i.done ? i.doneTitle : i.sub, i.done]), [
      ['v', 'validate', 'Crossfit', '1 h à 12 h', false],
      ['g', 'matin', 'Vélo', 'Vélo, 28 min', true],
      ['h', 'midi', 'Course', 'Course, 45 min', true],
      ['e', 'soir', 'Footing 45', 'À 18 h 30 · 45 min · 7,5 km', false],
      ['r', 'soir', 'Gainage', undefined, true],
    ])
    assert.equal(items[1]!.link, '/sports/session/x')
    assert.deepEqual(items.map(i => [i.byHand, i.createdSessionId ?? null]), [[false, null], [false, null], [true, 'y'], [false, null], [false, null]])
    const cards = dayCards(items, 'matin')
    assert.deepEqual([cards.validate, cards.sessions].map(list => list.map(i => i.id)), [['v'], ['e']])
  })

  it('names the day of a session to validate', () => {
    const day = (date: string) => sessionItems([session({ date, state: 'tovalidate', distanceKm: 5 })], today)[0]!
    assert.deepEqual(['2026-11-25', '2026-11-24', '2026-11-20', '2026-11-19'].map(d => day(d).day), ['d’hier', 'de mardi', 'de vendredi', 'du 19 nov.'])
    assert.equal(day('2026-11-25').sub, '5 km à 18 h 30')
  })

  it('adds the sessions done without having been planned', () => {
    const planned = [session({ state: 'done', doneBy: 'garmin', doneSession: { id: 'x', sport: 'running', sportLabel: 'Course', durationMinutes: 40, distanceKm: 6, source: 'garmin' } })]
    const items = freeSessionItems([{ id: 'x', sport: 'running', sportLabel: 'Course', durationMinutes: 40 }, { id: 'y', sport: 'walking', sportLabel: 'Marche', durationMinutes: 62 }], planned)
    assert.deepEqual(items.map(i => [i.doneTitle, i.link, i.done]), [['Marche, 1 h 02', '/sports/session/y', true]])
  })

  it('shows the sport really done when Garmin took over', () => {
    const [item] = sessionItems([session({ state: 'done', doneBy: 'garmin',
      doneSession: { id: 'x', sport: 'crossfit', sportLabel: 'Crossfit', durationMinutes: 40, distanceKm: null, source: 'garmin' } })], today)
    assert.deepEqual([item!.title, item!.doneTitle], ['Crossfit', 'Crossfit, 40 min'])
  })
})
