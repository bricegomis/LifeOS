import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { analysisValueDraft, analysisValues, dueLabel, filterMarkers, frequencyLabel, isOffTarget, markerDraftOf, markerRequest, markerSettingsRequest, measureTypeRequest, rangeBar, rangeLabel, readValueLabel, settingsDraftOf, targetOriginLabel } from './marker-rules.ts'
import type { MarkerDto } from './health.models.ts'

function marker(more: Partial<MarkerDto> = {}): MarkerDto {
  return { id: 'm', kind: 'own', catalogKey: null, followed: true, name: 'Ferritine', aliases: [], unit: 'µg/L', units: ['µg/L'], labMin: 30, labMax: 400,
    labBand: null, targetMin: 80, targetMax: 150, targetOrigin: 'own', targetBand: null, targetReason: null, frequencyMonths: 6, personalFrequencyMonths: null,
    panels: [], isArchived: false,
    values: [{ analysisId: 'a', day: '2026-10-13', value: 88, status: 'in_target', rawValue: 88, rawUnit: 'µg/L', labMin: null, labMax: null, labOrigin: 'own' }],
    status: 'in_target', trend: null, nextDueOn: '2027-04-13', due: false, late: false, description: null, whenLow: null, whenHigh: null, sources: [],
    reviewedOn: null, needsFacts: false, ...more }
}

