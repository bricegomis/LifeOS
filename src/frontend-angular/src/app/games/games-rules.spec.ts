import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import { parseLabels, playersLabel, ratingLabel, withRating } from '../shared/ui/library-rules.ts'
import type { BoardGameDto } from './games.models.ts'
import {
  bggSummary, durationLabel, filterGames, inTab, NO_FILTER, parseBggId, parseWhole, playableAt,
  sortGames, stateDetail, tabCounts, tabOf,
} from './games-rules.ts'

function game(over: Partial<BoardGameDto> = {}): BoardGameDto {
  return {
    id: over.name ?? 'g', baseGameId: null, baseGameName: null, name: 'Azul', minPlayers: 2, maxPlayers: 4, minMinutes: 30, maxMinutes: 45,
    minAge: 8, year: 2017, authors: 'Michael Kiesling', publisher: 'Plan B', categories: ['Abstrait'], description: null, notes: null, state: 'home',
    veryWanted: false, goneOn: null, goneReason: null, notWantedReason: null, suggestedOn: null, suggestionReason: null, hasImage: false,
    mean: null, lovedByAll: false,
    ratings: [{ memberProfileId: 'me', profileName: 'Moi', rating: null, comment: null }, { memberProfileId: 'mia', profileName: 'Mia', rating: null, comment: null }],
    extensions: [], bgg: { id: null, rating: null, votes: null, rank: null, checkedAt: null, url: null }, updatedAt: '', ...over,
  }
}

describe('games library', () => {
  it('shows an extension alone only when its state differs from its base game', () => {
    const carcassonne = game({ name: 'Carcassonne' })
    const inns = game({ name: 'Auberges', baseGameId: 'Carcassonne' })
    const river = game({ name: 'Rivière', baseGameId: 'Carcassonne', state: 'wanted' })
    const byId = new Map([carcassonne, inns, river].map(g => [g.id, g]))
    assert.equal(inTab(carcassonne, 'home', byId), true)
    assert.equal(inTab(inns, 'home', byId), false)
    assert.equal(inTab(river, 'wanted', byId), true)
    assert.deepEqual(tabCounts([carcassonne, inns, river], NO_FILTER), { all: 2, suggested: 0, home: 1, wanted: 1, gone: 0, notwanted: 0 })
  })

  it('opens on « Tous »: every state but the suggestions and « Pas envie », those at home first', () => {
    const all = [game({ name: 'A', state: 'wanted' }), game({ name: 'B' }), game({ name: 'C', state: 'suggested' }), game({ name: 'D', state: 'notwanted' }), game({ name: 'E', state: 'gone' })]
    assert.deepEqual(filterGames(all, tabOf(null), NO_FILTER, 'name').map(g => g.name), ['B', 'A', 'E'])
    assert.equal(tabOf('suggested'), 'suggested')
    assert.equal(tabOf('autre'), 'all')
  })

  it('filters by players, duration, age, category, loved and text over extensions', () => {
    const azul = game({ extensions: [{ id: 'x', name: 'Pavillon d’été', state: 'home', veryWanted: false, mean: null, hasImage: false }] })
    const party = game({ name: 'Codenames', minPlayers: 2, maxPlayers: 8, minMinutes: 15, maxMinutes: 15, minAge: 10, categories: ['Ambiance'], lovedByAll: true })
    const all = [azul, party]
    const names = (filter: Partial<typeof NO_FILTER>) => filterGames(all, 'home', { ...NO_FILTER, ...filter }, 'name').map(g => g.name)
    assert.deepEqual(names({ players: 6 }), ['Codenames'])
    assert.deepEqual(names({ players: 4 }), ['Azul', 'Codenames'])
    assert.deepEqual(names({ maxMinutes: 30 }), ['Codenames'])
    assert.deepEqual(names({ age: 8 }), ['Azul'])
    assert.deepEqual(names({ category: 'ambiance' }), ['Codenames'])
    assert.deepEqual(names({ loved: true }), ['Codenames'])
    assert.deepEqual(names({ query: 'pavillon ete' }), ['Azul'])
    assert.equal(playableAt({ minPlayers: null, maxPlayers: null }, 2), false)
    assert.equal(playableAt({ minPlayers: 2, maxPlayers: null }, 6), true)
  })

  it('sorts very wanted first, then by rating with unknown last, then by name', () => {
    const a = game({ name: 'A', mean: 6, bgg: { ...game().bgg, rating: 8.1 } })
    const b = game({ name: 'B', mean: null })
    const c = game({ name: 'C', mean: 9, ratings: [{ memberProfileId: 'mia', profileName: 'Mia', rating: 3, comment: null }] })
    const d = game({ name: 'D', veryWanted: true })
    assert.deepEqual(sortGames([a, b, c, d], 'mean').map(g => g.name), ['D', 'C', 'A', 'B'])
    assert.deepEqual(sortGames([a, b, c], 'bgg').map(g => g.name), ['A', 'B', 'C'])
    assert.deepEqual(sortGames([a, b, c], { profileId: 'mia' }).map(g => g.name), ['C', 'A', 'B'])
  })

  it('recomputes the mean and « aimé de tous » with a new star', () => {
    let g = withRating(game(), 'me', 8)
    assert.equal(g.mean, 8)
    assert.equal(g.lovedByAll, false)
    g = withRating(g, 'mia', 7)
    assert.equal(g.mean, 7.5)
    assert.equal(g.lovedByAll, true)
    assert.equal(withRating(g, 'mia', null).lovedByAll, false)
  })
})

describe('games labels', () => {
  it('writes players, durations and ratings in French', () => {
    assert.equal(playersLabel(2, 4), '2-4 joueurs')
    assert.equal(playersLabel(2, 2), '2 joueurs')
    assert.equal(playersLabel(1, null), 'Dès 1 joueur')
    assert.equal(durationLabel(30, 45), '30-45 min')
    assert.equal(durationLabel(35, 35), '35 min')
    assert.equal(durationLabel(90, null), '1 h 30')
    assert.equal(durationLabel(60, 120), '1-2 h')
    assert.equal(durationLabel(45, 90), '45 min à 1 h 30')
    assert.equal(ratingLabel(7.5), '7,5')
    assert.equal(ratingLabel(null), '–')
  })

  it('tells the state and the BoardGameGeek pill', () => {
    assert.equal(stateDetail(game({ state: 'gone', goneOn: '2026-10-01', goneReason: 'Donné' })), 'Depuis le 1 oct. 2026 · Donné')
    assert.equal(stateDetail(game({ state: 'wanted', veryWanted: true })), 'Très envie')
    assert.deepEqual(bggSummary({ id: 1, rating: 7.8, votes: 1200, rank: 70, checkedAt: 'x', url: null }), { value: '7,8', detail: '1 200 votes · rang 70' })
    assert.equal(bggSummary({ id: null, rating: null, votes: null, rank: null, checkedAt: 'x', url: null }).detail, 'Jeu non trouvé : colle sa page BGG')
  })

  it('reads a BoardGameGeek page, categories and whole numbers', () => {
    assert.equal(parseBggId('https://boardgamegeek.com/boardgame/13/catan'), 13)
    assert.equal(parseBggId('boardgamegeek.com/boardgameexpansion/2807'), 2807)
    assert.equal(parseBggId('42'), 42)
    assert.equal(parseBggId('https://example.com/boardgame/13'), null)
    assert.deepEqual(parseLabels('Famille, famille ; Cartes'), ['Famille', 'Cartes'])
    assert.equal(parseWhole(''), null)
    assert.equal(parseWhole('4'), 4)
    assert.ok(Number.isNaN(parseWhole('4,5')))
  })
})
