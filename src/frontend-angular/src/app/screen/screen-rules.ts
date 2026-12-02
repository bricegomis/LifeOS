import type { Production, ScreenEpisodeDto, ScreenKind, ScreenPublicRatingsDto, ScreenState, ScreenTitleDto, ScreenViewingDto } from './screen.models.ts'

const MONTHS = ['janv.', 'févr.', 'mars', 'avr.', 'mai', 'juin', 'juil.', 'août', 'sept.', 'oct.', 'nov.', 'déc.']

export interface StateInfo { label: string, icon: string, tag: string }

/** Label, icon and `lo-tag` modifier of each state (ADR 0025). */
export const STATES: Record<ScreenState, StateInfo> = {
  suggested: { label: 'Suggéré', icon: 'smart_toy', tag: 'is-done' },
  towatch: { label: 'À voir', icon: 'bookmark', tag: '' },
  watching: { label: 'En cours', icon: 'play_circle', tag: 'is-warn' },
  uptodate: { label: 'À jour', icon: 'update', tag: 'is-ok' },
  watched: { label: 'Vu', icon: 'check_circle', tag: 'is-ok' },
  abandoned: { label: 'Abandonné', icon: 'pause_circle', tag: 'is-off' },
  notwanted: { label: 'Pas pour moi', icon: 'do_not_disturb_on', tag: 'is-off' },
}

export const KINDS: Record<ScreenKind, { label: string, plural: string, icon: string }> = {
  film: { label: 'Film', plural: 'Films', icon: 'movie' },
  series: { label: 'Série', plural: 'Séries', icon: 'tv' },
}

/** The production status of a series, and what it means. */
export const PRODUCTIONS: Record<Production, { label: string, help: string, icon: string, tag: string }> = {
  running: { label: 'En production', help: 'D’autres saisons peuvent venir', icon: 'autorenew', tag: '' },
  ended: { label: 'Terminée', help: 'La série a une vraie fin', icon: 'flag', tag: 'is-ok' },
  cancelled: { label: 'Annulée', help: 'Arrêtée par la production, sans vraie fin', icon: 'cancel', tag: 'is-off' },
}

export type ScreenTab = 'all' | 'suggested' | 'inprogress' | 'towatch' | 'watched' | 'abandoned' | 'notwanted'

/** The library's tabs, in order; « Tous » leaves the suggestions and « Pas pour moi » out, « En cours » holds « À jour ». */
export const TABS: { value: ScreenTab, label: string }[] = [
  { value: 'all', label: 'Tous' },
  { value: 'suggested', label: 'Suggérés' },
  { value: 'inprogress', label: 'En cours' },
  { value: 'towatch', label: 'À voir' },
  { value: 'watched', label: 'Vus' },
  { value: 'abandoned', label: 'Abandonnés' },
  { value: 'notwanted', label: 'Pas pour moi' },
]

const STATE_ORDER: Record<ScreenState, number> = { suggested: 0, watching: 1, uptodate: 2, towatch: 3, watched: 4, abandoned: 5, notwanted: 6 }

/** Lower case, without accents nor punctuation. */
export function normalize(text: string): string {
  return text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLocaleLowerCase('fr').replace(/[^\p{L}\p{N}]+/gu, ' ')
}

export interface LibraryFilter { tab: ScreenTab, query: string, kind: ScreenKind | null, cancelled: boolean, genre: string | null }

function matches(title: ScreenTitleDto, filter: Omit<LibraryFilter, 'tab'>): boolean {
  if (filter.kind && title.kind !== filter.kind) return false
  if (filter.cancelled && title.production !== 'cancelled') return false
  if (filter.genre && !title.genres.some(g => g.toLocaleLowerCase('fr') === filter.genre!.toLocaleLowerCase('fr'))) return false
  const words = normalize(filter.query).split(' ').filter(Boolean)
  if (!words.length) return true
  const text = normalize([title.title, ...title.genres].join(' '))
  return words.every(w => text.includes(w))
}

export function inTab(title: ScreenTitleDto, tab: ScreenTab): boolean {
  switch (tab) {
    case 'all': return title.state !== 'suggested' && title.state !== 'notwanted'
    case 'inprogress': return title.state === 'watching' || title.state === 'uptodate'
    default: return title.state === tab
  }
}

/** Suggested first, then in progress, up to date, to watch, watched, abandoned, not for me; by title within a state. */
export function sortTitles(titles: ScreenTitleDto[]): ScreenTitleDto[] {
  return [...titles].sort((a, b) => STATE_ORDER[a.state] - STATE_ORDER[b.state] || a.title.localeCompare(b.title, 'fr'))
}

