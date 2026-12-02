import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import type { ScreenEpisodeDto, ScreenTitleDto, ScreenViewingDto } from './screen.models.ts'
import {
  canTick, cardMeta, continuing, durationLabel, episodeCode, filterTitles, genresOf, infoLine, isSeen, lastSeenViewing, listMeta, parseWhole, seasonsLabel, shortDate, stateDetail,
  parseTmdbId, publicRatingBadges, publicRatingsStatus, seenAction, tabCounts, untickLoses, upToCount, viewingDates, viewingTitle, withTick,
} from './screen-rules.ts'

function episode(season: number, number: number, seen = false): ScreenEpisodeDto {
  return { id: `${season}-${number}`, season, number, title: null, airedOn: null, seen, watchedOn: seen ? '2026-11-20' : null }
}

function title(over: Partial<ScreenTitleDto> = {}): ScreenTitleDto {
  return {
    id: over.title ?? 't', memberProfileId: 'p', kind: 'film', title: 'Perfect Days', year: 2023, durationMinutes: 124, production: null,
    genres: ['Drame'], notes: null, state: 'towatch', notWantedReason: null, suggestedOn: null, suggestionReason: null, lastRating: null,
    watchCount: 0, episodesTotal: 0, episodesSeen: 0, nextEpisode: null, startedOn: null, lastFinishedOn: null, hasImage: false,
    publicRatings: { tmdbId: null, imdbId: null, tmdb: null, tmdbVotes: null, imdb: null, imdbVotes: null, rottenTomatoes: null, metacritic: null, checkedAt: null },
    seasons: [], viewings: [], updatedAt: '', ...over,
  }
}

const series = (over: Partial<ScreenTitleDto> = {}) => {
  const s1 = [episode(1, 1, true), episode(1, 2, true), episode(1, 3)]
  const s2 = [episode(2, 1), episode(2, 2)]
  return title({
    kind: 'series', title: 'Severance', year: 2022, durationMinutes: null, production: 'running', genres: ['SF', 'Thriller'], state: 'watching',
    episodesTotal: 5, episodesSeen: 2, nextEpisode: s1[2], startedOn: '2026-11-01',
    seasons: [{ number: 1, episodeCount: 3, seen: 2, rating: 9, episodes: s1 }, { number: 2, episodeCount: 2, seen: 0, rating: null, episodes: s2 }],
    ...over,
  })
}

describe('screen library', () => {
  const titles = [
    series(),
    title({ title: 'Anatomie d’une chute', state: 'suggested', suggestedOn: '2026-11-27' }),
    title({ title: 'Dune', state: 'watched', lastRating: 9, genres: ['SF'] }),
    title({ title: 'Fast X', state: 'notwanted' }),
    series({ title: '1899', state: 'watched', production: 'cancelled', nextEpisode: null }),
    series({ title: 'The Bear', state: 'uptodate', nextEpisode: null, genres: ['Comédie'] }),
  ]

  it('splits titles by tab, « Tous » without suggestions nor « pas pour moi », « En cours » with « À jour »', () => {
    const filter = { query: '', kind: null, cancelled: false, genre: null }
    assert.deepEqual(filterTitles(titles, { ...filter, tab: 'all' }).map(t => t.title), ['Severance', 'The Bear', '1899', 'Dune'])
    assert.deepEqual(filterTitles(titles, { ...filter, tab: 'inprogress' }).map(t => t.title), ['Severance', 'The Bear'])
    assert.deepEqual(tabCounts(titles, filter), { all: 4, suggested: 1, inprogress: 2, towatch: 0, watched: 2, abandoned: 0, notwanted: 1 })
  })

  it('filters by kind, cancelled series, genre and accent-free text', () => {
    const base = { tab: 'all' as const, query: '', kind: null, cancelled: false, genre: null }
    assert.deepEqual(filterTitles(titles, { ...base, kind: 'film' }).map(t => t.title), ['Dune'])
    assert.deepEqual(filterTitles(titles, { ...base, cancelled: true }).map(t => t.title), ['1899'])
    assert.deepEqual(filterTitles(titles, { ...base, genre: 'sf' }).map(t => t.title), ['Severance', '1899', 'Dune'])
    assert.deepEqual(filterTitles(titles, { ...base, tab: 'suggested', query: 'ANATOMIE' }).map(t => t.title), ['Anatomie d’une chute'])
    assert.deepEqual(genresOf(titles), ['Comédie', 'Drame', 'SF', 'Thriller'])
  })

  it('keeps only series with a next episode in the strip', () => {
    assert.deepEqual(continuing(titles).map(t => t.title), ['Severance'])
  })
})

