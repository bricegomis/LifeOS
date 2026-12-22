import type { VideoGameDto, VideoGameIgdbDto, VideoGameState } from './video-games.models.ts'

const MONTHS = ['janv.', 'févr.', 'mars', 'avr.', 'mai', 'juin', 'juil.', 'août', 'sept.', 'oct.', 'nov.', 'déc.']

export interface StateInfo { label: string, icon: string, tag: string }

/** Label, icon and `lo-tag` modifier of each state (ADR 0042). */
export const STATES: Record<VideoGameState, StateInfo> = {
  suggested: { label: 'Suggéré', icon: 'smart_toy', tag: 'is-done' },
  wanted: { label: 'Envie', icon: 'bookmark', tag: '' },
  toplay: { label: 'À jouer', icon: 'sports_esports', tag: 'is-ok' },
  playing: { label: 'En cours', icon: 'play_arrow', tag: 'is-ok' },
  done: { label: 'Terminé', icon: 'check_circle', tag: 'is-done' },
  dropped: { label: 'Abandonné', icon: 'pause_circle', tag: 'is-off' },
  notwanted: { label: 'Pas envie', icon: 'do_not_disturb_on', tag: 'is-off' },
}

/** A tab of the library: the games of a state, or « Tous », which leaves the suggestions and « Pas envie » out. */
export type VideoGameTab = 'all' | VideoGameState

/** The library's tabs, in order; « Tous » first, as in every library (ADR 0041). */
export const TABS: { value: VideoGameTab, label: string }[] = [
  { value: 'all', label: 'Tous' },
  { value: 'toplay', label: 'À jouer' },
  { value: 'playing', label: 'En cours' },
  { value: 'wanted', label: 'Envies' },
  { value: 'suggested', label: 'Suggérés' },
  { value: 'done', label: 'Terminés' },
  { value: 'dropped', label: 'Abandonnés' },
  { value: 'notwanted', label: 'Pas envie' },
]

/** The tab named in the address (`?tab=suggested`), « Tous » otherwise. */
export function tabOf(value: string | null): VideoGameTab {
  return TABS.find(t => t.value === value)?.value ?? 'all'
}

const STATE_ORDER: Record<VideoGameState, number> = { suggested: 0, playing: 1, toplay: 2, wanted: 3, done: 4, dropped: 5, notwanted: 6 }

function inTab(game: VideoGameDto, tab: VideoGameTab): boolean {
  return tab === 'all' ? game.state !== 'suggested' && game.state !== 'notwanted' : game.state === tab
}

/** The fixed platforms (same codes as the API), in their order. */
export const PLATFORMS: { code: string, label: string }[] = [
  { code: 'pc', label: 'PC' }, { code: 'switch', label: 'Switch' }, { code: 'ps5', label: 'PS5' }, { code: 'ps4', label: 'PS4' },
  { code: 'xbox-series', label: 'Xbox Series' }, { code: 'xbox-one', label: 'Xbox One' }, { code: 'mobile', label: 'Mobile' }, { code: 'other', label: 'Autre' },
]

export const MODES: { code: string, label: string }[] = [
  { code: 'solo', label: 'Solo' }, { code: 'coop-local', label: 'Coop local' }, { code: 'coop-online', label: 'Coop en ligne' },
  { code: 'versus-local', label: 'Versus local' }, { code: 'versus-online', label: 'Versus en ligne' },
]

export const PEGI_AGES = [3, 7, 12, 16, 18]

export function platformLabel(code: string): string { return PLATFORMS.find(p => p.code === code)?.label ?? code }
export function modeLabel(code: string): string { return MODES.find(m => m.code === code)?.label ?? code }

/** Sort by title, household mean, IGDB rating, or one profile's rating (its id). */
export type VideoGameSort = 'title' | 'mean' | 'igdb' | { profileId: string }

export interface VideoGameFilter {
  query: string
  platform: string | null
  genre: string | null
  coop: boolean
  loved: boolean
}

export const NO_FILTER: VideoGameFilter = { query: '', platform: null, genre: null, coop: false, loved: false }

/** Lower case, without accents nor punctuation. */
export function normalize(text: string): string {
  return text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLocaleLowerCase('fr').replace(/[^\p{L}\p{N}]+/gu, ' ')
}

export function isCoop(game: Pick<VideoGameDto, 'modes'>): boolean { return game.modes.some(m => m.startsWith('coop')) }