/** The titles of the tab that match the search and the chips. */
export function filterTitles(titles: ScreenTitleDto[], filter: LibraryFilter): ScreenTitleDto[] {
  return sortTitles(titles.filter(t => inTab(t, filter.tab) && matches(t, filter)))
}

/** How many titles each tab holds with the current search and chips. */
export function tabCounts(titles: ScreenTitleDto[], filter: Omit<LibraryFilter, 'tab'>): Record<ScreenTab, number> {
  const shown = titles.filter(t => matches(t, filter))
  return Object.fromEntries(TABS.map(t => [t.value, shown.filter(title => inTab(title, t.value)).length])) as Record<ScreenTab, number>
}

/**
 * Series to go on with, for the strip on top of the library: in progress with a next episode, the most recently
 * started first.
 */
export function continuing(titles: ScreenTitleDto[]): ScreenTitleDto[] {
  return titles.filter(t => t.kind === 'series' && t.state === 'watching' && t.nextEpisode)
    .sort((a, b) => (b.startedOn ?? '').localeCompare(a.startedOn ?? '') || a.title.localeCompare(b.title, 'fr'))
}

/** Every genre used, in alphabetical order, case ignored. */
export function genresOf(titles: ScreenTitleDto[]): string[] {
  const seen = new Map<string, string>()
  for (const g of titles.flatMap(t => t.genres)) if (!seen.has(g.toLocaleLowerCase('fr'))) seen.set(g.toLocaleLowerCase('fr'), g)
  return [...seen.values()].sort((a, b) => a.localeCompare(b, 'fr'))
}

/** "S2 É5". */
export function episodeCode(episode: Pick<ScreenEpisodeDto, 'season' | 'number'>): string {
  return `S${episode.season} É${episode.number}`
}

/** "Épisode 5" when the episode has no title. */
export function episodeTitle(episode: Pick<ScreenEpisodeDto, 'number' | 'title'>): string {
  return episode.title || `Épisode ${episode.number}`
}

/** "2 h 46", "45 min". */
export function durationLabel(minutes: number | null): string {
  if (!minutes) return ''
  const h = Math.floor(minutes / 60)
  const m = minutes % 60
  if (!h) return `${m} min`
  return `${h} h ${String(m).padStart(2, '0')}`
}

/** "28 nov. 2026". */
export function dateLabel(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number)
  return `${d} ${MONTHS[(m ?? 1) - 1]} ${y}`
}

/** "28 nov." this year, "28 nov. 2024" otherwise. */
export function shortDate(iso: string, today: string): string {
  const [y, m, d] = iso.split('-').map(Number)
  return `${d} ${MONTHS[(m ?? 1) - 1]}${String(y) === today.slice(0, 4) ? '' : ` ${y}`}`
}

/** "3 saisons, 26 épisodes". */
export function seasonsLabel(title: ScreenTitleDto): string {
  const s = title.seasons.length
  const e = title.episodesTotal
  if (!s) return 'Aucune saison'
  return `${s} saison${s > 1 ? 's' : ''}, ${e} épisode${e > 1 ? 's' : ''}`
}

/** One short line under the title on a card: "Prochain S2 É7", "2024 · 9/10", "2023 · 2 h 04", "4 saisons". */
export function cardMeta(title: ScreenTitleDto): string {
  if (title.state === 'watching' && title.nextEpisode) return `Prochain ${episodeCode(title.nextEpisode)}`
  const bits: string[] = []
  if (title.year) bits.push(String(title.year))
  if (title.lastRating !== null) bits.push(`${title.lastRating}/10`)
  else if (title.kind === 'film' && title.durationMinutes) bits.push(durationLabel(title.durationMinutes))
  else if (title.kind === 'series' && title.seasons.length) return `${title.seasons.length} saison${title.seasons.length > 1 ? 's' : ''}`
  return bits.join(' · ')
}

/** "Série · 2022 · SF, Thriller", with « Annulée » for a cancelled series. */
export function listMeta(title: ScreenTitleDto): string {
  const bits = [KINDS[title.kind].label]
  if (title.year) bits.push(String(title.year))
  if (title.production === 'cancelled') bits.push('Annulée')
  if (title.genres.length) bits.push(title.genres.join(', '))
  return bits.join(' · ')
}

/** "Série · 2022", "Film · 2024 · 2 h 46". */
export function infoLine(title: ScreenTitleDto): string {
  const bits = [KINDS[title.kind].label]
  if (title.year) bits.push(String(title.year))
  if (title.kind === 'film' && title.durationMinutes) bits.push(durationLabel(title.durationMinutes))
  return bits.join(' · ')
}

