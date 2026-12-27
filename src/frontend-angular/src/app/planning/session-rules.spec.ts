import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import type { ExtraSessionDto, PlannedSessionDto, PlannerGoalDto, SportChoice } from './planning.models'
import {
  applyKind, createdByHand, dayNote, discomfortText, durationChoices, extraMeta, extraRange, extraSlot, extraSourceLabel, extraTitle, goalLine, isDraggable, lanes, parisMinutes, sessionDraft, sessionMeta, sessionRequest,
  sessionSlot, sessionTitle,
} from './session-rules.ts'

function session(overrides: Partial<PlannedSessionDto> = {}): PlannedSessionDto {
  return {
    id: 's1', date: '2026-12-12', start: '10:00:00', end: '10:45:00', durationMinutes: 45, sport: 'running', sportLabel: 'Course',
    templateId: null, templateName: null, routineId: null, routineName: null, distanceKm: null, note: null, remindMinutesBefore: null,
    state: 'planned', doneBy: null, doneSession: null, notDoneReason: null, proposalId: null, refuseReason: null, mealOverlaps: [], workday: null,
    ...overrides,
  }
}

const SPORTS: SportChoice[] = [
  { code: 'running', label: 'Course', hasDistance: true },
  { code: 'crossfit', label: 'HIIT / Crossfit', hasDistance: false },
  { code: 'bodyweight', label: 'Renforcement', hasDistance: false },
  { code: 'walking', label: 'Marche', hasDistance: true },
]

describe('session blocks (ADR 0036)', () => {
  it('reads an instant in Paris time, whatever its offset', () => {
    assert.equal(parisMinutes('2026-12-12T09:03:00Z'), 10 * 60 + 3)
    assert.equal(parisMinutes('2026-07-01T10:30:00+02:00'), 10 * 60 + 30)
  })

  it('sits at the done session real time when Garmin took over, with its sport', () => {
    const done = session({
      state: 'done', doneBy: 'garmin', templateName: 'Footing 45 min',
      doneSession: { id: 'd1', sport: 'crossfit', sportLabel: 'HIIT / Crossfit', startedAt: '2026-12-12T11:15:00+01:00', endedAt: '2026-12-12T12:07:00+01:00',
        durationMinutes: 52, distanceKm: null, source: 'garmin' },
    })
    assert.deepEqual(sessionSlot(done), { start: 11 * 60 + 15, duration: 52 })
    assert.equal(sessionTitle(done), 'HIIT / Crossfit')
    assert.equal(sessionMeta(done), 'Garmin · 52 min · prévu : Course')
  })

  it('keeps the plan when nothing validated it, and says its state', () => {
    const planned = session({ templateName: 'Footing', distanceKm: 8.25 })
    assert.deepEqual(sessionSlot(planned), { start: 600, duration: 45 })
    assert.equal(sessionTitle(planned), 'Footing')
    assert.equal(sessionMeta(planned), 'Prévue · Course · 8,3 km')
    assert.equal(sessionMeta({ ...planned, note: 'Allure lente' }), 'Prévue · Course · 8,3 km')
    assert.equal(sessionMeta({ ...planned, note: 'Allure lente' }, true), 'Prévue · Course · 8,3 km · Allure lente')
    assert.equal(sessionMeta(session({ state: 'notdone', notDoneReason: 'trop fatigué' })), 'Pas faite · trop fatigué')
    assert.equal(sessionMeta(session({ state: 'done', doneBy: 'hand' })), 'À la main')
  })

  it('lets only what is still a plan be dragged', () => {
    assert.equal(isDraggable(session()), true)
    assert.equal(isDraggable(session({ state: 'pending' })), true)
    assert.equal(isDraggable(session({ state: 'tovalidate' })), true)
    assert.equal(isDraggable(session({ state: 'done' })), false)
    assert.equal(isDraggable(session({ state: 'notdone' })), false)
  })

  it('puts overlapping blocks side by side, and a lone block alone', () => {
    const result = lanes([
      { id: 'meal', start: 750, duration: 60 },
      { id: 'run', start: 735, duration: 45 },
      { id: 'late', start: 800, duration: 30 },
      { id: 'evening', start: 1110, duration: 60 },
    ])
    assert.deepEqual(result.get('run'), { col: 0, cols: 2 })
    assert.deepEqual(result.get('meal'), { col: 1, cols: 2 })
    assert.deepEqual(result.get('late'), { col: 0, cols: 2 })
    assert.deepEqual(result.get('evening'), { col: 0, cols: 1 })
  })

  it('notes the proposed sessions of a day, else those to validate', () => {
    assert.equal(dayNote([session({ state: 'pending' }), session({ state: 'pending' }), session({ state: 'tovalidate' })]), '2 proposées')
    assert.equal(dayNote([session({ state: 'tovalidate' })]), 'À valider')
    assert.equal(dayNote([session()]), '')
  })

  it('sums the discomfort of a day: zones and the highest intensity', () => {
    assert.equal(discomfortText([
      { date: '2026-12-10', sessionId: 'a', sportLabel: 'HIIT', zoneLabels: ['Cuisses', 'Fessiers'], maxIntensity: 8, preventedTraining: true, note: null },
      { date: '2026-12-10', sessionId: 'b', sportLabel: 'Course', zoneLabels: ['Cuisses'], maxIntensity: 5, preventedTraining: false, note: null },
    ]), 'cuisses, fessiers 8')
    assert.equal(discomfortText([]), '')
  })
})