export function matches(game: VideoGameDto, filter: VideoGameFilter): boolean {
  if (filter.platform && !game.platforms.includes(filter.platform)) return false
  if (filter.genre && !game.genres.some(g => g.toLocaleLowerCase('fr') === filter.genre!.toLocaleLowerCase('fr'))) return false
  if (filter.coop && !isCoop(game)) return false
  if (filter.loved && !game.lovedByAll) return false
  const words = normalize(filter.query).split(' ').filter(Boolean)
  if (!words.length) return true
  const text = normalize([game.title, game.developer ?? '', game.publisher ?? '', ...game.genres].join(' '))
  return words.every(w => text.includes(w))
}

/** By state (in progress first) then title, or by rating, highest first and unknown last; very wanted games lead their state. */
export function sortGames(games: VideoGameDto[], sort: VideoGameSort): VideoGameDto[] {
  const value = (game: VideoGameDto): number | null => {
    if (sort === 'mean') return game.mean
    if (sort === 'igdb') return game.igdb.rating
    if (sort === 'title') return null
    return game.ratings.find(r => r.memberProfileId === sort.profileId)?.rating ?? null
  }
  return [...games].sort((a, b) => {
    if (sort === 'title' && a.state !== b.state) return STATE_ORDER[a.state] - STATE_ORDER[b.state]
    if (a.state === b.state && a.veryWanted !== b.veryWanted) return a.veryWanted ? -1 : 1
    if (sort !== 'title') {
      const va = value(a), vb = value(b)
      if (va !== vb) {
        if (va === null) return 1
        if (vb === null) return -1
        return vb - va
      }
    }
    return a.title.localeCompare(b.title, 'fr', { sensitivity: 'base' })
  })
}

/** The suggestions are only searched by text, like the other libraries. */
export function filterGames(games: VideoGameDto[], tab: VideoGameTab, filter: VideoGameFilter, sort: VideoGameSort): VideoGameDto[] {
  return sortGames(games.filter(g => inTab(g, tab) && matches(g, tab === 'suggested' ? { ...NO_FILTER, query: filter.query } : filter)), sort)
}

export function tabCounts(games: VideoGameDto[], filter: VideoGameFilter): Record<VideoGameTab, number> {
  const counts: Record<VideoGameTab, number> = { all: 0, suggested: 0, wanted: 0, toplay: 0, playing: 0, done: 0, dropped: 0, notwanted: 0 }
  for (const g of games) {
    if (!matches(g, g.state === 'suggested' ? { ...NO_FILTER, query: filter.query } : filter)) continue
    counts[g.state]++
    if (inTab(g, 'all')) counts.all++
  }
  return counts
}

/** The household's profiles, read on the games (each game lists every profile). */
export function profilesOf(games: VideoGameDto[]): { id: string, name: string }[] {
  return games[0]?.ratings.map(r => ({ id: r.memberProfileId, name: r.profileName })) ?? []
}

/** Every genre used, in alphabetical order, case ignored. */
export function genresOf(games: VideoGameDto[]): string[] {
  const seen = new Map<string, string>()
  for (const g of games.flatMap(game => game.genres)) if (!seen.has(g.toLocaleLowerCase('fr'))) seen.set(g.toLocaleLowerCase('fr'), g)
  return [...seen.values()].sort((a, b) => a.localeCompare(b, 'fr'))
}

/** The platforms used by the games, in the fixed order. */
export function platformsOf(games: VideoGameDto[]): { code: string, label: string }[] {
  const used = new Set(games.flatMap(g => g.platforms))
  return PLATFORMS.filter(p => used.has(p.code))
}

/** « 1 joueur », « 1-4 joueurs », « Dès 2 joueurs », « Jusqu'à 4 joueurs ». */
export function playersLabel(min: number | null, max: number | null): string {
  if (min === null && max === null) return ''
  if (min !== null && max !== null) return min === max ? `${min} joueur${min > 1 ? 's' : ''}` : `${min}-${max} joueurs`
  if (min !== null) return `Dès ${min} joueur${min > 1 ? 's' : ''}`
  return `Jusqu’à ${max} joueurs`
}

/** « 12,5 h », « 40 h », « 0 h ». */
export function hoursLabel(hours: number | null): string {
  if (hours === null) return ''
  return `${Number.isInteger(hours) ? hours : hours.toFixed(1).replace('.', ',')} h`
}

/** A rating on 10 with a French decimal comma: « 7,5 ». */
export function ratingLabel(value: number | null): string {
  if (value === null) return '–'
  return Number.isInteger(value) ? String(value) : value.toFixed(1).replace('.', ',')
}

export function dateLabel(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number)
  return `${d} ${MONTHS[(m ?? 1) - 1]} ${y}`
}

/** The grid card's line: platforms, then the year. */
export function cardMeta(game: VideoGameDto): string {
  return [game.platforms.map(platformLabel).join(', '), game.year].filter(Boolean).join(' · ')
}

