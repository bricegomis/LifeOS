import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { portionSummary, suggestedForLabel } from './recipe-suggestions.ts'

describe('recipe suggestions', () => {
  it('names who a suggestion is for', () => {
    assert.equal(suggestedForLabel(null), '')
    assert.equal(suggestedForLabel({ for: [] }), '')
    assert.equal(suggestedForLabel({ for: [{ id: '1', name: 'Moi' }] }), 'Pour Moi')
    assert.equal(suggestedForLabel({ for: [{ id: '1', name: 'Moi' }, { id: '2', name: 'Mia' }, { id: '3', name: 'Léo' }] }), 'Pour Moi, Mia et Léo')
  })

  it('sums up calories and proteins per portion', () => {
    const cell = (label: string, perPortion: number, partial = false) => ({ label, unit: '', perPortion, partial })
    assert.equal(portionSummary([cell('Calories', 519.6), cell('Protéines', 24.2, true)]), '520 kcal · ≈ 24 g de protéines par portion')
    assert.equal(portionSummary([cell('Calories', 0), cell('Protéines', 0)]), '')
  })
})
