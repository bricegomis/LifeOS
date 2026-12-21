/** Video games module (ADR 0042): what the API returns and accepts. */

export type VideoGameState = 'suggested' | 'wanted' | 'toplay' | 'playing' | 'done' | 'dropped' | 'notwanted'

/** One profile of the household and what it thinks of the game; rating and comment null = not rated. */
export interface VideoGameRatingDto {
  memberProfileId: string
  profileName: string
  rating: number | null
  comment: string | null
}

/** IGDB's data (not the household's): players' and press ratings out of 100; null = unknown. */
export interface VideoGameIgdbDto {
  id: number | null
  rating: number | null
  votes: number | null
  criticRating: number | null
  /** When IGDB last answered; null = to look up. */
  checkedAt: string | null
  url: string | null
}

export interface VideoGameDto {
  id: string
  title: string
  year: number | null
  developer: string | null
  publisher: string | null
  /** Codes of the fixed list (pc, switch, ps5…). */
  platforms: string[]
  genres: string[]
  minPlayers: number | null
  maxPlayers: number | null
  /** Codes of the fixed list (solo, coop-local…). */
  modes: string[]
  pegi: number | null
  description: string | null
  notes: string | null
  state: VideoGameState
  veryWanted: boolean
  droppedReason: string | null
  notWantedReason: string | null
  suggestedOn: string | null
  suggestionReason: string | null
  hoursPlayed: number | null
  progress: number | null
  lastPlayedOn: string | null
  finishedOn: string[]
  hasImage: boolean
  mean: number | null
  /** « Aimé de tous » : every profile rated it 7 or more. */
  lovedByAll: boolean
  /** One line per profile of the household, in the household's order. */
  ratings: VideoGameRatingDto[]
  igdb: VideoGameIgdbDto
  updatedAt: string
}

export interface VideoGameRequest {
  title: string
  year: number | null
  developer: string | null
  publisher: string | null
  platforms: string[]
  genres: string[]
  minPlayers: number | null
  maxPlayers: number | null
  modes: string[]
  pegi: number | null
  description: string | null
  notes: string | null
}

export interface VideoGameCreateRequest extends VideoGameRequest {
  /** toplay, wanted or notwanted. */
  state: 'toplay' | 'wanted' | 'notwanted'
}

export interface VideoGameProgressRequest {
  hours: number | null
  progress: number | null
  lastPlayedOn: string | null
  /** Replaces the finished days when given. */
  finishedOn: string[] | null
}
