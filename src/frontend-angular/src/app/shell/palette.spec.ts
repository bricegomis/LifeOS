import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { paletteEntries, type PaletteSource } from './palette.ts'

const sources: PaletteSource[] = [
  { kind: 'todo', label: 'Todo', icon: 'task_alt', link: id => `/tasks/todo/${id}`, items: [{ id: '1', label: 'Appeler l’école' }, { id: '2', label: 'École : réunion' }] },
  { kind: 'recipe', label: 'Recette', icon: 'restaurant', link: id => `/recipes/${id}`, items: [{ id: 'r', label: 'Pâtes au pesto' }] },
]

describe('palette', () => {
  it('lists pages without a query', () => {
    const entries = paletteEntries('', sources)
    assert.equal(entries[0]!.label, 'Aujourd’hui')
    assert.ok(entries.every(e => e.group === 'Aller à'))
  })

  it('finds pages and items ignoring case and accents, then offers a new todo', () => {
    const entries = paletteEntries('ecole', sources)
    assert.deepEqual(entries.map(e => [e.group, e.label, e.link]), [
      ['Éléments', 'École : réunion', '/tasks/todo/2'],
      ['Éléments', 'Appeler l’école', '/tasks/todo/1'],
      ['Actions', 'Ajouter un todo « ecole »', '/tasks?new=ecole'],
    ])
    assert.deepEqual(paletteEntries('pates', sources).filter(e => e.group === 'Éléments').map(e => e.link), ['/recipes/r'])
    assert.deepEqual(paletteEntries('routines', sources).filter(e => e.group === 'Aller à').map(e => e.link), ['/sports/routines', '/tasks/routines'])
    assert.equal(paletteEntries('sport', []).find(e => e.group === 'Aller à')?.label, 'Sport')
  })
})
