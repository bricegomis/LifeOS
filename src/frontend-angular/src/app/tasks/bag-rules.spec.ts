import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { bagDraft, bagRequest, contentLabel, packing, previewLabel, previewSheets } from './bag-rules.ts'
import type { BagDto } from './tasks.models.ts'

const bag = (icon: string, cards = 1): BagDto => ({
  id: icon, name: 'Sac', icon, color: 'blue', cardState: 'never', printedAt: null, archived: false, cards,
  items: [
    { id: 'a', label: 'Ordinateur', optional: false, packed: true },
    { id: 'b', label: 'Repas', optional: false, packed: false },
    { id: 'c', label: 'Chaussures', optional: true, packed: true },
  ],
})

describe('bags « Prêt à partir » (ADR 0051)', () => {
  it('counts what is in the bag without the options', () => {
    assert.deepEqual(packing(bag('work')), { done: 1, total: 2, percent: 50 })
    assert.equal(contentLabel(bag('work')), '2 éléments + 1 en option')
    assert.equal(packing({ ...bag('work'), items: [] }).percent, 0)
  })

  it('previews the backs with their columns swapped, incomplete sheets included', () => {
    const sheets = previewSheets([bag('pool'), bag('work', 2)], 8)
    const blank = (n: number) => Array<string>(n).fill('vierge')
    const none = (n: number) => Array<string>(n).fill('')
    const icons = (side: 'front' | 'back') => sheets.map(sheet => sheet[side].map(card => card ? card.icon ?? 'vierge' : ''))
    assert.deepEqual(icons('front'), [['pool', 'work', 'work', ...blank(7)], ['vierge', ...none(9)]])
    assert.deepEqual(icons('back'), [[...blank(2), 'work', 'work', 'pool', ...blank(5)], [...none(4), 'vierge', ...none(5)]])
    assert.equal(previewLabel(sheets), '11 fiches sur 2 feuilles A4')
    assert.deepEqual(previewSheets([], 0), [])
  })

  it('sends the lines in order, keeping the known ones and dropping the empty ones', () => {
    const draft = bagDraft(bag('work'))
    draft.items.push({ id: null, label: '  ' }, { id: null, label: ' Serviette ' })
    assert.deepEqual(bagRequest(draft), { name: 'Sac', icon: 'work', color: 'blue', items: [
      { id: 'a', label: 'Ordinateur', optional: false }, { id: 'b', label: 'Repas', optional: false },
      { id: null, label: 'Serviette', optional: false }, { id: 'c', label: 'Chaussures', optional: true },
    ] })
    assert.equal(typeof bagRequest({ ...draft, name: ' ' }), 'string')
    assert.equal(typeof bagRequest({ ...draft, items: Array.from({ length: 50 }, () => ({ id: null, label: 'x' })) }), 'string')
  })
})