/** Under the title in lists: platforms, players, year. */
export function infoLine(game: VideoGameDto): string {
  return [game.platforms.map(platformLabel).join(', '), playersLabel(game.minPlayers, game.maxPlayers), game.year].filter(Boolean).join(' · ')
}

/** What the state says beyond its name. */
export function stateDetail(game: VideoGameDto): string {
  switch (game.state) {
    case 'wanted': return game.veryWanted ? 'Très envie' : ''
    case 'playing': return [hoursLabel(game.hoursPlayed), game.progress !== null ? `${game.progress} %` : ''].filter(Boolean).join(' · ')
    case 'done': return game.finishedOn.length ? `Terminé le ${dateLabel(game.finishedOn[game.finishedOn.length - 1]!)}` : ''
    case 'dropped': return game.droppedReason ?? ''
    case 'notwanted': return game.notWantedReason ?? ''
    case 'suggested': return game.suggestedOn ? `Suggéré le ${dateLabel(game.suggestedOn)}` : ''
    default: return ''
  }
}

/** The IGDB pill: the players' rating out of 100 with its votes and the press rating, or why there is none. */
export function igdbSummary(igdb: VideoGameIgdbDto): { value: string, detail: string } {
  if (igdb.rating !== null || igdb.criticRating !== null) {
    const players = igdb.rating !== null ? `Joueurs ${igdb.rating}${igdb.votes !== null ? ` (${igdb.votes.toLocaleString('fr-FR')} votes)` : ''}` : ''
    const press = igdb.criticRating !== null ? `Presse ${igdb.criticRating}` : ''
    return { value: String(igdb.rating ?? igdb.criticRating), detail: [players, press].filter(Boolean).join(' · ') }
  }
  if (igdb.id !== null) return { value: '–', detail: 'Pas encore de note' }
  return { value: '–', detail: igdb.checkedAt ? 'Jeu non trouvé : colle sa page IGDB' : 'Pas encore cherché' }
}

/** An IGDB page (https://www.igdb.com/games/hades), its slug or its number; null when it is none of them. */
export function parseIgdb(text: string): { id: number | null, slug: string | null } | null {
  const value = text.trim()
  if (/^\d{1,9}$/.test(value)) return Number(value) > 0 ? { id: Number(value), slug: null } : null
  const match = /^(?:https?:\/\/)?(?:www\.)?igdb\.com\/games\/([a-z0-9][a-z0-9\-_.]*)(?:[/?#]|$)/i.exec(value)
  return match ? { id: null, slug: match[1]!.toLowerCase() } : null
}

/** Genres typed in one field, separated by commas; trimmed, without duplicates, 10 at most. */
export function parseGenres(text: string): string[] {
  const seen = new Map<string, string>()
  for (const part of text.split(/[,;]/).map(p => p.trim()).filter(Boolean)) if (!seen.has(part.toLocaleLowerCase('fr'))) seen.set(part.toLocaleLowerCase('fr'), part)
  return [...seen.values()].slice(0, 10)
}

/** A whole number typed in a field; empty = none, anything else invalid = NaN. */
export function parseWhole(text: string | number | null): number | null {
  if (text === null || String(text).trim() === '') return null
  const value = Number(String(text).trim())
  return Number.isInteger(value) && value >= 0 ? value : Number.NaN
}

/** Hours typed with a dot or a comma, one decimal at most; empty = none, invalid = NaN. */
export function parseHours(text: string | number | null): number | null {
  if (text === null || String(text).trim() === '') return null
  const value = Number(String(text).trim().replace(',', '.'))
  if (!Number.isFinite(value) || value < 0 || value > 99999) return Number.NaN
  return Math.round(value * 10) / 10
}

/** First letter of the title, for a game without a cover. */
export function initial(title: string): string {
  return (title.trim().match(/\p{L}|\p{N}/u)?.[0] ?? '?').toLocaleUpperCase('fr')
}

/** The game with one profile's rating replaced, mean and « aimé de tous » recomputed (the optimistic star). */
export function withRating(game: VideoGameDto, profileId: string, rating: number | null): VideoGameDto {
  const ratings = game.ratings.map(r => r.memberProfileId === profileId ? { ...r, rating } : r)
  const given = ratings.map(r => r.rating).filter((r): r is number => r !== null)
  const mean = given.length ? Math.round(given.reduce((a, b) => a + b, 0) / given.length * 10) / 10 : null
  return { ...game, ratings, mean, lovedByAll: ratings.length > 0 && ratings.every(r => r.rating !== null && r.rating >= 7) }
}
