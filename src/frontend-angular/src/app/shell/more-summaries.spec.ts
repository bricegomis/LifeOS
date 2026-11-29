import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { moreSummaries } from './more-summaries.ts'

const supplement = (takenToday: boolean, active = true) => ({ isStopped: false, status: { active }, takenToday })

describe('more sheet summaries', () => {
  it('says what waits in health, budget, reading and films and series', () => {
    assert.deepEqual(moreSummaries([supplement(false), supplement(true), supplement(false, false)], 3, 2, 1),
      { health: '1 prise à faire', budget: '3 opérations à ranger', reading: '2 livres en cours', screen: '1 série en cours' })
    assert.deepEqual(moreSummaries([supplement(true)], 0, 0, 0),
      { health: 'Prises faites', budget: 'Tout est rangé', reading: 'Aucun livre en cours', screen: 'Aucune série en cours' })
    assert.equal(moreSummaries([], 1, 1, 2).health, 'Aucune prise aujourd’hui')
  })

  it('leaves a line empty when its read failed', () => {
    assert.deepEqual(moreSummaries(null, null, null, null), { health: '', budget: '', reading: '', screen: '' })
  })
})
