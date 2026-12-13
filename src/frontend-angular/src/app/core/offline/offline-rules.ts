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

/** What becomes of a queued tick after a send: sent, kept for later (still offline) or dropped (refused). */
export function replayOutcome(status: number | null): 'sent' | 'retry' | 'dropped' {
  if (status === null) return 'sent'
  return isOfflineStatus(status) ? 'retry' : 'dropped'
}

/** No network: 0 from the browser, 504 from the service worker standing in for it. */
export function isOfflineStatus(status: number): boolean {
  return status === 0 || status === 504
}
