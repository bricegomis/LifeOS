import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { dishSummary, suggestedForLabel } from './recipe-suggestions.ts'

describe('recipe suggestions', () => {
  it('names who a suggestion is for', () => {
    assert.equal(suggestedForLabel(null), '')
    assert.equal(suggestedForLabel({ for: [] }), '')
    assert.equal(suggestedForLabel({ for: [{ id: '1', name: 'Moi' }] }), 'Pour Moi')
    assert.equal(suggestedForLabel({ for: [{ id: '1', name: 'Moi' }, { id: '2', name: 'Mia' }, { id: '3', name: 'Léo' }] }), 'Pour Moi, Mia et Léo')
  })

  it('sums up calories and proteins of the dish', () => {
    const cell = (label: string, value: number, partial = false) => ({ label, unit: '', value, partial })
    assert.equal(dishSummary([cell('Calories', 519.6), cell('Protéines', 24.2, true)]), '520 kcal · ≈ 24 g de protéines pour le plat')
    assert.equal(dishSummary([cell('Calories', 0), cell('Protéines', 0)]), '')
  })
})
