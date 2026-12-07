/** Food needs (ADR 0030), as the API returns them from /api/food/needs. */
export type NeedLevel = 'avoid' | 'limit' | 'reintroduce'
export type TrialVerdict = 'good' | 'mild' | 'bad'

export interface NeedEntryDto {
  id: string
  kind: 'trial' | 'step'
  date: string
  foodId: string | null
  foodName: string | null
  foodArchived: boolean
  what: string | null
  portion: string | null
  verdict: TrialVerdict | null
  note: string | null
  fromStep: string | null
  toStep: string | null
}

export interface NeedRuleDto {
  id: string
  profileId: string
  subject: string
  level: NeedLevel
  detail: string | null
  /** The current step, only while reintroducing. */
  step: string | null
  stepSince: string | null
  trialsOfStep: number
  goodOfStep: number
  mildOfStep: number
  badOfStep: number
  /** Newest first. */
  journal: NeedEntryDto[]
}

export interface ProfileNeedsDto {
  profileId: string
  profileName: string
  notes: string | null
  rules: NeedRuleDto[]
}

export interface KitchenEquipmentDto {
  id: string
  name: string
  has: boolean
  detail: string | null
}

export interface FoodNeedsDto {
  profiles: ProfileNeedsDto[]
  equipment: KitchenEquipmentDto[]
  habits: string | null
}

/** A trial made with one food, for the food page. */
export interface FoodTrialDto {
  id: string
  ruleId: string
  ruleSubject: string
  profileId: string
  profileName: string
  date: string
  what: string | null
  portion: string | null
  verdict: TrialVerdict
  note: string | null
}

export interface NeedRuleRequest {
  subject: string
  level: NeedLevel
  detail: string | null
  step: string | null
}

export interface NeedRuleCreateRequest extends NeedRuleRequest { profileId: string }

export interface NeedTrialRequest {
  date: string | null
  foodId: string | null
  what: string | null
  portion: string | null
  verdict: TrialVerdict
  note: string | null
}

export interface KitchenEquipmentRequest {
  name: string
  has: boolean
  detail: string | null
}