describe('goals strip', () => {
  const goal = (overrides: Partial<PlannerGoalDto>): PlannerGoalDto => ({
    goalId: 'g', label: 'Course', kind: 'sport', unit: null, target: 3, achieved: 1, planned: 1, proposed: 0, reached: false, partial: false, ...overrides,
  })

  it('counts sessions done, planned, proposed and missing', () => {
    const line = goalLine(goal({}))
    assert.equal(line.value, '1 / 3')
    assert.equal(line.sub, '1 prévue · il en manque 1')
    assert.equal(line.donePct, 33)
    assert.equal(line.planPct, 33)
    assert.equal(line.missing, true)
  })

  it('shows a volume in its unit', () => {
    const line = goalLine(goal({ kind: 'volume', unit: 'km', target: 31.5, achieved: 8.2, planned: 10, proposed: 13.3 }))
    assert.equal(line.value, '8,2 / 31,5 km')
    assert.equal(line.sub, '10 km prévus · 13,3 km proposés')
    assert.equal(line.missing, false)
    assert.equal(goalLine(goal({ kind: 'volume', unit: 'hours', target: 3, achieved: 3, planned: 0, reached: true })).sub, 'atteint')
  })
})

describe('session window', () => {
  it('starts a new session as a run, at the slot clicked', () => {
    const draft = sessionDraft(null, '2026-12-14', 18 * 60 + 30, 45)
    assert.deepEqual(sessionRequest(draft, SPORTS), {
      date: '2026-12-14', start: '18:30:00', durationMinutes: 45, sport: 'running', templateId: null, routineId: null, distanceKm: null,
      note: null, remindMinutesBefore: null,
    })
  })

  it('copies a template, and a routine keeps a fitting sport without distance', () => {
    const draft = sessionDraft(null, '2026-12-14', 600, 45)
    applyKind(draft, 'template', [{ id: 't1', name: 'Sortie longue', sport: 'running', durationMinutes: 70, distanceKm: 14.5 }], [])
    assert.equal(draft.duration, 75)
    assert.equal(draft.distance, '14.5')
    applyKind(draft, 'routine', [], [{ id: 'r1' }])
    const request = sessionRequest({ ...draft, remind: '15' }, SPORTS)
    assert.ok(typeof request !== 'string')
    assert.equal(request.sport, 'bodyweight')
    assert.equal(request.routineId, 'r1')
    assert.equal(request.templateId, null)
    assert.equal(request.distanceKm, null)
    assert.equal(request.remindMinutesBefore, 15)
  })

  it('refuses a time off the quarter hours or past 21:00, and a wrong distance', () => {
    const draft = sessionDraft(null, '2026-12-14', 600, 45)
    assert.match(sessionRequest({ ...draft, start: '10:10' }, SPORTS) as string, /quart d’heure/)
    assert.match(sessionRequest({ ...draft, start: '20:30' }, SPORTS) as string, /21:00/)
    assert.match(sessionRequest({ ...draft, distance: 'loin' }, SPORTS) as string, /distance/)
    assert.equal((sessionRequest({ ...draft, distance: '8,5' }, SPORTS) as { distanceKm: number }).distanceKm, 8.5)
  })

  it('reopens a planned session as it is', () => {
    const draft = sessionDraft(session({ routineId: 'r1', routineName: 'Gainage', sport: 'bodyweight', remindMinutesBefore: 0 }), '', 0, 0)
    assert.equal(draft.kind, 'routine')
    assert.equal(draft.remind, '0')
    assert.equal(draft.start, '10:00')
  })

  it('offers durations by quarter hours, keeping a longer one', () => {
    assert.equal(durationChoices(45).length, 16)
    assert.equal(durationChoices(300).at(-1)!.label, '5 h')
    assert.equal(durationChoices(75).find(d => d.value === 75)!.label, '1 h 15')
  })
})