/** The sentence next to the state on a title page. */
export function stateDetail(title: ScreenTitleDto): string {
  const last = title.viewings.at(-1)
  switch (title.state) {
    case 'suggested': return title.suggestedOn ? `Suggéré par Claude le ${dateLabel(title.suggestedOn)}` : 'Suggéré par Claude'
    case 'towatch': return title.kind === 'series' ? 'Coche un épisode pour commencer' : 'Dans ta liste à voir'
    case 'watching':
      if (title.kind === 'series' && !title.nextEpisode) return 'Tous les épisodes sont vus : termine le visionnage'
      return title.nextEpisode ? `Prochain : ${episodeCode(title.nextEpisode)} · ${title.episodesSeen} vus sur ${title.episodesTotal}` : 'En cours'
    case 'uptodate': return 'Tous les épisodes connus sont vus, en attente de la suite'
    case 'watched':
      if (title.watchCount > 1) return `Vu ${title.watchCount} fois`
      return last?.finishedOn ? `Le ${dateLabel(last.finishedOn)}` : 'Date inconnue'
    case 'abandoned': return last?.abandonReason ?? (last?.finishedOn ? `Le ${dateLabel(last.finishedOn)}` : '')
    case 'notwanted': return title.notWantedReason ?? 'Claude ne le proposera plus'
  }
}

/** "1er visionnage · Vu", or "Vu" alone when there is one viewing. */
export function viewingTitle(viewing: ScreenViewingDto, index: number, count: number): string {
  const outcome = viewing.outcome === 'watching' ? 'En cours' : viewing.outcome === 'watched' ? 'Vu' : 'Abandonné'
  if (count < 2) return outcome
  return `${index === 0 ? '1er' : `${index + 1}e`} visionnage · ${outcome}`
}

/** "Du 2 oct. 2026 au 20 oct. 2026", "Le 2 oct. 2026", "Commencé le …", "Dates inconnues"; plus the episodes ticked. */
export function viewingDates(viewing: ScreenViewingDto, kind: ScreenKind): string {
  const { startedOn: start, finishedOn: end } = viewing
  let dates: string
  if (viewing.outcome === 'watching') dates = start ? `Commencé le ${dateLabel(start)}` : 'En cours'
  else if (start && end) dates = start === end ? `Le ${dateLabel(end)}` : `Du ${dateLabel(start)} au ${dateLabel(end)}`
  else if (end) dates = `Le ${dateLabel(end)}`
  else if (start) dates = `Commencé le ${dateLabel(start)}`
  else dates = 'Dates inconnues'
  if (kind === 'series' && viewing.episodesSeen) dates += ` · ${viewing.episodesSeen} épisode${viewing.episodesSeen > 1 ? 's' : ''}`
  return dates
}

/** "S1 9/10 · S2 7/10". */
export function seasonRatingsLabel(viewing: ScreenViewingDto): string {
  return viewing.seasonRatings.map(r => `S${r.season} ${r.rating}/10`).join(' · ')
}

/** The episodes ticked by « Vu jusqu'ici » on this one: it and every episode before it not seen yet. */
export function upToCount(title: ScreenTitleDto, episode: ScreenEpisodeDto): number {
  let count = 0
  for (const season of title.seasons) {
    for (const e of season.episodes ?? []) {
      if (!e.seen) count++
      if (e.id === episode.id) return count
    }
  }
  return count
}

/** Episodes can be ticked or unticked: the viewing shown is in progress, or none started yet. */
export function canTick(title: ScreenTitleDto): boolean {
  return title.kind === 'series' && ['towatch', 'notwanted', 'watching', 'uptodate'].includes(title.state)
}

/** An optimistic copy with one episode ticked or unticked, until the API answers. */
export function withTick(title: ScreenTitleDto, episodeId: string, seen: boolean, today: string): ScreenTitleDto {
  const seasons = title.seasons.map(s => {
    const episodes = s.episodes?.map(e => e.id === episodeId ? { ...e, seen, watchedOn: seen ? today : null } : e) ?? null
    return { ...s, episodes, seen: episodes ? episodes.filter(e => e.seen).length : s.seen }
  })
  return { ...title, seasons, episodesSeen: seasons.reduce((n, s) => n + s.seen, 0) }
}

/** Genres typed as "SF, Thriller ; Comédie": trimmed, without duplicates (case ignored), 10 at most. */
export function parseGenres(text: string): string[] {
  const seen = new Map<string, string>()
  for (const part of text.split(/[,;]/).map(p => p.trim()).filter(Boolean)) if (!seen.has(part.toLocaleLowerCase('fr'))) seen.set(part.toLocaleLowerCase('fr'), part)
  return [...seen.values()].slice(0, 10)
}

/** A whole number typed in a field; empty or invalid = none. */
export function parseWhole(text: string | number | null): number | null {
  if (text === null || text === '') return null
  const value = typeof text === 'number' ? text : Number(String(text).trim())
  return Number.isInteger(value) && value > 0 ? value : null
}