describe('screen labels', () => {
  it('describes a card, a list row and the title page', () => {
    assert.equal(cardMeta(series()), 'Prochain S1 É3')
    assert.equal(cardMeta(title({ state: 'watched', lastRating: 0 })), '2023 · 0/10')
    assert.equal(cardMeta(title()), '2023 · 2 h 04')
    assert.equal(cardMeta(series({ state: 'uptodate', nextEpisode: null })), '2 saisons')
    assert.equal(listMeta(series({ production: 'cancelled' })), 'Série · 2022 · Annulée · SF, Thriller')
    assert.equal(infoLine(series()), 'Série · 2022')
    assert.equal(seasonsLabel(series()), '2 saisons, 5 épisodes')
    assert.equal(infoLine(title()), 'Film · 2023 · 2 h 04')
    assert.equal(durationLabel(45), '45 min')
    assert.equal(episodeCode({ season: 2, number: 7 }), 'S2 É7')
    assert.equal(shortDate('2026-11-20', '2026-11-29'), '20 nov.')
    assert.equal(shortDate('2024-03-02', '2026-11-29'), '2 mars 2024')
  })

  it('says where a title stands', () => {
    assert.equal(stateDetail(series()), 'Prochain : S1 É3 · 2 vus sur 5')
    assert.equal(stateDetail(series({ nextEpisode: null, production: 'ended' })), 'Tous les épisodes sont vus : termine le visionnage')
    assert.equal(stateDetail(title({ state: 'suggested', suggestedOn: '2026-11-27' })), 'Suggéré par Claude le 27 nov. 2026')
    assert.equal(stateDetail(title({ state: 'watched', watchCount: 2 })), 'Vu 2 fois')
    assert.equal(stateDetail(title({ state: 'notwanted' })), 'Claude ne le proposera plus')
  })

  it('names and dates viewings', () => {
    const viewing = { id: 'v', outcome: 'watched' as const, startedOn: '2026-10-01', finishedOn: '2026-10-20', rating: 8, review: null,
      abandonReason: null, episodesSeen: 5, seasonRatings: [] }
    assert.equal(viewingTitle(viewing, 0, 1), 'Vu')
    assert.equal(viewingTitle({ ...viewing, outcome: 'abandoned' }, 1, 2), '2e visionnage · Abandonné')
    assert.equal(viewingDates(viewing, 'series'), 'Du 1 oct. 2026 au 20 oct. 2026 · 5 épisodes')
    assert.equal(viewingDates({ ...viewing, startedOn: '2026-10-20' }, 'film'), 'Le 20 oct. 2026')
    assert.equal(viewingDates({ ...viewing, startedOn: null, finishedOn: null, episodesSeen: 0 }, 'series'), 'Dates inconnues')
  })
})

describe('episode ticks', () => {
  it('counts what « Vu jusqu’ici » ticks and ticks optimistically', () => {
    const s = series()
    assert.equal(upToCount(s, s.seasons[1]!.episodes![1]!), 3)
    const ticked = withTick(s, '2-1', true, '2026-11-29')
    assert.equal(ticked.episodesSeen, 3)
    assert.equal(ticked.seasons[1]!.seen, 1)
    assert.equal(ticked.seasons[1]!.episodes![0]!.watchedOn, '2026-11-29')
    assert.equal(canTick(s), true)
    assert.equal(canTick(series({ state: 'watched' })), false)
    assert.equal(canTick(title()), false)
  })

  it('reads whole numbers only', () => {
    assert.equal(parseWhole('8'), 8)
    assert.equal(parseWhole('2.5'), null)
    assert.equal(parseWhole(''), null)
    assert.equal(parseWhole('0'), null)
  })
})

