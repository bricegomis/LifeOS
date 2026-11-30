/** Films and series module (ADR 0025): what the API returns and accepts. */

export type ScreenKind = 'film' | 'series'
export type Production = 'running' | 'ended' | 'cancelled'
export type ScreenState = 'suggested' | 'towatch' | 'watching' | 'uptodate' | 'watched' | 'abandoned' | 'notwanted'
export type ViewingOutcome = 'watching' | 'watched' | 'abandoned'

export interface ScreenEpisodeDto {
  id: string
  season: number
  number: number
  title: string | null
  airedOn: string | null
  /** Ticked in the viewing shown (in progress, else the last one). */
  seen: boolean
  watchedOn: string | null
}

export interface ScreenSeasonDto {
  number: number
  episodeCount: number
  seen: number
  /** The season's rating in the viewing shown. */
  rating: number | null
  /** Only on a single title. */
  episodes: ScreenEpisodeDto[] | null
}

export interface ScreenViewingDto {
  id: string
  outcome: ViewingOutcome
  startedOn: string | null
  finishedOn: string | null
  rating: number | null
  review: string | null
  abandonReason: string | null
  episodesSeen: number
  seasonRatings: { season: number, rating: number }[]
}

/** What the public thinks (ADR 0027): TMDB and IMDb on 10, Rotten Tomatoes and Metacritic on 100; null = unknown. */
export interface ScreenPublicRatingsDto {
  tmdbId: number | null
  imdbId: string | null
  tmdb: number | null
  tmdbVotes: number | null
  imdb: number | null
  imdbVotes: number | null
  rottenTomatoes: number | null
  metacritic: number | null
  /** When the rating sites last answered; null = not looked up yet. */
  checkedAt: string | null
}

export interface ScreenTitleDto {
  id: string
  memberProfileId: string
  kind: ScreenKind
  title: string
  year: number | null
  durationMinutes: number | null
  production: Production | null
  genres: string[]
  notes: string | null
  state: ScreenState
  notWantedReason: string | null
  suggestedOn: string | null
  suggestionReason: string | null
  lastRating: number | null
  watchCount: number
  episodesTotal: number
  episodesSeen: number
  nextEpisode: ScreenEpisodeDto | null
  startedOn: string | null
  lastFinishedOn: string | null
  hasImage: boolean
  publicRatings: ScreenPublicRatingsDto
  seasons: ScreenSeasonDto[]
  /** Oldest first. */
  viewings: ScreenViewingDto[]
  updatedAt: string
}

export interface ScreenTitleRequest {
  title: string
  year: number | null
  durationMinutes: number | null
  production: Production | null
  genres: string[]
  notes: string | null
}

export interface ScreenTitleCreateRequest extends ScreenTitleRequest {
  kind: ScreenKind
  state: 'towatch' | 'watched' | 'notwanted'
}

export interface ScreenFinishRequest { day: string | null, rating: number | null, review: string | null }
export interface ScreenAbandonRequest { day: string | null, reason: string | null }
export interface ScreenPastViewingRequest {
  outcome: 'watched' | 'abandoned'
  startedOn: string | null
  finishedOn: string | null
  rating: number | null
  review: string | null
  reason: string | null
  allEpisodes: boolean
}
export interface ScreenViewingUpdateRequest {
  startedOn: string | null
  finishedOn: string | null
  rating: number | null
  review: string | null
  reason: string | null
}
