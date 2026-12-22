import type { BoardGameDto, GameBggDto, GameState } from './games.models.ts'

const MONTHS = ['janv.', 'févr.', 'mars', 'avr.', 'mai', 'juin', 'juil.', 'août', 'sept.', 'oct.', 'nov.', 'déc.']

export interface StateInfo { label: string, icon: string, tag: string }

/** Label, icon and `lo-tag` modifier of each state (ADR 0029). */
export const STATES: Record<GameState, StateInfo> = {
  suggested: { label: 'Suggéré', icon: 'smart_toy', tag: 'is-done' },
  home: { label: 'À la maison', icon: 'home', tag: 'is-ok' },
  wanted: { label: 'Envie', icon: 'bookmark', tag: '' },
  gone: { label: 'Plus à la maison', icon: 'logout', tag: 'is-off' },
  notwanted: { label: 'Pas envie', icon: 'do_not_disturb_on', tag: 'is-off' },
}

/** A tab of the library: the games of a state, or « Tous », which leaves the suggestions and « Pas envie » out. */
export type GameTab = 'all' | GameState

/** The library's tabs, in order; « Tous » first, as in every library (ADR 0041). */
export const TABS: { value: GameTab, label: string }[] = [
  { value: 'all', label: 'Tous' },
  { value: 'home', label: 'À la maison' },
  { value: 'wanted', label: 'Envies' },
  { value: 'suggested', label: 'Suggérés' },
  { value: 'gone', label: 'Plus à la maison' },
  { value: 'notwanted', label: 'Pas envie' },
]

/** The tab named in the address (`?tab=suggested`), « Tous » otherwise. */
export function tabOf(value: string | null): GameTab {
  return TABS.find(t => t.value === value)?.value ?? 'all'
}

const STATE_ORDER: Record<GameState, number> = { suggested: 0, home: 1, wanted: 2, gone: 3, notwanted: 4 }

/** The players chips: playable at this number, 6 = « 6 et plus ». */
export const PLAYER_CHIPS = [2, 3, 4, 5, 6]
export const DURATION_CHIPS = [{ value: 30, label: '30 min ou moins' }, { value: 60, label: '1 h ou moins' }]
export const AGE_CHIPS = [6, 8, 10]

/** Sort by name, household mean, BGG rating, or one profile's rating (its id). */
export type GameSort = 'name' | 'mean' | 'bgg' | { profileId: string }

export interface GameFilter {
  query: string
  players: number | null
  maxMinutes: number | null
  age: number | null
  category: string | null
  loved: boolean
}

export const NO_FILTER: GameFilter = { query: '', players: null, maxMinutes: null, age: null, category: null, loved: false }

/** Lower case, without accents nor punctuation. */
export function normalize(text: string): string {
  return text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLocaleLowerCase('fr').replace(/[^\p{L}\p{N}]+/gu, ' ')
}

/**
 * The games of a tab: the games of that state, but an extension of the same state as its base game is only on its base
 * game's card (an extension « Envie » of a game at home is in the wanted tab).
 */
export function inTab(game: BoardGameDto, tab: GameTab, byId: ReadonlyMap<string, BoardGameDto>): boolean {
  if (tab === 'all' ? game.state === 'suggested' || game.state === 'notwanted' : game.state !== tab) return false
  const baseGame = game.baseGameId ? byId.get(game.baseGameId) : undefined
  return !baseGame || baseGame.state !== game.state
}

/** Playable at `players`; 6 means « 6 et plus ». An unknown player count matches nothing. */
export function playableAt(game: Pick<BoardGameDto, 'minPlayers' | 'maxPlayers'>, players: number): boolean {
  const { minPlayers: min, maxPlayers: max } = game
  if (min === null && max === null) return false
  if (min !== null && min > players) return false
  if (players >= 6) return max === null || max >= 6
  return max === null || max >= players
}

export function matches(game: BoardGameDto, filter: GameFilter): boolean {
  if (filter.players !== null && !playableAt(game, filter.players)) return false
  if (filter.maxMinutes !== null) {
    const length = game.maxMinutes ?? game.minMinutes
    if (length === null || length > filter.maxMinutes) return false
  }
  if (filter.age !== null && (game.minAge === null || game.minAge > filter.age)) return false
  if (filter.category && !game.categories.some(c => c.toLocaleLowerCase('fr') === filter.category!.toLocaleLowerCase('fr'))) return false
  if (filter.loved && !game.lovedByAll) return false
  const words = normalize(filter.query).split(' ').filter(Boolean)
  if (!words.length) return true
  const text = normalize([game.name, game.authors ?? '', ...game.categories, ...game.extensions.map(e => e.name)].join(' '))
  return words.every(w => text.includes(w))
}

