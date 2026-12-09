import type { BuildInfo } from '../build-info'

export interface BuildInfoDto extends BuildInfo {
  component: 'api'
}

/** An assistant (Claude) allowed to act on LifeOS through the MCP endpoint (ADR 0011). */
export interface AssistantConnectionDto {
  id: string
  clientName: string
  grantedAt: string | null
}

export interface MemberProfileDto {
  id: string
  displayName: string
  portionCoefficient: number
  /** « homme » or « femme », for the health catalogue's ranges (ADR 0033). */
  sex?: string | null
  birthDate?: string | null
  createdAt: string
  updatedAt: string
}

export interface ReviewDto {
  id: string
  foodItemId: string | null
  recipeId: string | null
  memberProfileId: string
  profileName: string | null
  score: number | null
  comment: string | null
  createdByUserId: string
  updatedAt: string
}

export interface SaveReviewRequest {
  memberProfileId: string
  score: number | null
  comment: string | null
}
