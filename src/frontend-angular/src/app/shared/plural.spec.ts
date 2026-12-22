import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { plural, pluralWords } from './plural.ts'

describe('plural', () => {
  it('keeps the singular up to one', () => {
    assert.equal(plural(0, 'marqueur'), '0 marqueur')
    assert.equal(plural(1, 'épisode coché'), '1 épisode coché')
    assert.equal(pluralWords(1, 'complément suivi'), 'complément suivi')
  })

  it('agrees every word from two', () => {
    assert.equal(plural(2, 'épisode coché'), '2 épisodes cochés')
    assert.equal(pluralWords(3, 'complément suivi'), 'compléments suivis')
  })
})