/** By state (at home first) then name, or by rating, highest first and unknown last; very wanted games lead their state. */
export function sortGames(games: BoardGameDto[], sort: GameSort): BoardGameDto[] {
  const value = (game: BoardGameDto): number | null => {
    if (sort === 'mean') return game.mean
    if (sort === 'bgg') return game.bgg.rating
    if (sort === 'name') return null
    return game.ratings.find(r => r.memberProfileId === sort.profileId)?.rating ?? null
  }
  return [...games].sort((a, b) => {
    if (sort === 'name' && a.state !== b.state) return STATE_ORDER[a.state] - STATE_ORDER[b.state]
    if (a.state === b.state && a.veryWanted !== b.veryWanted) return a.veryWanted ? -1 : 1
    if (sort !== 'name') {
      const va = value(a), vb = value(b)
      if (va !== vb) {
        if (va === null) return 1
        if (vb === null) return -1
        return vb - va
      }
    }
    return a.name.localeCompare(b.name, 'fr', { sensitivity: 'base' })
  })
}

export function filterGames(games: BoardGameDto[], tab: GameTab, filter: GameFilter, sort: GameSort): BoardGameDto[] {
  const byId = new Map(games.map(g => [g.id, g]))
  return sortGames(games.filter(g => inTab(g, tab, byId) && (tab === 'suggested' ? matches(g, { ...NO_FILTER, query: filter.query }) : matches(g, filter))), sort)
}

/** Games per tab, with the filter (the suggestions only with the text). */
export function tabCounts(games: BoardGameDto[], filter: GameFilter): Record<GameTab, number> {
  const byId = new Map(games.map(g => [g.id, g]))
  const counts = { all: 0, suggested: 0, home: 0, wanted: 0, gone: 0, notwanted: 0 }
  for (const g of games) {
    for (const tab of TABS) {
      if (!inTab(g, tab.value, byId)) continue
      if (tab.value === 'suggested' ? matches(g, { ...NO_FILTER, query: filter.query }) : matches(g, filter)) counts[tab.value]++
    }
  }
  return counts
}

/** The categories used by the games, in alphabetical order. */
export function categoriesOf(games: BoardGameDto[]): string[] {
  const seen = new Map<string, string>()
  for (const c of games.flatMap(g => g.categories)) if (!seen.has(c.toLocaleLowerCase('fr'))) seen.set(c.toLocaleLowerCase('fr'), c)
  return [...seen.values()].sort((a, b) => a.localeCompare(b, 'fr', { sensitivity: 'base' }))
}

/** The household's profiles, read on the games (each game lists every profile). */
export function profilesOf(games: BoardGameDto[]): { id: string, name: string }[] {
  return games[0]?.ratings.map(r => ({ id: r.memberProfileId, name: r.profileName })) ?? []
}

/** « 2-4 joueurs », « 2 joueurs », « dès 2 joueurs », « jusqu'à 4 joueurs ». */
export function playersLabel(min: number | null, max: number | null): string {
  if (min === null && max === null) return ''
  if (min !== null && max !== null) return min === max ? `${min} joueur${min > 1 ? 's' : ''}` : `${min}-${max} joueurs`
  if (min !== null) return `Dès ${min} joueur${min > 1 ? 's' : ''}`
  return `Jusqu’à ${max} joueurs`
}

function minutes(value: number): string {
  if (value < 60) return `${value} min`
  const h = Math.floor(value / 60), m = value % 60
  return m ? `${h} h ${String(m).padStart(2, '0')}` : `${h} h`
}

/** « 30 min », « 30-45 min », « 1 h 30 », « 1-2 h ». */
export function durationLabel(min: number | null, max: number | null): string {
  if (min === null && max === null) return ''
  if (min === null || max === null || min === max) return minutes((min ?? max)!)
  if (max < 60) return `${min}-${max} min`
  if (min % 60 === 0 && max % 60 === 0) return `${min / 60}-${max / 60} h`
  return `${minutes(min)} à ${minutes(max)}`
}

export function ageLabel(age: number | null): string { return age === null ? '' : `Dès ${age} ans` }

