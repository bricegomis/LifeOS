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

/** A profile who saw a viewing, with their own rating 0..10 and review. */
export interface ScreenViewerDto {
  memberProfileId: string
  rating: number | null
  review: string | null
}

export interface ScreenViewingDto {
  id: string
  outcome: ViewingOutcome
  startedOn: string | null
  finishedOn: string | null
  /** Who saw it, the main profile first; a series viewing has one. */
  viewers: ScreenViewerDto[]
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

/** Where a profile of the household stands with the title. */
export interface ScreenProfileStateDto {
  memberProfileId: string
  name: string
  /** The profile's own state: their last viewing decides, else the household's marks (suggested, not wanted). */
  state: ScreenState
  /** Seen to the end at least once. */
  seen: boolean
  watchCount: number
  lastRating: number | null
  lastFinishedOn: string | null
}

/**
 * A title of the household (ADR 0025). `state`, `lastRating`, `watchCount` and `lastFinishedOn` are the main profile's (the
 * user's); every profile's own are in `profiles`, the main one first.
 */
export interface ScreenTitleDto {
  id: string
  kind: ScreenKind
  title: string
  year: number | null
  durationMinutes: number | null
  production: Production | null
  genres: string[]
  notes: string | null
  /** The French plot summary: TMDB's synopsis, or written by hand or by Claude. */
  summary: string | null
  summaryFromTmdb: boolean
  state: ScreenState
  notWantedReason: string | null
  suggestedOn: string | null
  suggestionReason: string | null
  /** The profiles the suggestion was made for. */
  suggestedFor: string[]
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
  profiles: ScreenProfileStateDto[]
  updatedAt: string
}

export interface ScreenTitleRequest {
  title: string
  year: number | null
  durationMinutes: number | null
  production: Production | null
  genres: string[]
  notes: string | null
  /** Null keeps the summary as it is, an empty string removes it. */
  summary?: string | null
}

export interface ScreenTitleCreateRequest extends ScreenTitleRequest {
  kind: ScreenKind
  state: 'towatch' | 'watched' | 'notwanted'
}

export interface ScreenViewerRequest { memberProfileId: string, rating: number | null, review: string | null }
/** Without viewers, the main profile alone. */
export interface ScreenFinishRequest { day: string | null, viewers: ScreenViewerRequest[] }
/** Without profiles, the main profile alone (a series: the profile following it). */
export interface ScreenAbandonRequest { day: string | null, reason: string | null, profileIds: string[] | null }
export interface ScreenPastViewingRequest {
  outcome: 'watched' | 'abandoned'
  startedOn: string | null
  finishedOn: string | null
  reason: string | null
  allEpisodes: boolean
  viewers: ScreenViewerRequest[]
}
/** The viewers replace the previous list. */
export interface ScreenViewingUpdateRequest {
  startedOn: string | null
  finishedOn: string | null
  reason: string | null
  viewers: ScreenViewerRequest[]
}
