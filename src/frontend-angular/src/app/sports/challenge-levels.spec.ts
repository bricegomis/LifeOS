import assert from 'node:assert/strict'
import test from 'node:test'
import { parseLevels, weekLevel, weekSteps } from './challenge-levels.ts'
import type { ChallengeReportDto, ChallengeWeekDto } from './sports.models.ts'

const report = (week: Partial<ChallengeWeekDto> | null, unit = 'reps'): ChallengeReportDto => ({
  challenge: { id: 'c', name: 'Tractions', unit, dailyTarget: 5 },
  week: week && {
    monday: '2026-12-21', total: 12, target: 35, reached: false, level: 1, weeksWon: 0, nextWeekTarget: null, proposedTarget: null,
    levels: [{ target: 35, won: false }, { target: 45, won: false }], ...week,
  },
}) as unknown as ChallengeReportDto

test('les niveaux tapés sont triés, sans doublon ; autre chose que des entiers est refusé', () => {
  assert.deepEqual(parseLevels(' 45, 35;55 35 '), [35, 45, 55])
  assert.deepEqual(parseLevels(''), [])
  assert.equal(parseLevels('35, dix'), null)
  assert.equal(parseLevels('0, 10'), null)
  assert.equal(parseLevels('3.5'), null)
  assert.equal(parseLevels(Array.from({ length: 13 }, (_, i) => i + 1).join(',')), null)
})

test('les ajouts rapides sont le quart, la moitié et toute la part du jour', () => {
  assert.deepEqual(weekSteps(20), [5, 10, 20])
  assert.deepEqual(weekSteps(25), [5, 15, 25])
  assert.deepEqual(weekSteps(5), [2, 3, 5])
  assert.deepEqual(weekSteps(1), [1])
})

test('la semaine en cours dit ce qui reste, sans rien proposer', () => {
  const view = weekLevel(report({}))!
  assert.equal(view.title, 'Niveau 1 sur 2, cette semaine')
  assert.equal(view.message, 'encore 23')
  assert.equal(view.proposal, null)
  assert.equal(view.lower, null)
  assert.deepEqual(view.chips.map(chip => chip.current), [true, false])
  assert.equal(weekLevel(report(null)), null)
})

test('une semaine réussie propose le niveau suivant avec sa part du jour', () => {
  const view = weekLevel(report({ total: 40, reached: true, proposedTarget: 45 }))!
  assert.equal(view.percent, 100)
  assert.equal(view.message, 'Semaine réussie')
  assert.equal(view.proposal?.text, 'Tu as réussi une semaine à 35. Passer à 45, soit 7 par jour ?')
  assert.equal(view.proposal?.keep, 'Rester à 35')
})

test('un niveau accepté pour lundi se dit, et le niveau en dessous se propose', () => {
  assert.match(weekLevel(report({ nextWeekTarget: 45 }))!.upcoming, /dès lundi : 45 par semaine/)
  assert.equal(weekLevel(report({ target: 45, level: 2 }))!.lower, 35)
  assert.equal(weekLevel(report({ total: 5, target: 60 }, 'minutes'))!.message, 'encore 55 min')
})
