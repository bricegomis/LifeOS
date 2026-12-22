import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { dateLabel, initial, parseLabels } from '../shared/ui/library-rules.ts'
import type { BookDto, BookReadingDto, BookSeriesDto } from './reading.models.ts'
import {
  cardMeta, filterBooks, filterSeries, genresOf, parseTome, readingDates, readingTitle, seriesLabel, seriesSummary, seriesTileMeta,
  stateDetail, tabCounts, tabOf,
} from './reading-rules.ts'

function book(over: Partial<BookDto>): BookDto {
  return {
    id: over.title ?? 'x', memberProfileId: 'p', title: 'Livre', authors: '', format: 'paper', genres: [], seriesId: null, seriesName: null,
    tome: null, notes: null, state: 'toread', notWantedReason: null, suggestedOn: null, suggestionReason: null, lastRating: null, readCount: 0, startedOn: null, lastFinishedOn: null,
    hasImage: false, readings: [], quotes: [], updatedAt: '', ...over,
  }
}

const reading = (over: Partial<BookReadingDto>): BookReadingDto =>
  ({ id: 'r', outcome: 'read', startedOn: null, finishedOn: null, rating: null, review: null, stopReason: null, ...over })

const library = [
  book({ title: 'Sapiens', authors: 'Yuval Noah Harari', format: 'ereader', genres: ['Essai'], state: 'stopped' }),
  book({ title: 'Dune', authors: 'Frank Herbert', genres: ['SF'], state: 'read', lastRating: 9, seriesName: 'Dune', tome: 1 }),
  book({ title: 'Les Enfants de Dune', authors: 'Frank Herbert', format: 'ereader', genres: ['sf'], state: 'reading' }),
  book({ title: 'Da Vinci Code', state: 'notwanted' }),
  book({ title: 'L’Étranger', authors: 'Albert Camus', state: 'toread' }),
]

