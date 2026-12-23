import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import type { MealElementCostDto } from './planning.models'
import { costDetail, costOfElements, costText, elementAmount, splitText, sumCosts } from './meal-prices.ts'

const cost = (over: Partial<MealElementCostDto>): MealElementCostDto => ({ source: 'none', amount: null, unitPrice: null, perUnit: null, productName: null,
  storeName: null, usual: false, missingPrices: [], ...over })

describe('prices of the planned meals', () => {
  it('says « environ » as soon as something is estimated or missing', () => {
    assert.equal(costText({ total: 3.36, computed: 3.36, estimated: 0, unpriced: 0 }), '3,36 €')
    assert.equal(costText({ total: 3.71, computed: 3.36, estimated: 0.35, unpriced: 0 }), 'environ 3,71 €')
    assert.equal(costText({ total: 3.36, computed: 3.36, estimated: 0, unpriced: 1 }), 'environ 3,36 €')
    assert.equal(costText({ total: 0, computed: 0, estimated: 0, unpriced: 2 }), 'Sans prix')
    assert.equal(costText(null), '')
  })

  it('adds up a week and says how much is computed, estimated and missing', () => {
    const week = sumCosts([
      { cost: { total: 0.1, computed: 0.1, estimated: 0, unpriced: 0 } }, { cost: { total: 0.2, computed: 0.2, estimated: 0, unpriced: 0 } },
      { cost: { total: 1.5, computed: 0, estimated: 1.5, unpriced: 2 } }, { cost: null },
    ])
    assert.deepEqual([week.total, week.computed, week.meals, week.mealsUnpriced], [1.8, 0.3, 3, 1])
    assert.equal(splitText(week, week.mealsUnpriced), '0,30 € calculés, 1,50 € estimés, 1 repas sans prix complet')
  })

  it('explains each price', () => {
    const food = { kind: 'food', quantity: 150, unit: 'g', estimateNote: null }
    const computed = cost({ source: 'computed', amount: 0.39, unitPrice: 2.59, perUnit: 'kg', productName: 'Riz basmati', storeName: 'Biocoop', usual: true })
    assert.equal(costDetail(food, computed), '150 g × 2,59 €/kg · Riz basmati, Biocoop')
    assert.match(costDetail(food, { ...computed, usual: false }), /dernier prix noté/)
    assert.equal(costDetail({ ...food, kind: 'dish', share: 0.5, quantity: null, unit: null }, cost({ source: 'computed', amount: 2 })), 'La moitié du plat, au prix de ses ingrédients')
    const estimated = cost({ source: 'estimated', amount: 0.35, missingPrices: ['Riz'] })
    assert.equal(costDetail({ ...food, estimateNote: 'environ 80 g cru' }, estimated), 'environ 80 g cru · Il manque le prix de : Riz')
    assert.deepEqual([elementAmount(computed), elementAmount(estimated), elementAmount(cost({}))], ['0,39 €', '≈ 0,35 €', '–'])
    assert.deepEqual(costOfElements([computed, estimated, cost({}), null]), { total: 0.74, computed: 0.39, estimated: 0.35, unpriced: 1 })
  })
})