describe('undoing « Faite »', () => {
  const done = (source: string) => ({ id: 'd9', sport: 'running', sportLabel: 'Course', startedAt: '2026-12-12T10:00:00+01:00',
    endedAt: '2026-12-12T10:45:00+01:00', durationMinutes: 45, distanceKm: null, source })

  it('removes the done session « Faite » created, never one Garmin or the user brought', () => {
    assert.equal(createdByHand(session({ state: 'done', doneBy: 'hand', doneSession: done('manual') })), 'd9')
    assert.equal(createdByHand(session({ state: 'done', doneBy: 'hand', doneSession: done('garmin') })), null)
    assert.equal(createdByHand(session({ state: 'done', doneBy: 'session', doneSession: done('manual') })), null)
    assert.equal(createdByHand(session({ state: 'done', doneBy: 'hand', routineId: 'r1' })), null)
  })
})

function extra(overrides: Partial<ExtraSessionDto> = {}): ExtraSessionDto {
  return {
    id: 'x1', date: '2026-12-17', startedAt: '2026-12-17T08:14:00+01:00', endedAt: '2026-12-17T08:35:00+01:00', sport: 'running', sportLabel: 'Course',
    templateName: null, durationMinutes: 21, distanceKm: 3.44, source: 'garmin', ...overrides,
  }
}

describe('done sessions not planned, « en plus »', () => {
  it('sits at its real Paris time with its sport, duration, distance and source', () => {
    const run = extra()
    assert.deepEqual(extraSlot(run), { start: 8 * 60 + 14, duration: 21 })
    assert.equal(extraRange(run), '8:14 – 8:35')
    assert.equal(extraTitle(run), 'Course')
    assert.equal(extraMeta(run), 'En plus · 21 min · 3,44 km · Garmin')
  })

  it('reads the time in Paris whatever the instant\'s offset, and names a typed session', () => {
    const typed = extra({ startedAt: '2026-12-17T07:14:00Z', source: 'manual', distanceKm: null, templateName: 'Footing 20' })
    assert.equal(extraSlot(typed).start, 8 * 60 + 14)
    assert.equal(extraTitle(typed), 'Footing 20')
    assert.equal(extraSourceLabel(typed), 'Manuelle')
    assert.equal(extraMeta(typed), 'En plus · 21 min · Manuelle')
  })

  it('keeps several sessions of one day apart, each at its own time', () => {
    const morning = extraSlot(extra()), noon = extraSlot(extra({ id: 'x2', startedAt: '2026-12-17T12:00:00+01:00', durationMinutes: 30 }))
    assert.ok(noon.start >= morning.start + morning.duration)
  })

  it('clamps to the calendar and shows the real times when it crosses midnight', () => {
    const late = extra({ startedAt: '2026-12-17T23:30:00+01:00', endedAt: '2026-12-18T00:30:00+01:00', durationMinutes: 60 })
    assert.deepEqual(extraSlot(late), { start: 21 * 60 - 15, duration: 15 })
    assert.equal(extraRange(late), '23:30 – 0:30 (+1 j)')
    const early = extra({ startedAt: '2026-12-17T05:00:00+01:00', durationMinutes: 90 })
    assert.deepEqual(extraSlot(early), { start: 6 * 60, duration: 30 })
    const evening = extra({ startedAt: '2026-12-17T20:00:00+01:00', durationMinutes: 90 })
    assert.deepEqual(extraSlot(evening), { start: 20 * 60, duration: 60 })
  })
})
