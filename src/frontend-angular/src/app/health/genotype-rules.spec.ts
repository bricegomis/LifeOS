import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { apoeSummary, genotypeLabel, normalizeRsid, variantDraftOf, variantGroups, variantReading, variantRequest } from './genotype-rules.ts'
import type { GeneticVariantDto } from './health.models.ts'

function variant(more: Partial<GeneticVariantDto> = {}): GeneticVariantDto {
  return { id: 'v', rsid: 'rs1801133', gene: 'MTHFR', name: 'MTHFR C677T', group: 'Méthylation', watchAllele: 'A', genotype: 'AG', status: 'found', copies: 1,
    readAt: '2026-11-30T10:00:00Z', about: null, means: null, todo: null, markerIds: [], ...more }
}

describe('genotype', () => {
  it('reads the copies of the watched allele', () => {
    assert.deepEqual([0, 1, 2].map(copies => variantReading(variant({ copies })).label), ['Aucune copie', 'Une copie', 'Deux copies'])
    assert.equal(variantReading(variant({ status: 'not_found', genotype: null, copies: null })).label, 'Non trouvé')
    assert.equal(variantReading(variant({ watchAllele: null, copies: null })).label, 'Lu')
    assert.equal(genotypeLabel(variant({ status: 'unread', genotype: null })), '—')
    assert.equal(genotypeLabel(variant({ status: 'no_call', genotype: '--' })), '--')
  })

  it('summarizes ApoE without guessing', () => {
    assert.deepEqual(apoeSummary({ label: 'E3/E3', rs429358: 'TT', rs7412: 'CC' }), { label: 'E3/E3', short: '3/3', tag: 'is-ok', tagLabel: 'Sans E4' })
    assert.equal(apoeSummary({ label: 'E3/E4', rs429358: 'TC', rs7412: 'CC' }).tagLabel, 'Avec E4')
    assert.equal(apoeSummary({ label: null, rs429358: null, rs7412: 'CC' }).tagLabel, 'Indéterminé')
  })

  it('groups variants, ungrouped last', () => {
    const groups = variantGroups([variant({ id: 'a', group: 'Thyroïde' }), variant({ id: 'b', group: '' }), variant({ id: 'c', group: 'Cardio' })])
    assert.deepEqual(groups.map(g => g.name), ['Cardio', 'Thyroïde', 'Autres'])
  })

  it('checks a variant form', () => {
    assert.equal(normalizeRsid(' RS7412 '), 'rs7412')
    assert.equal(variantRequest({ ...variantDraftOf(null), rsid: '7412' }), 'rsID invalide : « rs » suivi de chiffres, ex. rs1801133.')
    assert.deepEqual(variantRequest({ ...variantDraftOf(null), rsid: 'rs7412', gene: ' APOE ', watchAllele: 'T' }),
      { rsid: 'rs7412', gene: 'APOE', name: null, group: null, watchAllele: 'T', markerIds: [], about: null, means: null, todo: null })
  })
})