describe('reading rules', () => {
  it('sorts by state then title and leaves « pas envie » out of « Tous »', () => {
    const all = { tab: 'all' as const, query: '', format: null, genre: null, loved: false }
    assert.deepEqual(filterBooks(library, all).map(b => b.title), ['Les Enfants de Dune', 'L’Étranger', 'Dune', 'Sapiens'])
    assert.deepEqual(filterBooks(library, { ...all, tab: 'notwanted' }).map(b => b.title), ['Da Vinci Code'])
    assert.deepEqual(filterBooks(library, { ...all, query: 'etranger camus' }).map(b => b.title), ['L’Étranger'])
    assert.deepEqual(filterBooks(library, { ...all, query: 'HERBERT', format: 'ereader' }).map(b => b.title), ['Les Enfants de Dune'])
    assert.deepEqual(filterBooks(library, { ...all, genre: 'SF' }).map(b => b.title), ['Les Enfants de Dune', 'Dune'])
    const counts = tabCounts(library, { query: '', format: null, genre: null, loved: false })
    assert.deepEqual([counts.all, counts.reading, counts.toread, counts.read, counts.stopped, counts.notwanted], [4, 1, 1, 1, 1, 1])
    assert.deepEqual(genresOf(library), ['Essai', 'SF'])
  })

  it('keeps the suggestions apart, searched by text only', () => {
    const books = [...library, book({ title: 'Hypérion', state: 'suggested', suggestedOn: '2026-12-22', suggestionReason: 'Tu as aimé Dune.' })]
    const all = { tab: 'all' as const, query: '', format: 'audio' as const, genre: 'SF', loved: true }
    assert.equal(tabOf('suggested'), 'suggested')
    assert.deepEqual(filterBooks(books, { ...all, format: null, genre: null, loved: false }).some(b => b.state === 'suggested'), false)
    assert.deepEqual(filterBooks(books, { ...all, tab: 'suggested' }).map(b => b.title), ['Hypérion'])
    assert.deepEqual(filterBooks(books, { ...all, tab: 'suggested', query: 'dune' }), [])
    assert.equal(tabCounts(books, all).suggested, 1)
    assert.equal(stateDetail(books.at(-1)!), 'Suggéré le 22 déc. 2026')
  })

  it('sorts by last rating or last reading, unknown last, and keeps only the loved ones', () => {
    const books = [book({ title: 'A', lastRating: 0 }), book({ title: 'B' }), book({ title: 'C', lastRating: 7, lastFinishedOn: '2026-01-02' }), book({ title: 'D', lastRating: 9, lastFinishedOn: '2025-01-02' })]
    const all = { tab: 'all' as const, query: '', format: null, genre: null, loved: false }
    assert.deepEqual(filterBooks(books, all, 'rating').map(b => b.title), ['D', 'C', 'A', 'B'])
    assert.deepEqual(filterBooks(books, all, 'recent').map(b => b.title), ['C', 'D', 'A', 'B'])
    assert.deepEqual(filterBooks(books, { ...all, loved: true }).map(b => b.title), ['C', 'D'])
  })

  it('labels dates, readings, series and cards', () => {
    assert.equal(dateLabel('2026-11-28'), '28 nov. 2026')
    assert.equal(readingDates(reading({ startedOn: '2026-10-02', finishedOn: '2026-10-20' })), 'Du 2 oct. 2026 au 20 oct. 2026')
    assert.equal(readingDates(reading({})), 'Dates inconnues')
    assert.equal(readingDates(reading({ outcome: 'stopped', finishedOn: '2026-04-10' })), 'Arrêté le 10 avr. 2026')
    assert.equal(readingTitle(reading({}), 0, 2), '1re lecture · Lu')
    assert.equal(readingTitle(reading({ outcome: 'reading' }), 1, 2), '2e lecture · En cours')
    assert.equal(readingTitle(reading({}), 0, 1), 'Lu')
    assert.equal(seriesLabel(library[1]!, 6), 'Dune · tome 1 sur 6')
    assert.equal(seriesLabel(book({ seriesName: 'Blacksad', tome: 2.5 })), 'Blacksad · tome 2,5')
    assert.equal(cardMeta(library[1]!), 'Papier')
    assert.equal(stateDetail(book({ state: 'read', readCount: 2 })), 'Lu 2 fois')
    assert.equal(stateDetail(book({ state: 'notwanted' })), 'Claude ne le proposera plus')
  })

  it('reads genres, tomes and initials as typed', () => {
    assert.deepEqual(parseLabels(' SF, polar ; sf ,, Essai'), ['SF', 'polar', 'Essai'])
    assert.equal(parseTome('2,5'), 2.5)
    assert.equal(parseTome(''), null)
    assert.equal(parseTome('-1'), null)
    assert.equal(initial(' « Dune »'), 'D')
  })
})

describe('series tab', () => {
  const series = (over: Partial<BookSeriesDto>): BookSeriesDto => ({
    id: 's', name: 'Série', totalTomes: null, bookCount: 0, readCount: 0, toReadCount: 0, missingTomes: [], hasImage: false, coverBookId: null,
    updatedAt: '', ...over,
  })

  it('reads the tab from the address, « Tous » otherwise', () => {
    assert.equal(tabOf('series'), 'series')
    assert.equal(tabOf('read'), 'read')
    assert.equal(tabOf('nimporte'), 'all')
    assert.equal(tabOf(null), 'all')
  })

  it('finds series by name, ignoring case and accents', () => {
    const list = [series({ id: '1', name: 'La Passe-miroir' }), series({ id: '2', name: 'Astérix' })]
    assert.deepEqual(filterSeries(list, 'asterix').map(s => s.id), ['2'])
    assert.deepEqual(filterSeries(list, '').map(s => s.id), ['1', '2'])
  })

  it('sums a series up with its missing tomes only when the total is known', () => {
    assert.equal(seriesSummary(series({ totalTomes: 6, bookCount: 3, readCount: 2, toReadCount: 1, missingTomes: [4, 5, 6] })),
      '6 tomes · 2 lus · 1 à lire · 3 manquants')
    assert.equal(seriesSummary(series({ bookCount: 1, readCount: 1 })), '1 livre · 1 lu · 0 à lire')
    assert.equal(seriesTileMeta(series({ totalTomes: 6, readCount: 2, missingTomes: [4, 5, 6] })), '2/6 lus · 3 manquants')
    assert.equal(seriesTileMeta(series({ totalTomes: 2, readCount: 1 })), '1/2 lu')
    assert.equal(seriesTileMeta(series({ bookCount: 3, readCount: 0 })), '3 livres · 0 lu')
  })
})
