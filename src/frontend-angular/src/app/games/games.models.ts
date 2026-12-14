/** Board games module (ADR 0029): what the API returns and accepts. */

export type GameState = 'suggested' | 'home' | 'wanted' | 'gone' | 'notwanted'

/** One profile of the household and what it thinks of the game; rating and comment null = not rated. */
export interface GameRatingDto {
  memberProfileId: string
  profileName: string
  rating: number | null
  comment: string | null
}

/** BoardGameGeek's users (not the household); null = unknown. */
export interface GameBggDto {
  id: number | null
  rating: number | null
  votes: number | null
  rank: number | null
  /** When BGG last answered; null = to look up. */
  checkedAt: string | null
  url: string | null
}

export interface GameExtensionDto {
  id: string
  name: string
  state: GameState
  veryWanted: boolean
  mean: number | null
  hasImage: boolean
}

export interface BoardGameDto {
  id: string
  baseGameId: string | null
  baseGameName: string | null
  name: string
  minPlayers: number | null
  maxPlayers: number | null
  minMinutes: number | null
  maxMinutes: number | null
  minAge: number | null
  year: number | null
  authors: string | null
  publisher: string | null
  categories: string[]
  /** What the game is about and how it plays, apart from the household's notes. */
  description: string | null
  notes: string | null
  state: GameState
  veryWanted: boolean
  goneOn: string | null
  goneReason: string | null
  notWantedReason: string | null
  suggestedOn: string | null
  suggestionReason: string | null
  hasImage: boolean
  mean: number | null
  /** « Aimé de tous » : every profile rated it 7 or more. */
  lovedByAll: boolean
  /** One line per profile of the household, in the household's order. */
  ratings: GameRatingDto[]
  extensions: GameExtensionDto[]
  bgg: GameBggDto
  updatedAt: string
}

export interface BoardGameRequest {
  name: string
  minPlayers: number | null
  maxPlayers: number | null
  minMinutes: number | null
  maxMinutes: number | null
  minAge: number | null
  year: number | null
  authors: string | null
  publisher: string | null
  categories: string[]
  /** What the game is about and how it plays, apart from the household's notes. */
  description: string | null
  notes: string | null
  baseGameId: string | null
}

export interface BoardGameCreateRequest extends BoardGameRequest {
  /** home, wanted or notwanted. */
  state: 'home' | 'wanted' | 'notwanted'
}
