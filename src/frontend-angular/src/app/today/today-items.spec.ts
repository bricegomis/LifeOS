import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import {
  challengeItems, daySummary, doneItems, mealItems, openSections, sportRoutineItems, supplementItems, taskItems, withMarks, quickSetAmount,
  sessionItems, type TodayChallenge, type TodayMeal, type TodaySession, type TodaySportRoutine, type TodaySupplement, type TodayTodo, type TodayTaskRoutine,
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
    assert.equal(items[0]!.sub, 'Todo · en retard de 2 jours · 30 min')
    assert.equal(items[1]!.sub, 'Todo · checklist 1/2 · Chambre')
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
    assert.equal(items[0]!.sub, 'Routine du foyer · prévue hier · série 3')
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
    assert.equal(items[0]!.sub, '3 exercices · série 12 j')
    assert.equal(items[1]!.sub, 'Passage en cours · 2/5 exercices')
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
    assert.equal(items[1]!.done, true)
    assert.equal(items[1]!.percent, 100)
  })
})

describe('today: supplements and sections', () => {
  const supplement = (over: Partial<TodaySupplement>): TodaySupplement => ({
    id: 's', name: 'Zinc', dose: 1, unit: 'gelule', moment: 'soir', isStopped: false, status: { active: true }, takenToday: false, ...over,
  })

  it('keeps active supplements and puts the open ones in their moment of the day', () => {
    const items = supplementItems([
      supplement({ id: 'z' }),
      supplement({ id: 'o', name: 'Oméga-3', dose: 2, moment: 'matin' }),
      supplement({ id: 'd', name: 'D3', unit: 'goutte', moment: 'matin', takenToday: true }),
      supplement({ id: 'p', status: { active: false } }),
      supplement({ id: 'x', isStopped: true }),
    ])
    assert.deepEqual(items.map(i => i.id), ['z', 'o', 'd'])
    assert.equal(items[1]!.sub, 'Complément · 2 gélules')
    const sections = openSections([...items, ...supplementItems([supplement({ id: 'c', moment: 'choix' })])])
    assert.deepEqual(sections.map(s => [s.key, s.groups[0]!.items.map(i => i.id)]), [['matin', ['o']], ['journee', ['c']], ['soir', ['z']]])
    assert.deepEqual(doneItems(items).map(i => i.id), ['d'])
  })

  it('orders sections and summarises the day', () => {
    const items = [
      ...supplementItems([supplement({})]),
      ...taskItems({ today, todos: [todo({ id: 'l', dueOn: '2026-11-20' }), todo({ id: 'k', state: 'done', doneOn: today })], routines: [] }),
    ]
    assert.deepEqual(openSections(items).map(s => s.key), ['late', 'soir'])
    assert.deepEqual(daySummary(items), { open: 2, done: 1, percent: 33, text: '2 à faire, 1 fait' })
    assert.equal(daySummary([]).text, 'rien de prévu')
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

  it('puts routines in their moment, the others in « Dans la journée »', () => {
    const tasks = taskItems({ today, todos: [], routines: [
      { id: 'm', title: 'Plantes', state: 'active', nextDueOn: today, isLate: false, streak: 0, doneToday: false, moment: 'matin' },
      { id: 'n', title: 'Draps', state: 'active', nextDueOn: today, isLate: false, streak: 0, doneToday: false, moment: null },
      { id: 'l', title: 'Poubelles', state: 'active', nextDueOn: '2026-11-20', isLate: true, streak: 0, doneToday: false, moment: 'soir' },
    ] })
    const sport = sportRoutineItems([
      { routine: { id: 'r', name: 'Étirements', lines: [1], moment: 'soir' }, plannedToday: true, completedToday: false, streak: 0, todaySessions: [] },
    ])
    assert.deepEqual(openSections([...tasks, ...sport]).map(s => [s.key, s.groups[0]!.items.map(i => i.id)]),
      [['late', ['l']], ['matin', ['m']], ['journee', ['n']], ['soir', ['r']]])
  })
})

describe('today: meals (ADR 0035)', () => {
  const meal = (over: Partial<TodayMeal>): TodayMeal => ({
    id: 'm', date: today, moment: 'lunch', start: '12:30:00', end: '13:30:00', place: 'home', nothing: false, nothingNote: null,
    elements: [{ kind: 'dish', label: 'Lasagnes', text: null }, { kind: 'food', label: 'Clémentine', text: null, quantity: 3, unit: 'pièce' }], state: 'planned', eaten: false, ...over,
  })

  it('puts today\'s planned meals in their moment, ticked when eaten', () => {
    const items = mealItems([
      meal({ id: 'd', moment: 'dinner', start: '19:00:00', end: '20:00:00', elements: [{ kind: 'text', label: null, text: 'Soupe' }, { kind: 'choose', label: null, text: null }] }),
      meal({ id: 'l', eaten: true, place: 'work' }),
      meal({ id: 'b', moment: 'breakfast', start: '08:00:00', end: '08:30:00', nothing: true, nothingNote: 'hôtel', elements: [] }),
      meal({ id: 'p', state: 'pending' }),
      meal({ id: 't', date: '2026-11-27' }),
    ], today)
    assert.deepEqual(items.map(i => [i.id, i.section, i.title, i.sub, i.done]), [
      ['b', 'matin', 'Rien à prévoir : hôtel', 'Petit-déjeuner · 8 h · Maison', false],
      ['l', 'midi', 'Lasagnes, Clémentine\u00a0×\u00a03', 'Déjeuner · 12 h 30 · Travail', true],
      ['d', 'soir', 'Soupe, À choisir', 'Dîner · 19 h · Maison', false],
    ])
    assert.deepEqual([items[1]!.kind, items[1]!.start, items[1]!.end, items[1]!.link], ['meal', '12:30', '13:30', '/planning'])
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
    assert.deepEqual(items.map(i => [i.id, i.section, i.title, i.sub, i.done]), [
      ['v', 'validate', 'Crossfit', 'mar. 24 nov. · 12 h · 1 h', false],
      ['g', 'matin', 'Vélo', 'Faite · Garmin · 28 min · 9,2 km', true],
      ['h', 'midi', 'Course', 'Faite · à la main · 45 min', true],
      ['e', 'soir', 'Footing 45', 'Séance · 18 h 30 · 45 min · 7,5 km', false],
      ['r', 'soir', 'Gainage', 'Faite · passage de routine', true],
    ])
    assert.deepEqual(items.map(i => [i.byHand, i.createdSessionId ?? null]), [[false, null], [false, null], [true, 'y'], [false, null], [false, null]])
    assert.deepEqual(openSections(items).map(section => [section.key, section.label]), [['validate', 'À valider'], ['soir', 'Soir']])
    const lunch = sessionItems([session({ id: 'g', start: '12:15:00', end: '12:45:00' })], today)[0]!
    const meal = { ...lunch, key: 'meal-l', kind: 'meal' as const, id: 'l', start: '12:30' }
    const todo = { ...lunch, key: 'todo-t', kind: 'todo' as const, id: 't', start: undefined }
    assert.deepEqual(openSections([meal, todo, lunch])[0]!.groups[0]!.items.map(i => i.id), ['g', 't', 'l'])
  })

  it('shows the sport really done when Garmin took over', () => {
    const [item] = sessionItems([session({ state: 'done', doneBy: 'garmin',
      doneSession: { id: 'x', sport: 'crossfit', sportLabel: 'Crossfit', durationMinutes: 40, distanceKm: null, source: 'garmin' } })], today)
    assert.deepEqual([item!.title, item!.sport], ['Crossfit', 'crossfit'])
  })
})
