/**
 * Offline rules (ADR 0024): which reads are kept on the device for the day, and the queue of ticks made
 * without network. Pure functions; the storage lives in OfflineService.
 */

/** Reads of the home page kept on the device; their last copy is shown without network. */
const CACHED_READS = ['/tasks/today', '/sport/routines', '/sport/challenges', '/health/supplements', '/health/wellness',
  '/sport/sessions', '/sport/weeks', '/account/garmin', '/planning/meals', '/planning/sessions']

export function isCachedRead(path: string): boolean {
  return CACHED_READS.includes(path.split('?')[0] ?? '')
}

/** Key of a read: its path and its query, in a stable order. */
export function readKey(path: string, query: Record<string, unknown> = {}): string {
  const params = Object.entries(query).filter(([, value]) => value !== undefined && value !== null)
    .sort(([a], [b]) => a.localeCompare(b)).map(([key, value]) => `${key}=${String(value)}`)
  return params.length ? `${path}?${params.join('&')}` : path
}

/** A tick made without network, sent later in the order it was made. */
export interface QueuedTick {
  id: string
  method: 'POST'
  path: string
  body: unknown
  /** The home page's item key (`todo-…`) and the state shown meanwhile. */
  itemKey: string
  done: boolean
  label: string
  createdAt: string
}

/** Marks to show for the queued ticks: the last tick of an item wins. */
export function queuedMarks(queue: QueuedTick[]): Map<string, boolean> {
  const marks = new Map<string, boolean>()
  for (const tick of queue) marks.set(tick.itemKey, tick.done)
  return marks
}

/** « 2 coches et 1 note en attente ». */
export function waitingText(queue: readonly Pick<QueuedTick, 'itemKey'>[]): string {
  const notes = queue.filter(tick => tick.itemKey.startsWith('note-')).length
  const count = (n: number, word: string) => n ? `${n} ${word}${n > 1 ? 's' : ''}` : ''
  const parts = [count(queue.length - notes, 'coche'), count(notes, 'note')].filter(Boolean)
  return parts.length ? `${parts.join(' et ')} en attente` : ''
}

/** The request of a tick made offline on the home page, with the day it was made; null when it cannot wait. */
export function offlineTick(kind: string, id: string, done: boolean, today: string): Pick<QueuedTick, 'path' | 'body'> | null {
  const enc = encodeURIComponent
  if (kind === 'todo' && done) return { path: `/tasks/todos/${enc(id)}/complete`, body: { doneOn: today } }
  if (kind === 'todo') return { path: `/tasks/todos/${enc(id)}/reopen`, body: {} }
  if (kind === 'task-routine' && done) return { path: `/tasks/routines/${enc(id)}/done`, body: { day: today, note: null } }
  if (kind === 'meal') return { path: `/planning/meals/${enc(id)}/eaten`, body: { eaten: done } }
  if (kind === 'session' && done) return { path: `/planning/sessions/${enc(id)}/done`, body: {} }
  if (kind === 'session-not-done') return { path: `/planning/sessions/${enc(id)}/not-done`, body: { reason: null } }
  if (kind === 'supplement') return { path: `/health/supplements/${enc(id)}/intakes`, body: { day: today, taken: done } }
  return null
}

const UNREACHABLE = [0, 401, 408, 429, 502, 503, 504]
const TICK_MAX_AGE_MS = 7 * 86_400_000

/**
 * What becomes of a queued tick after a send: sent; `retry`, the API cannot answer now (no network, restarting, session
 * to renew), so the whole queue waits; `later`, the API failed on this tick, kept a week while the others go; dropped (refused).
 */
export function replayOutcome(status: number | null, createdAt: string, now = Date.now()): 'sent' | 'retry' | 'later' | 'dropped' {
  if (status === null) return 'sent'
  if (UNREACHABLE.includes(status)) return 'retry'
  return status >= 500 && !(now - Date.parse(createdAt) > TICK_MAX_AGE_MS) ? 'later' : 'dropped'
}

export interface SavedRead { savedAt: string, body: unknown }

/** Reads saved longer ago are for days nobody will look at again offline. */
const READ_MAX_AGE_MS = 3 * 86_400_000
const MAX_READS = 40

/** The copies worth keeping: their keys hold dates, so without this they would pile up every day. Newest first. */
export function pruneReads(reads: Record<string, SavedRead>, now = Date.now(), max = MAX_READS): Record<string, SavedRead> {
  return Object.fromEntries(Object.entries(reads)
    .filter(([, read]) => now - Date.parse(read.savedAt) <= READ_MAX_AGE_MS)
    .sort(([, a], [, b]) => b.savedAt.localeCompare(a.savedAt))
    .slice(0, max))
}

/** No network: 0 from the browser, 504 from the service worker standing in for it. */
export function isOfflineStatus(status: number): boolean {
  return status === 0 || status === 504
}