/** A rating on 10 with a French decimal comma: « 7,5 ». */
export function ratingLabel(value: number | null): string {
  if (value === null) return '–'
  return Number.isInteger(value) ? String(value) : value.toFixed(1).replace('.', ',')
}

/** The grid card's line: players · duration. */
export function cardMeta(game: BoardGameDto): string {
  return [playersLabel(game.minPlayers, game.maxPlayers), durationLabel(game.minMinutes, game.maxMinutes)].filter(Boolean).join(' · ')
}

/** Under the name in lists: players, duration, age. */
export function infoLine(game: BoardGameDto): string {
  return [playersLabel(game.minPlayers, game.maxPlayers), durationLabel(game.minMinutes, game.maxMinutes), ageLabel(game.minAge)]
    .filter(Boolean).join(' · ')
}

export function dateLabel(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number)
  return `${d} ${MONTHS[(m ?? 1) - 1]} ${y}`
}

/** What the state says beyond its name. */
export function stateDetail(game: BoardGameDto): string {
  switch (game.state) {
    case 'wanted': return game.veryWanted ? 'Très envie' : ''
    case 'gone': return [game.goneOn ? `Depuis le ${dateLabel(game.goneOn)}` : '', game.goneReason ?? ''].filter(Boolean).join(' · ')
    case 'notwanted': return game.notWantedReason ?? ''
    case 'suggested': return game.suggestedOn ? `Suggéré le ${dateLabel(game.suggestedOn)}` : ''
    default: return ''
  }
}

/** The BoardGameGeek pill: « 7,8 » with its votes and rank, or why there is none. */
export function bggSummary(bgg: GameBggDto): { value: string, detail: string } {
  if (bgg.rating !== null) {
    const votes = bgg.votes !== null ? `${bgg.votes.toLocaleString('fr-FR')} votes` : ''
    return { value: ratingLabel(bgg.rating), detail: [votes, bgg.rank !== null ? `rang ${bgg.rank.toLocaleString('fr-FR')}` : ''].filter(Boolean).join(' · ') }
  }
  if (bgg.id !== null) return { value: '–', detail: 'Pas encore assez de votes' }
  return { value: '–', detail: bgg.checkedAt ? 'Jeu non trouvé : colle sa page BGG' : 'Pas encore cherché' }
}

/** A BoardGameGeek page (https://boardgamegeek.com/boardgame/13/catan) or its number; null when it is neither. */
export function parseBggId(text: string): number | null {
  const value = text.trim()
  if (/^\d{1,9}$/.test(value)) return Number(value) > 0 ? Number(value) : null
  const match = /^(?:https?:\/\/)?(?:www\.)?boardgamegeek\.com\/(?:boardgame|boardgameexpansion|thing)\/(\d{1,9})(?:[/?#]|$)/i.exec(value)
  return match && Number(match[1]) > 0 ? Number(match[1]) : null
}

/** Categories typed in one field, separated by commas; trimmed, without duplicates, 10 at most. */
export function parseCategories(text: string): string[] {
  const seen = new Map<string, string>()
  for (const part of text.split(/[,;]/).map(p => p.trim()).filter(Boolean)) if (!seen.has(part.toLocaleLowerCase('fr'))) seen.set(part.toLocaleLowerCase('fr'), part)
  return [...seen.values()].slice(0, 10)
}

/** A whole number typed in a field; empty = none, anything else invalid = NaN. */
export function parseWhole(text: string | number | null): number | null {
  if (text === null || String(text).trim() === '') return null
  const value = Number(String(text).trim())
  return Number.isInteger(value) && value > 0 ? value : Number.NaN
}

/** First letter of the name, for a game without a box. */
export function initial(name: string): string {
  return (name.trim().match(/\p{L}|\p{N}/u)?.[0] ?? '?').toLocaleUpperCase('fr')
}

/** The game with one profile's rating replaced, mean and « aimé de tous » recomputed (the optimistic star). */
export function withRating(game: BoardGameDto, profileId: string, rating: number | null): BoardGameDto {
  const ratings = game.ratings.map(r => r.memberProfileId === profileId ? { ...r, rating } : r)
  const given = ratings.map(r => r.rating).filter((r): r is number => r !== null)
  const mean = given.length ? Math.round(given.reduce((a, b) => a + b, 0) / given.length * 10) / 10 : null
  return { ...game, ratings, mean, lovedByAll: ratings.length > 0 && ratings.every(r => r.rating !== null && r.rating >= 7) }
}
