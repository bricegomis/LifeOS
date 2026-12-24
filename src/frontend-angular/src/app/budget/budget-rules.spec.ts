import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { addMonths, cleanLabel, dayLabel, euro, lineDraftOf, lineRequest, monthLabel, monthlyOf, needsJudgement, parseAmount, ruleTextOf, stopLabel, withValidation, matchesFilter, mealWeekText, bulkRuleOf, lineGroups, movedCount } from './budget-rules.ts'
import type { BudgetLineDto, BudgetOperationDto, BudgetOperationListDto, OperationFilter } from './budget.models.ts'

describe('budget rules', () => {
  it('formats euros and months in French', () => {
    assert.equal(euro(800), '800 €')
    assert.equal(euro(-37, true), '−37 €')
    assert.equal(euro(2929.36, true).replace(/\s/g, ' '), '+2 929,36 €')
    assert.equal(addMonths('2026-11', 2), '2027-01')
    assert.equal(addMonths('2026-01', -1), '2025-12')
    assert.equal(monthLabel('2026-11'), 'Novembre 2026')
    assert.deepEqual([dayLabel('2026-10-29'), dayLabel('2026-10-29', '2026-12-24'), dayLabel('2025-10-29', '2026-12-24')], ['29 oct.', '29 oct.', '29 oct. 2025'])
  })

  it('says a line is stopped only once it no longer counts', () => {
    assert.equal(stopLabel({ active: false, stoppedFrom: '2026-11' }), 'Arrêtée depuis novembre 2026')
    assert.equal(stopLabel({ active: true, stoppedFrom: '2099-12' }), 'S’arrête en décembre 2099')
    assert.equal(stopLabel({ active: true, stoppedFrom: null }), null)
  })

  it('cleans bank labels and proposes a rule text', () => {
    assert.equal(cleanLabel('CARTE 29/10/26 LE PASSIONNE CB*5135'), 'LE PASSIONNE')
    assert.equal(cleanLabel('PRLV SEPA CROSSFIT CFLS'), 'CROSSFIT CFLS')
    assert.equal(ruleTextOf('VIR INST DUPONT A.'), 'DUPONT A.')
    assert.ok(needsJudgement('PRLV SEPA PayPal Europe S.a.r.l. et Cie'))
    assert.ok(!needsJudgement('CARTE 23/10/26 LECLERC REZE CB*1'))
  })

  it('parses amounts typed by hand', () => {
    assert.equal(parseAmount('1 234,50'), 1234.5)
    assert.equal(parseAmount('-18.5'), -18.5)
    assert.equal(parseAmount(''), null)
    assert.ok(Number.isNaN(parseAmount('abc') as number))
  })

  it('ticks an operation in place and counts what is left to validate', () => {
    const operation = (id: string, date: string): BudgetOperationDto => ({ id, date, postedOn: null, label: 'CARREFOUR', amount: -45, source: 'ofx', account: '1',
      lineId: 'l', lineName: 'Courses', spread: 1, classifiedBy: 'rule', ruleId: 'r', validated: false })
    const list: BudgetOperationListDto = { from: '2026-11-01', to: '2026-11-30', unclassifiedCount: 0, toValidateCount: 1, total: -90, accounts: [],
      operations: [operation('a', '2026-11-03'), operation('b', '2026-09-12')] }
    const ticked = withValidation(list, new Set(['a']), true)
    assert.deepEqual([ticked.toValidateCount, ticked.operations.map(o => o.validated)], [0, [true, false]])
    assert.equal(withValidation(ticked, new Set(['a']), true), ticked)
    assert.equal(withValidation(ticked, new Set(['a']), false).toValidateCount, 1)
    // A spread purchase made before the period is not among its count.
    assert.equal(withValidation(list, new Set(['b']), true).toValidateCount, 1)
    const both = withValidation({ ...list, from: null, to: null, toValidateCount: 2 }, new Set(['a', 'b']), true)
    assert.deepEqual([both.toValidateCount, both.operations.map(o => o.validated)], [0, [true, true]])
  })

  it('keeps under a chip only the rows that still belong there', () => {
    const operation = (more: Partial<BudgetOperationDto>): BudgetOperationDto => ({ id: 'a', date: '2026-11-03', postedOn: null, label: 'A', amount: -45, source: 'ofx',
      account: '1', lineId: 'l', lineName: 'Courses', spread: 1, classifiedBy: 'rule', ruleId: 'r', validated: false, ...more })
    const rows = [operation({}), operation({ validated: true }), operation({ lineId: null }), operation({ spread: 3, validated: true })]
    const kept = (filter: OperationFilter) => rows.map(o => matchesFilter(o, filter))
    assert.deepEqual(kept('all'), [true, true, true, true])
    assert.deepEqual(kept('tovalidate'), [true, false, false, false])
    assert.deepEqual(kept('unclassified'), [false, false, true, false])
    assert.deepEqual(kept('spread'), [false, false, false, true])
  })

  it('prepares the ranging of several operations at once', () => {
    const operation = (more: Partial<BudgetOperationDto>): BudgetOperationDto => ({ id: 'a', date: '2026-11-03', postedOn: null, label: 'PRLV NETFLIX', amount: -10, source: 'ofx',
      account: '1', lineId: null, lineName: null, spread: 1, classifiedBy: null, ruleId: null, validated: false, ...more })
    const line = (id: string, kind: BudgetLineDto['kind']) => ({ id, name: id, category: 'C', kind, active: true }) as BudgetLineDto
    const lines = [line('e', 'envelope'), line('i', 'income')]
    assert.deepEqual(lineGroups(lines, [operation({})]).flatMap(g => g.lines.map(l => l.id)), ['e'])
    assert.deepEqual(lineGroups(lines, [operation({ amount: 5 })]).flatMap(g => g.lines.map(l => l.id)), ['e', 'i'])
    assert.deepEqual(bulkRuleOf(' netflix ', [operation({})]), { make: true, text: 'NETFLIX', judgement: false })
    assert.equal(bulkRuleOf('ne', [operation({})]).make, false)
    assert.equal(bulkRuleOf('netflix', [operation({ lineId: 'e' })]).make, false)
    assert.deepEqual(bulkRuleOf('paypal', [operation({ label: 'PRLV PAYPAL' })]), { make: false, text: 'PAYPAL', judgement: true })
    assert.equal(movedCount([operation({}), operation({ lineId: 'e' }), operation({ lineId: 'i' })], 'e'), 1)
  })

  it('builds a line request and only sends a changed amount', () => {
    const draft = lineDraftOf(null, '2026-11')
    assert.equal(lineRequest(draft, null), 'Indique un nom.')
    Object.assign(draft, { name: 'Courses', category: 'Alimentation', amount: '800' })
    const created = lineRequest(draft, null)
    assert.ok(typeof created !== 'string')
    assert.deepEqual([created.amount, created.period, created.fromMonth], [800, 'month', null])
    Object.assign(draft, { amount: '300', period: 'year' })
    assert.equal(monthlyOf(draft), 25)

    const line: BudgetLineDto = { id: '1', name: 'Courses', category: 'Alimentation', kind: 'envelope', reduce: true, fromSupplements: false, showsMeals: false, notes: null,
      stoppedFrom: null, active: true, amount: { fromMonth: '2000-01', amount: 800, period: 'month', months: 1 }, planned: 800, history: [] }
    const same = lineRequest(lineDraftOf(line, '2026-11'), line)
    assert.ok(typeof same !== 'string')
    assert.equal(same.amount, null)
    const changed = lineRequest({ ...lineDraftOf(line, '2026-11'), amount: '600' }, line)
    assert.ok(typeof changed !== 'string')
    assert.deepEqual([changed.amount, changed.fromMonth], [600, '2026-11'])
    assert.equal(lineRequest({ ...lineDraftOf(null, '2026-11'), name: 'Salaire', kind: 'income' }, null) !== 'Indique le montant prévu.', true)
  })
})

describe('planned meals under an envelope', () => {
  it('says what is computed, estimated and missing', () => {
    const week = { from: '2026-12-28', to: '2027-01-03', computed: 22.47, estimated: 9.15, meals: 5, incomplete: 1 }
    assert.deepEqual(mealWeekText(week), { title: 'Repas prévus, semaine du 28 décembre', total: 'environ 31,62 €',
      split: '22,47 € calculés, 9,15 € estimés, 1 repas sans prix complet' })
    assert.equal(mealWeekText({ ...week, estimated: 0, incomplete: 0 }).total, '22,47 €')
    assert.equal(mealWeekText({ ...week, computed: 0, estimated: 0 }).total, 'sans prix')
  })
})
