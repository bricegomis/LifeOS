/** VO2max estimated by the watch on one day (ADR 0019). */
export interface Vo2MaxDto { date: string, sport: 'running' | 'cycling', sportLabel: string, value: number }

export type GarminState = 'never' | 'ok' | 'mfa_requested' | 'code_refused' | 'code_expired' | 'credentials_refused' | 'error'

/** The Garmin connection of the account, reported by the garmin-sync service. */
export interface GarminStatusDto {
  state: GarminState
  stateLabel: string
  message: string | null
  waitsForCode: boolean
  lastSeenAt: string | null
  lastSuccessAt: string | null
  lastSuccessSummary: string | null
  lastErrorAt: string | null
  lastError: string | null
  nextSyncAt: string | null
  syncRequested: boolean
  reconnectRequested: boolean
  codePending: boolean
}

export interface ImportTokenDto { id: string, name: string, hint: string, memberProfileId: string, createdAt: string, lastUsedAt: string | null }
/** The secret is shown once. */
export interface CreatedImportTokenDto { info: ImportTokenDto, token: string }
