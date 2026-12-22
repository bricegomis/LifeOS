import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import type { RunningDistanceDto, RunningStandingDto, RunningStopDto } from './sports.models.ts'
import {
  activityBars, distanceRows, drawnWeeks, projection, recordLine, regularityLine, runningBars, shares, spikeLine, stepBars, stepGoals, stopsLine, vo2Band, vo2Rank,
} from './standing-rules.ts'

const today = '2026-12-22'
const steps: RunningStandingDto['steps'] = [
  { days: 28, reached: true, expectedOn: '2026-12-24' }, { days: 56, reached: true, expectedOn: '2027-01-21' }, { days: 84, reached: true, expectedOn: '2027-02-18' },
  { days: 182, reached: false, expectedOn: '2027-05-27' }, { days: 365, reached: false, expectedOn: '2027-11-26' },
]
const current = { from: '2026-11-26', to: today, days: 26 }
const record = { from: '2026-05-20', to: '2026-11-09', days: 173 }
const share = (percent: number, men: number, women: number) => ({ code: '', percent, men, women })
const distances: RunningDistanceDto[] = [
  { code: '5k', km: 5, runs: 111, firstOn: '2025-01-13', french: share(44, 58, 33) },
  { code: '10k', km: 10, runs: 1, firstOn: '2025-10-14', french: share(29, 42, 17) },
  { code: '15k', km: 15, runs: 0, firstOn: null, french: null },
  { code: 'half', km: 21.1, runs: 0, firstOn: null, french: share(11, 18, 4) },
]
const stop = (spike: boolean, reason: RunningStopDto['reason'] = null): RunningStopDto => ({
  lastRunOn: '2026-11-09', resumedOn: '2026-11-26', days: 17, reason, reasonLabel: null,
  spike: spike ? { date: '2026-11-01', distanceKm: 10.206, longestBeforeKm: 7.042, percent: 45 } : null,
})

describe('« Où j’en suis » (ADR 0045)', () => {
  it('fills the step in progress and keeps the steps already reached', () => {
    assert.deepEqual(stepBars({ current, steps }).map(s => [s.label, s.sub, s.percent]), [
      ['4 sem.', 'déjà atteint', 92], ['8 sem.', 'déjà atteint', 0], ['12 sem.', 'déjà atteint', 0], ['26 sem.', 'jamais', 0], ['1 an', 'jamais', 0]])
    assert.deepEqual(stepBars({ current: { ...current, days: 60 }, steps }).map(s => s.percent), [100, 100, 71, 0, 0])
    assert.deepEqual(stepBars({ current: null, steps }).map(s => s.percent), [0, 0, 0, 0, 0])
  })

  it('names the next step, then the first one never reached', () => {
    assert.deepEqual(stepGoals({ steps }, today), [
      { lead: 'Prochain palier', text: '4 semaines, jeudi 24 décembre' }, { lead: 'Jamais atteint', text: '26 semaines, le 27 mai 2027' }])
    assert.equal(stepGoals({ steps: steps.slice(3) }, today).length, 1)
    assert.deepEqual(stepGoals({ steps: steps.map(s => ({ ...s, expectedOn: null })) }, today), [])
  })

  it('says the record, and when the current stretch is the record', () => {
    assert.equal(recordLine({ current, record }), 'Ton record est de 24 semaines (mai à novembre 2026).')
    assert.equal(recordLine({ current: record, record }), 'C’est ton record.')
    assert.equal(recordLine({ current: null, record: { from: '2025-12-20', to: '2026-01-03', days: 14 } }), 'Ton record est de 2 semaines (décembre 2025 à janvier 2026).')
    assert.equal(recordLine({ current: null, record: null }), '')
  })

  it('shows what was run, the next distance and no French figure when none is solid', () => {
    assert.deepEqual(distanceRows({ distances, longestKm: 11.115 }).map(r => [r.mine, r.state, r.french]), [
      ['111 sorties, la première le 13 janvier 2025', 'done', 44], ['1 sortie, la première le 14 octobre 2025', 'done', 29],
      ['Ton prochain palier ; ta plus longue : 11,1 km', 'next', null], ['Pas encore', 'later', 11]])
    assert.equal(shares(distances, 'men'), '58, 42 et 18 %')
  })

  it('projects 10 % more at each step from the longest recent run', () => {
    assert.deepEqual(projection(8.2, 14, today), [
      { name: '10 km', when: 'février 2027' }, { name: '15 km', when: 'mars 2027' }, { name: 'Semi', when: 'mai 2027' }])
    assert.equal(projection(10, 14, today)[0]!.when, null)
    // Exactly one step away: no extra step from rounding.
    assert.equal(projection(10 / 1.1, 7, today)[0]!.when, 'décembre 2026')
  })

  it('draws the weeks since the first run and never calls the current week empty', () => {
    const weeks = ['2026-11-30', '2026-12-07', '2026-12-14', '2026-12-21'].map((monday, i) => ({ monday, km: i === 1 ? 10 : 0, runs: i === 1 ? 2 : 0 }))
    const drawn = drawnWeeks({ weeks, weeksCounted: 2 }, 52)
    assert.deepEqual(runningBars(drawn).map(b => [b.percent, b.empty]), [[100, false], [0, true], [0, false]])
    assert.equal(runningBars(drawn)[0]!.title, 'Semaine du 7 décembre 2026 : 10,0 km')
    assert.equal(regularityLine({ weeks, weeksCounted: 2, weeksRun: 1, weeklyRunnersPercent: 15 }),
      '15 % des Français courent au moins une fois par semaine. Toi, 1 semaine sur 2 depuis décembre 2026.')
  })

  it('tells what came before a stop as a hint, not a cause', () => {
    assert.equal(spikeLine(stop(true).spike, '2026-11-09'), 'Une semaine avant : 10,2 km, soit 45 % de plus que d’habitude')
    assert.equal(spikeLine(stop(true).spike, '2026-11-01'), 'Le dernier jour : 10,2 km, soit 45 % de plus que d’habitude')
    assert.equal(spikeLine(null, today), 'Pas de sortie inhabituelle juste avant')
    assert.match(stopsLine({ stops: [stop(true), stop(false)], spikeCount: 13 }), /^1 de tes 2 arrêts suit.* Mais il y a eu 13 sorties de ce genre en tout.*Note la raison/)
    assert.doesNotMatch(stopsLine({ stops: [stop(false, 'illness')], spikeCount: 0 }), /Note la raison/)
    assert.equal(stopsLine({ stops: [], spikeCount: 2 }), '')
  })

  it('places a VO2max in steps of 5 %', () => {
    assert.equal(vo2Rank({ percentile: 90.4 }), 'top 10 %')
    assert.equal(vo2Rank({ percentile: 82 }), 'top 20 %')
    assert.equal(vo2Rank({ percentile: 99.8 }), 'top 5 %')
    assert.equal(vo2Rank({ percentile: 43 }), 'mieux que 40 %')
    assert.equal(vo2Band({ sex: 'homme', ageFrom: 40, ageTo: 50 }), 'Hommes de 40 à 49 ans')
  })

  it('takes walking off the weeks when asked', () => {
    const activity = { weeklyMinutes: 150, weeks: [{ monday: '2026-12-14', minutes: 300, walkingMinutes: 200 }] }
    assert.deepEqual(activityBars(activity, true).bars.map(b => [b.percent, b.reached]), [[100, true]])
    assert.equal(activityBars(activity, true).line, 50)
    assert.deepEqual(activityBars(activity, false).bars.map(b => [b.percent, b.reached, b.title]), [[56, false, 'Semaine du 14 déc. : 1 h 40']])
  })
})
