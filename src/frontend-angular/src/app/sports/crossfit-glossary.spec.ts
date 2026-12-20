import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { filterGlossary, GLOSSARY } from './crossfit-glossary.ts'

describe('crossfit glossary', () => {
  it('finds a term by its acronym, ignoring case, and by its English words', () => {
    assert.deepEqual(filterGlossary('amrap').map(g => g.term), ['AMRAP'])
    assert.ok(filterGlossary('toes to bar').some(g => g.term === 'T2B'))
    assert.ok(filterGlossary('épaulé').some(g => g.term === 'C&J'))
  })
  it('narrows to a category', () => {
    assert.ok(filterGlossary('', 'format').every(g => g.category === 'format'))
    assert.equal(filterGlossary('', '').length, GLOSSARY.length)
  })
  it('lists each term once and gives a search to every movement', () => {
    assert.equal(new Set(GLOSSARY.map(g => g.term)).size, GLOSSARY.length)
    assert.ok(GLOSSARY.filter(g => g.category === 'movement').every(g => !!g.movement))
  })
})