describe('markers', () => {
  it('reads ranges, frequencies and due dates', () => {
    assert.equal(rangeLabel(0.4, 4, 'mUI/L'), '0,4 – 4 mUI/L')
    assert.equal(rangeLabel(null, 5, 'mg/L'), '< 5 mg/L')
    assert.equal(frequencyLabel(0), 'Une seule fois')
    assert.equal(frequencyLabel(24), 'Tous les 2 ans')
    assert.equal(dueLabel(marker()), 'À refaire vers le 13 avr. 2027')
    assert.equal(dueLabel(marker({ values: [] })), 'Jamais mesuré')
    assert.equal(dueLabel(marker({ followed: false, values: [] })), 'Pas suivi, jamais mesuré')
  })

  it('places the lab range, the target and the last value on one scale', () => {
    const bar = rangeBar(marker())
    assert.ok(bar.labLeft < bar.targetLeft && bar.targetLeft < bar.value! && bar.value! < bar.targetLeft + bar.targetWidth)
    assert.equal(rangeBar(marker({ targetMin: null, targetMax: null })).targetWidth, 0) // no target, no target band
  })

  it('tells values out of the target from values without a target', () => {
    assert.deepEqual((['in_target', 'normal', 'below_lab', 'above_lab', 'in_lab', null] as const).map(isOffTarget), [false, true, true, true, false, false])
  })

  it('checks a body measure kind with an optional target', () => {
    assert.deepEqual(measureTypeRequest(' Taille ', 'cm', '', ' '), { name: 'Taille', unit: 'cm', targetMin: null, targetMax: null, source: null })
    assert.deepEqual(measureTypeRequest('Poids', 'kg', '70', '74,5'), { name: 'Poids', unit: 'kg', targetMin: 70, targetMax: 74.5, source: null })
    assert.equal((measureTypeRequest('FC', 'bpm', '45', '55', 'garmin_resting_heart_rate') as { source: string }).source, 'garmin_resting_heart_rate')
    assert.equal(measureTypeRequest('Poids', 'kg', '75', '74'), 'Cible : le minimum dépasse le maximum.')
    assert.equal(measureTypeRequest('Poids', '', '', ''), 'Nom et unité sont obligatoires.')
  })

  it('checks a marker form', () => {
    const draft = markerDraftOf(null)
    assert.equal(markerRequest({ ...draft, name: 'TSH' }), 'L’unité est obligatoire.')
    assert.equal(markerRequest({ ...draft, name: 'TSH', unit: 'mUI/L', labMin: '4', labMax: '0,4' }), 'Plage du labo : le minimum dépasse le maximum.')
    assert.deepEqual(markerRequest({ ...draft, name: ' TSH ', unit: 'mUI/L', labMin: '0,4', labMax: '4', targetMin: '1', targetMax: '2', whenLow: ' Hyperthyroïdie possible. ', whenHigh: '  ' }),
      { name: 'TSH', unit: 'mUI/L', labMin: 0.4, labMax: 4, targetMin: 1, targetMax: 2, frequencyMonths: 12, panels: [],
        description: null, whenLow: 'Hyperthyroïdie possible.', whenHigh: null })
  })

  it('filters markers by position, follow-up, panel and name', () => {
    const list = [
      marker({ id: 'f', name: 'Ferritine', panels: ['Fer'] }),
      marker({ id: 'v', name: 'Vitamine D', status: 'normal', due: true, late: true }),
      marker({ id: 'c', name: 'CRP', status: 'above_lab' }),
      marker({ id: 't', name: 'TSH', status: 'in_lab', targetMin: null, targetMax: null }),
      marker({ id: 'b', name: 'B12', values: [], status: null, nextDueOn: null, due: true }),
      marker({ id: 'z', name: 'Zinc', kind: 'common', followed: false, aliases: ['Zincémie'], values: [], status: null, nextDueOn: null }),
    ]
    const ids = (more: Partial<Parameters<typeof filterMarkers>[1]>) =>
      filterMarkers(list, { query: '', position: 'all', followUp: 'all', panel: '', ...more }).map(m => m.id)
    assert.deepEqual(ids({}), ['b', 'c', 'f', 't', 'v', 'z']) // by name
    assert.deepEqual(ids({ followUp: 'followed' }), ['b', 'c', 'f', 't', 'v'])
    assert.deepEqual(ids({ followUp: 'not_followed' }), ['z'])
    assert.deepEqual(ids({ query: 'zincemie' }), ['z']) // other names too
    assert.deepEqual(ids({ position: 'in_target' }), ['f'])
    assert.deepEqual(ids({ position: 'off_target' }), ['c', 'v'])
    assert.deepEqual(ids({ position: 'in_lab_range' }), ['f', 't', 'v'])
    assert.deepEqual(ids({ position: 'off_lab_range' }), ['c'])
    assert.deepEqual(ids({ position: 'no_target' }), ['t'])
    assert.deepEqual(ids({ followUp: 'due' }), ['b', 'v'])
    assert.deepEqual(ids({ followUp: 'late' }), ['v'])
    assert.deepEqual(ids({ followUp: 'never' }), ['b']) // a marker not followed is never "to do"
    assert.deepEqual(ids({ followUp: 'up_to_date' }), ['c', 'f', 't'])
    assert.deepEqual(ids({ panel: 'Fer' }), ['f'])
    assert.deepEqual(ids({ query: 'vitamine' }), ['v'])
    assert.deepEqual(ids({ query: 'fer' }), ['f']) // panel name too
  })

  it('tells where the target comes from and shows a value in the report unit', () => {
    assert.equal(targetOriginLabel(marker({ kind: 'common', targetOrigin: 'catalog', targetBand: 'homme, dès 18 ans' })), 'Cible du catalogue, homme, dès 18 ans')
    assert.equal(targetOriginLabel(marker({ targetOrigin: 'personal', targetReason: 'Mon médecin' })), 'Ta cible personnelle : Mon médecin')
    assert.equal(targetOriginLabel(marker({ targetOrigin: null })), 'Sans cible')
    const v = { analysisId: 'a', day: '2026-12-09', value: 0.9909, status: 'normal', rawValue: 5.5, rawUnit: 'mmol/L', labMin: null, labMax: null, labOrigin: 'catalog' } as const
    assert.equal(readValueLabel(v, 'g/L'), '5,5 mmol/L (0,991 g/L)')
    assert.equal(readValueLabel({ ...v, rawUnit: 'g/L', rawValue: 1.04 }, 'g/L'), '1,04 g/L')
    assert.equal(readValueLabel({ ...v, value: null }, 'g/L'), '5,5 mmol/L (non converti)')
  })

  it('checks the personal settings of a common marker', () => {
    const draft = settingsDraftOf(marker({ kind: 'common', targetOrigin: 'catalog' }))
    assert.deepEqual(draft, { targetMin: '', targetMax: '', targetReason: '', frequencyMonths: null })
    assert.deepEqual(markerSettingsRequest({ ...draft, targetReason: 'ignored' }), { targetMin: null, targetMax: null, targetReason: null, frequencyMonths: null })
    assert.deepEqual(markerSettingsRequest({ ...draft, targetMax: '0,8', targetReason: ' Mon cardiologue ', frequencyMonths: 6 }),
      { targetMin: null, targetMax: 0.8, targetReason: 'Mon cardiologue', frequencyMonths: 6 })
    assert.equal(markerSettingsRequest({ ...draft, targetMin: '2', targetMax: '1' }), 'Cible : le minimum dépasse le maximum.')
  })

  it('reads the analysis form as written on the report', () => {
    const m = marker({ unit: 'g/L', units: ['g/L', 'mmol/L'] })
    assert.deepEqual(analysisValueDraft(m), { value: '', unit: 'g/L', labMin: '', labMax: '' })
    assert.deepEqual(analysisValues({ a: { value: '5,5', unit: 'mmol/L', labMin: '3,9', labMax: '6,1' }, b: { value: '', unit: 'g/L', labMin: '', labMax: '' } }),
      [{ markerId: 'a', value: 5.5, unit: 'mmol/L', labMin: 3.9, labMax: 6.1 }])
    assert.equal(analysisValues({ a: { value: '1', unit: 'g/L', labMin: '2', labMax: '1' } }), 'Plage du compte rendu : le minimum dépasse le maximum.')
    assert.equal(analysisValues({}), 'Saisis au moins une valeur.')
  })
})
