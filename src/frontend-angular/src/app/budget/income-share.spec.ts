import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { blockShowsShare, incomeShare, monthShare, OTHER_POSTES, plannedSummary, posteSlots, shareBar, shareParts, shareScale, UNCLASSIFIED } from './income-share.ts'
import type { BudgetLineDto, BudgetMonthDto } from './budget.models.ts'

const postes = [
  { name: 'Prêts', value: 1059.8 }, { name: 'Courses', value: 800 }, { name: 'Maison', value: 360 }, { name: 'Travaux', value: 250 },
  { name: 'Transport', value: 175 }, { name: 'Enfants', value: 170 }, { name: 'Sport', value: 160 }, { name: 'Santé', value: 108 },
  { name: 'Vide', value: 0 },
]

function line(category: string, kind: BudgetLineDto['kind'], planned: number, active = true): BudgetLineDto {
  return { id: category + kind + planned, name: category, category, kind, reduce: false, fromSupplements: false, showsMeals: false, notes: null, stoppedFrom: null,
    active, amount: null, planned, history: [] }
}

describe('postes on the income', () => {
  it('gives the six biggest postes their own colour and folds the others', () => {
    const slots = posteSlots(postes)
    assert.equal(slots.get('Prêts'), 1)
    assert.equal(slots.get('Enfants'), 6)
    assert.equal(slots.get('Sport'), 'other')
    assert.equal(slots.has('Vide'), false)
    const parts = shareParts(postes, slots, 50)
    assert.deepEqual(parts.map(p => p.name), ['Prêts', 'Courses', 'Maison', 'Travaux', 'Transport', 'Enfants', OTHER_POSTES, UNCLASSIFIED])
    assert.equal(parts[6]!.value, 268)
    assert.deepEqual(parts[6]!.members, ['Sport', 'Santé'])
  })

  it('keeps the colour order in a real bar and folds a poste unknown to the planned one', () => {
    const slots = posteSlots(postes)
    const parts = shareParts([{ name: 'Courses', value: 300 }, { name: 'Prêts', value: 1059.8 }, { name: 'Imprévu', value: 20 }], slots)
    assert.deepEqual(parts.map(p => p.name), ['Prêts', 'Courses', OTHER_POSTES])
  })

  it('places the income mark and measures what goes past it', () => {
    const parts = shareParts(postes, posteSlots(postes))
    const total = 3082.8
    const bar = shareBar('Prévu', parts, 2950, shareScale(2950, total))
    assert.equal(Math.round(bar.over * 10) / 10, 132.8)
    assert.equal(Math.round(bar.incomePercent * 10) / 10, 95.7)
    assert.equal(Math.round(bar.blocks.at(-1)!.startPercent + bar.blocks.at(-1)!.widthPercent), 100)
    const under = shareBar('Prévu', parts, 4000, shareScale(4000, total))
    assert.equal(under.incomePercent, 100)
    assert.equal(under.overPercent, 0)
    assert.ok(under.over < 0)
  })

  it('writes the share of the income, and hides a block text that is narrow or crossed by the mark', () => {
    assert.equal(incomeShare(800, 2950), '27\u00a0%')
    assert.equal(incomeShare(800, 0), '')
    const bar = shareBar('Prévu', shareParts(postes, posteSlots(postes)), 2950, 3082.8)
    assert.equal(blockShowsShare(bar.blocks[0]!, bar, 1200), true)
    assert.equal(blockShowsShare(bar.blocks[5]!, bar, 320), false)
    const last = bar.blocks.at(-1)!
    assert.equal(blockShowsShare({ ...last, startPercent: bar.incomePercent - 1 }, bar, 320), false)
  })

  it('sums the planned month of the active lines', () => {
    const s = plannedSummary([line('Revenus', 'income', 2950), line('Prêts', 'fixed', 1000), line('Prêts', 'fixed', 59.8), line('Courses', 'envelope', 800),
      line('Extras', 'extra', 0), line('Hors budget', 'off', 0), line('Ancien', 'fixed', 99, false)])
    assert.equal(s.income, 2950)
    assert.equal(s.fixed, 1059.8)
    assert.equal(s.envelopes, 800)
    assert.equal(s.expenses, 1859.8)
    assert.deepEqual(s.postes, [{ name: 'Prêts', value: 1059.8 }, { name: 'Courses', value: 800 }])
  })

  it('draws the planned and real bars of a month on one scale, unclassified operations in the real one', () => {
    const month = { status: 'past', plannedIncome: 2950, unclassifiedTotal: -353.17,
      categories: [{ category: 'Prêts', planned: 1059.8, real: 1059.8, lines: [] }, { category: 'Courses', planned: 800, real: 362.24, lines: [] },
        { category: 'Travaux', planned: 250, real: -10, lines: [] }] } as unknown as BudgetMonthDto
    const share = monthShare(month)
    assert.deepEqual(share.bars.map(b => b.label), ['Prévu', 'Réel'])
    assert.deepEqual(share.bars[1]!.blocks.map(b => b.name), ['Prêts', 'Courses', UNCLASSIFIED])
    assert.equal(share.bars[0]!.incomePercent, 100)
    assert.equal(monthShare({ ...month, status: 'future' }).bars.length, 1)
  })
})
