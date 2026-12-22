import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { compareRatings, dateLabel, hasLabel, initial, matchesText, parseLabels, playersLabel, ratingLabel, usedLabels, withRating } from './library-rules.ts'

describe('library norm (ADR 0041)', () => {
  it('searches every word without case, accents or punctuation', () => {
    assert.equal(matchesText('l’ete SAGAN', ['L’Été', null, 'Françoise Sagan']), true)
    assert.equal(matchesText('  ', []), true)
    assert.equal(matchesText('été dune', ['L’Été']), false)
  })

  it('keeps one label per spelling', () => {
    assert.deepEqual(parseLabels(' SF, polar; sf ,, Essai'), ['SF', 'polar', 'Essai'])
    assert.deepEqual(usedLabels(['Zombies', 'action', 'Action', 'Écologie']), ['action', 'Écologie', 'Zombies'])
    assert.equal(hasLabel(['Coopératif'], 'coopératif'), true)
  })

  it('writes ratings, dates and players in French', () => {
    assert.equal(ratingLabel(7.5), '7,5')
    assert.equal(ratingLabel(null), '–')
    assert.equal(dateLabel('2026-12-05'), '5 déc. 2026')
    assert.equal(playersLabel(1, 1), '1 joueur')
    assert.equal(playersLabel(null, 4), 'Jusqu’à 4 joueurs')
    assert.equal(initial('  « élan »'), 'É')
  })

  it('sorts ratings highest first, unknown last, 0 being a rating', () => {
    assert.deepEqual([null, 0, 8, null, 5].sort(compareRatings), [8, 5, 0, null, null])
  })

  it('recomputes the mean and « Aimé de tous » after a star', () => {
    const item = { mean: 8, lovedByAll: false, ratings: [
      { memberProfileId: 'a', profileName: 'A', rating: 8, comment: null }, { memberProfileId: 'b', profileName: 'B', rating: null, comment: 'bof' }] }
    const loved = withRating(item, 'b', 7)
    assert.equal(loved.mean, 7.5)
    assert.equal(loved.lovedByAll, true)
    assert.equal(loved.ratings[1]!.comment, 'bof')
    assert.equal(withRating(loved, 'b', 0).lovedByAll, false)
  })
})
