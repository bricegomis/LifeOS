import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { normalize, parseLabels, withRating } from '../shared/ui/library-rules.ts'
import type { VideoGameDto } from './video-games.models.ts'
import {
  filterGames, genresOf, hoursLabel, igdbSummary, infoLine, parseIgdb, parseHours,
  parseWhole, platformsOf, tabCounts, tabOf,
} from './video-games-rules.ts'

function game(over: Partial<VideoGameDto> = {}): VideoGameDto {
  return {
    id: 'g1', title: 'Zelda', year: 2017, developer: 'Nintendo', publisher: null, platforms: ['switch'], genres: ['Aventure'], minPlayers: 1, maxPlayers: 1,
    modes: ['solo'], pegi: 12, description: null, notes: null, state: 'toplay', veryWanted: false, droppedReason: null, notWantedReason: null,
    suggestedOn: null, suggestionReason: null, hoursPlayed: null, progress: null, lastPlayedOn: null, finishedOn: [], hasImage: false, mean: null,
    lovedByAll: false, ratings: [{ memberProfileId: 'a', profileName: 'Moi', rating: null, comment: null }, { memberProfileId: 'b', profileName: 'Mia', rating: null, comment: null }],
    igdb: { id: null, rating: null, votes: null, criticRating: null, checkedAt: null, url: null },
    updatedAt: '2026-12-21T10:00:00Z', ...over,
  }
}

describe('video games rules', () => {
  const games = [
    game(), game({ id: 'g2', title: 'Overcooked', platforms: ['pc', 'switch'], modes: ['coop-local'], genres: ['Cuisine'], mean: 8 }),
    game({ id: 'g3', title: 'Hades', state: 'playing', platforms: ['pc'] }), game({ id: 'g4', title: 'Celeste', state: 'suggested', suggestionReason: 'Aimé' }),
  ]

  it('lists a tab sorted by title, and counts every tab', () => {
    const none = { query: '', platform: null, genre: null, coop: false, loved: false }
    assert.deepEqual(filterGames(games, 'toplay', none, 'title').map(g => g.title), ['Overcooked', 'Zelda'])
    assert.deepEqual(filterGames(games, 'toplay', none, 'mean').map(g => g.title), ['Overcooked', 'Zelda'])
    assert.deepEqual(tabCounts(games, none), { all: 3, suggested: 1, wanted: 0, toplay: 2, playing: 1, done: 0, dropped: 0, notwanted: 0 })
  })

  it('opens on « Tous », games in progress first, without the suggestions', () => {
    const none = { query: '', platform: null, genre: null, coop: false, loved: false }
    assert.deepEqual(filterGames(games, tabOf(null), none, 'title').map(g => g.title), ['Hades', 'Overcooked', 'Zelda'])
    assert.equal(tabOf('suggested'), 'suggested')
  })

  it('filters by platform, coop and text ignoring accents; suggestions only by text', () => {
    assert.deepEqual(filterGames(games, 'toplay', { query: '', platform: 'pc', genre: null, coop: false, loved: false }, 'title').map(g => g.id), ['g2'])
    assert.deepEqual(filterGames(games, 'toplay', { query: '', platform: null, genre: null, coop: true, loved: false }, 'title').map(g => g.id), ['g2'])
    assert.deepEqual(filterGames(games, 'toplay', { query: 'cuisiné zelda', platform: null, genre: null, coop: false, loved: false }, 'title'), [])
    assert.deepEqual(filterGames(games, 'suggested', { query: 'celeste', platform: 'pc', genre: null, coop: true, loved: true }, 'title').map(g => g.id), ['g4'])
    assert.deepEqual(filterGames(games, 'all', { query: '', platform: null, genre: 'cuisine', coop: false, loved: false }, 'title').map(g => g.id), ['g2'])
    assert.deepEqual(genresOf(games), ['Aventure', 'Cuisine'])
    assert.equal(normalize('Pokémon : Épée'), 'pokemon epee')
  })

  it('puts very wanted games first and unrated ones last when sorting by a profile', () => {
    const list = [game({ id: 'a', title: 'A' }), game({ id: 'b', title: 'B', veryWanted: true }),
      game({ id: 'c', title: 'C', ratings: [{ memberProfileId: 'a', profileName: 'Moi', rating: 9, comment: null }] })]
    assert.deepEqual(filterGames(list, 'toplay', { query: '', platform: null, genre: null, coop: false, loved: false }, { profileId: 'a' }).map(g => g.id), ['b', 'c', 'a'])
  })

  it('recomputes the mean and « aimé de tous » on an optimistic rating', () => {
    const rated = withRating(withRating(game(), 'a', 8), 'b', 7)
    assert.equal(rated.mean, 7.5)
    assert.equal(rated.lovedByAll, true)
    assert.equal(withRating(rated, 'b', null).lovedByAll, false)
  })

  it('formats hours, info lines and typed values', () => {
    assert.equal(hoursLabel(12.5), '12,5 h')
    assert.equal(hoursLabel(40), '40 h')
    assert.equal(infoLine(game({ platforms: ['pc', 'switch'] })), 'PC, Switch · 1 joueur · 2017')
    assert.equal(parseHours('12,5'), 12.5)
    assert.ok(Number.isNaN(parseHours('abc')))
    assert.equal(parseWhole(''), null)
    assert.ok(Number.isNaN(parseWhole('-1')))
    assert.deepEqual(parseLabels('Aventure, aventure ; RPG'), ['Aventure', 'RPG'])
    assert.deepEqual(platformsOf(games).map(p => p.code), ['pc', 'switch'])
  })

  it('says what IGDB knows and reads its pages', () => {
    const none = { id: null, rating: null, votes: null, criticRating: null, checkedAt: null, url: null }
    assert.deepEqual(igdbSummary({ ...none, id: 1, rating: 88, votes: 1200, criticRating: 93 }), { value: '88', detail: 'Joueurs 88 (1\u202f200 votes) · Presse 93' })
    assert.deepEqual(igdbSummary({ ...none, id: 1 }), { value: '–', detail: 'Pas encore de note' })
    assert.equal(igdbSummary({ ...none, checkedAt: '2026-12-21T10:00:00Z' }).detail, 'Jeu non trouvé : colle sa page IGDB')
    assert.deepEqual(parseIgdb('https://www.igdb.com/games/Hades-II?x=1'), { id: null, slug: 'hades-ii' })
    assert.deepEqual(parseIgdb('113112'), { id: 113112, slug: null })
    assert.equal(parseIgdb('pas une adresse'), null)
    const byIgdb = [game({ id: 'a', title: 'A' }), game({ id: 'b', title: 'B', igdb: { ...none, rating: 90 } })]
    assert.deepEqual(filterGames(byIgdb, 'toplay', { query: '', platform: null, genre: null, coop: false, loved: false }, 'igdb').map(g => g.id), ['b', 'a'])
  })
})