/** First letter of the title, for a title without a poster. */
export function initial(title: string): string {
  return (title.trim().match(/\p{L}|\p{N}/u)?.[0] ?? '?').toLocaleUpperCase('fr')
}

/** Today as yyyy-MM-dd in the browser's time zone (the API checks the Paris day). */
export function localToday(now = new Date()): string {
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`
}

/** The library's quick « Vu » tick is on when the last viewing went to the end. */
export function isSeen(title: ScreenTitleDto): boolean {
  return title.state === 'watched'
}

/**
 * What the quick « Vu » tick does: a film gets a viewing of today and a series in progress closes its viewing
 * (`finish`); any other series gets a viewing already over with every episode ticked (`past`).
 */
export function seenAction(title: ScreenTitleDto): 'finish' | 'past' {
  return title.kind === 'film' || title.state === 'watching' || title.state === 'uptodate' ? 'finish' : 'past'
}

/** The viewing the quick tick removes when unticked: the last one, seen to the end. */
export function lastSeenViewing(title: ScreenTitleDto): ScreenViewingDto | null {
  const last = title.viewings.at(-1)
  return last?.outcome === 'watched' ? last : null
}

/** Unticking asks first when it would lose more than the tick: a rating, a review, or a series followed episode by episode. */
export function untickLoses(title: ScreenTitleDto, viewing: ScreenViewingDto): string | null {
  const lost = [
    viewing.rating !== null ? `la note ${viewing.rating}/10` : '',
    viewing.review ? 'l’avis' : '',
    title.kind === 'series' && viewing.startedOn ? 'les épisodes cochés' : '',
  ].filter(Boolean)
  if (!lost.length) return null
  return lost.length === 1 ? lost[0]! : `${lost.slice(0, -1).join(', ')} et ${lost.at(-1)}`
}

// Public ratings (ADR 0027)

export interface PublicRatingBadge { site: string, value: string, votes: string, url: string | null, label: string }

/** One badge per site that has a rating: TMDB and IMDb on 10 (« 7,8 »), Rotten Tomatoes and Metacritic on 100 (« 96 % », « 80 »). */
export function publicRatingBadges(r: ScreenPublicRatingsDto, kind: ScreenKind): PublicRatingBadge[] {
  const badges: PublicRatingBadge[] = []
  const tmdbUrl = r.tmdbId ? `https://www.themoviedb.org/${kind === 'series' ? 'tv' : 'movie'}/${r.tmdbId}` : null
  const imdbUrl = r.imdbId ? `https://www.imdb.com/title/${r.imdbId}/` : null
  const tenth = (n: number) => n.toLocaleString('fr-FR', { minimumFractionDigits: 1, maximumFractionDigits: 1 })
  if (r.tmdb !== null) badges.push(badge('TMDB', tenth(r.tmdb), r.tmdbVotes, tmdbUrl, `sur 10`))
  if (r.imdb !== null) badges.push(badge('IMDb', tenth(r.imdb), r.imdbVotes, imdbUrl, `sur 10`))
  if (r.rottenTomatoes !== null) badges.push(badge('Rotten Tomatoes', `${r.rottenTomatoes} %`, null, null, 'des critiques positives'))
  if (r.metacritic !== null) badges.push(badge('Metacritic', String(r.metacritic), null, null, 'sur 100'))
  return badges
}

function badge(site: string, value: string, votes: number | null, url: string | null, scale: string): PublicRatingBadge {
  const count = votes ? `${votes.toLocaleString('fr-FR')} vote${votes > 1 ? 's' : ''}` : ''
  return { site, value, votes: count, url, label: `${site} : ${value} ${scale}${count ? `, ${count}` : ''}` }
}

/** The line under the badges: why there is nothing yet, or nothing found. */
export function publicRatingsStatus(r: ScreenPublicRatingsDto): string {
  if (publicRatingBadges(r, 'film').length) return ''
  if (r.checkedAt === null) return 'Pas encore récupérées.'
  return r.tmdbId || r.imdbId ? 'Pas encore assez de votes.' : 'Titre introuvable sur les sites de notes : corrige la correspondance.'
}

/** A TMDB id typed or pasted: « 976893 », « themoviedb.org/movie/976893-perfect-days » or « /tv/95396 ». Null when unreadable. */
export function parseTmdbId(text: string): number | null {
  const value = text.trim()
  const match = /^\d+$/.test(value) ? value : /themoviedb\.org\/(?:[a-z]{2}(?:-[A-Z]{2})?\/)?(?:movie|tv)\/(\d+)/.exec(value)?.[1]
  if (!match) return null
  const id = Number(match)
  return Number.isSafeInteger(id) && id > 0 && id <= 2147483647 ? id : null
}
