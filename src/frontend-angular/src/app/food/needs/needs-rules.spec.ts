import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { clean, equipmentGroups, trialsByProfile, lastTrial, splitRules, stepCounts, stepSummary, trialText } from './needs-rules.ts'
import type { NeedRuleDto } from './needs.models.ts'

const rule = (subject: string, level: NeedRuleDto['level'], extra: Partial<NeedRuleDto> = {}): NeedRuleDto => ({
  id: subject, profileId: 'p', subject, level, detail: null, step: null, stepSince: null,
  trialsOfStep: 0, goodOfStep: 0, mildOfStep: 0, badOfStep: 0, journal: [], ...extra,
})

describe('needs rules', () => {
  it('puts reintroductions apart and groups the other needs by level', () => {
    const split = splitRules([rule('Lactose', 'limit'), rule('Gluten', 'avoid'), rule('Légumineuses', 'reintroduce'), rule('Caséine', 'limit')])
    assert.deepEqual(split.reintroduce.map(r => r.subject), ['Légumineuses'])
    assert.deepEqual(split.groups.map(g => [g.label, g.rules.map(r => r.subject)]), [['Éviter', ['Gluten']], ['Limiter', ['Caséine', 'Lactose']]])
    assert.deepEqual(splitRules([rule('Gluten', 'avoid')]).groups.map(g => g.level), ['avoid'])
  })

  it('summarises the trials of the current step', () => {
    assert.equal(stepSummary(rule('L', 'reintroduce')), 'Aucun essai à ce palier')
    const r = rule('L', 'reintroduce', { trialsOfStep: 3, goodOfStep: 2, badOfStep: 1 })
    assert.equal(stepSummary(r), '3 essais à ce palier')
    assert.deepEqual(stepCounts(r).map(c => c.label), ['2 bien passés', '1 mal passé'])
  })

  it('writes a trial line and finds the last trial', () => {
    assert.equal(trialText({ foodName: 'Lentilles corail', what: 'dhal', portion: '40 g' }), 'dhal · 40 g')
    assert.equal(trialText({ foodName: null, what: 'houmous', portion: null }), 'houmous')
    const step = { id: 's', kind: 'step' as const, date: '2026-12-02', foodId: null, foodName: null, foodArchived: false, what: null,
      portion: null, verdict: null, note: null, fromStep: 'a', toStep: 'b' }
    const trial = { ...step, id: 't', kind: 'trial' as const, verdict: 'good' as const, what: 'dhal' }
    assert.equal(lastTrial(rule('L', 'reintroduce', { journal: [step, trial] }))?.id, 't')
    assert.equal(lastTrial(rule('L', 'reintroduce')), null)
  })

  it('groups equipment had first, and cleans texts', () => {
    const groups = equipmentGroups([{ id: '1', name: 'Micro-ondes', has: false, detail: null }, { id: '2', name: 'Four', has: true, detail: null }])
    assert.deepEqual(groups.map(g => [g.has, g.items[0]!.name]), [[true, 'Four'], [false, 'Micro-ondes']])
    assert.equal(clean('  '), null)
    assert.equal(clean(' ok '), 'ok')
  })

  it('sums up the trials of a food per profile', () => {
    assert.deepEqual(trialsByProfile([
      { profileId: 'a', profileName: 'Moi', verdict: 'good' }, { profileId: 'b', profileName: 'Mia', verdict: 'bad' },
      { profileId: 'a', profileName: 'Moi', verdict: 'mild' }, { profileId: 'a', profileName: 'Moi', verdict: 'good' },
    ]), ['Moi : 3 essais, 2 bien passés, 1 gêne légère', 'Mia : 1 essai, 1 mal passé'])
  })
})