describe('quick « Vu » tick', () => {
  const viewing = (over: Partial<ScreenViewingDto> = {}): ScreenViewingDto => ({
    id: 'v', outcome: 'watched', startedOn: null, finishedOn: '2026-11-29', rating: null, review: null, abandonReason: null,
    episodesSeen: 0, seasonRatings: [], ...over,
  })

  it('is on for a title seen to the end only', () => {
    assert.equal(isSeen(title({ state: 'watched' })), true)
    assert.equal(isSeen(title()), false)
    assert.equal(isSeen(series()), false)
  })

  it('finishes a film or a series in progress, adds a full past viewing to any other series', () => {
    assert.equal(seenAction(title()), 'finish')
    assert.equal(seenAction(title({ state: 'abandoned' })), 'finish')
    assert.equal(seenAction(series()), 'finish')
    assert.equal(seenAction(series({ state: 'uptodate' })), 'finish')
    assert.equal(seenAction(series({ state: 'towatch' })), 'past')
    assert.equal(seenAction(series({ state: 'abandoned' })), 'past')
  })

  it('unticks the last viewing seen to the end, saying what would be lost', () => {
    assert.equal(lastSeenViewing(title({ viewings: [viewing(), viewing({ id: 'w', outcome: 'abandoned' })] })), null)
    assert.equal(lastSeenViewing(title({ viewings: [viewing({ id: 'a', outcome: 'abandoned' }), viewing()] }))?.id, 'v')
    assert.equal(untickLoses(title(), viewing()), null)
    assert.equal(untickLoses(title(), viewing({ rating: 0 })), 'la note 0/10')
    assert.equal(untickLoses(series(), viewing({ rating: 8, review: 'Top', startedOn: '2026-11-01' })), 'la note 8/10, l’avis et les épisodes cochés')
    assert.equal(untickLoses(series(), viewing()), null)
  })
})

describe('public ratings (ADR 0027)', () => {
  const none = { tmdbId: null, imdbId: null, tmdb: null, tmdbVotes: null, imdb: null, imdbVotes: null, rottenTomatoes: null, metacritic: null, checkedAt: null }

  it('shows one badge per site that has a rating, with a link to TMDB and IMDb', () => {
    const badges = publicRatingBadges({ ...none, tmdbId: 95396, imdbId: 'tt11280740', tmdb: 8.4, tmdbVotes: 1520, imdb: 8.7, rottenTomatoes: 96, metacritic: 83 }, 'series')
    assert.deepEqual(badges.map(b => [b.site, b.value, b.url]), [
      ['TMDB', '8,4', 'https://www.themoviedb.org/tv/95396'],
      ['IMDb', '8,7', 'https://www.imdb.com/title/tt11280740/'],
      ['Rotten Tomatoes', '96 %', null],
      ['Metacritic', '83', null],
    ])
    assert.match(badges[0]!.label, /^TMDB : 8,4 sur 10, 1\s520 votes$/)
  })

  it('says why there is nothing to show', () => {
    assert.equal(publicRatingsStatus(none), 'Pas encore récupérées.')
    assert.match(publicRatingsStatus({ ...none, checkedAt: '2026-11-29T10:00:00Z' }), /introuvable/)
    assert.equal(publicRatingsStatus({ ...none, tmdbId: 1, checkedAt: '2026-11-29T10:00:00Z' }), 'Pas encore assez de votes.')
    assert.equal(publicRatingsStatus({ ...none, imdb: 7, checkedAt: '2026-11-29T10:00:00Z' }), '')
  })

  it('reads a TMDB id typed or pasted as an address', () => {
    assert.equal(parseTmdbId(' 976893 '), 976893)
    assert.equal(parseTmdbId('https://www.themoviedb.org/movie/976893-perfect-days?language=fr'), 976893)
    assert.equal(parseTmdbId('themoviedb.org/fr-FR/tv/95396'), 95396)
    assert.equal(parseTmdbId('https://www.imdb.com/title/tt123/'), null)
    assert.equal(parseTmdbId('0'), null)
    assert.equal(parseTmdbId(''), null)
  })
})
