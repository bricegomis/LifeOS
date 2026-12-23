import { HttpClient, HttpErrorResponse } from '@angular/common/http'
import { computed, inject, Injectable, signal } from '@angular/core'
import { firstValueFrom } from 'rxjs'
import { apiBaseUrl } from '@/environments/environment'
import { isOfflineStatus, pruneReads, queuedMarks, replayOutcome, type QueuedTick, type SavedRead } from './offline-rules'

const READS_KEY = 'lifeos.offline.reads'
const QUEUE_KEY = 'lifeos.offline.queue'
/** Texts being written, kept until the API has them (notes, ADR 0046). */
const DRAFT_PREFIX = 'lifeos.offline.draft.'

function read<T>(key: string, fallback: T): T {
  try { return JSON.parse(localStorage.getItem(key) ?? 'null') as T ?? fallback } catch { return fallback }
}

/** False when the storage is full or closed (private mode): offline copies are a convenience. */
function write(key: string, value: unknown): boolean {
  try { localStorage.setItem(key, JSON.stringify(value)); return true } catch { return false }
}

/**
 * Offline support of the web app (ADR 0024): the last copy of the home page's reads, the queue of ticks
 * made without network (sent again when it comes back) and the network state for the banner.
 */
@Injectable({ providedIn: 'root' })
export class OfflineService {
  private readonly http = inject(HttpClient)
  readonly online = signal(typeof navigator === 'undefined' ? true : navigator.onLine)
  /** When the shown data was saved, while a read fell back on the device's copy. */
  readonly staleSince = signal<string | null>(null)
  readonly queue = signal<QueuedTick[]>(read<QueuedTick[]>(QUEUE_KEY, []))
  readonly marks = computed(() => queuedMarks(this.queue()))
  /** Goes up after a replay, so the pages that show ticks reload. */
  readonly replayed = signal(0)
  /** Titles of the queued ticks the API refused at the last replay. */
  readonly refused = signal<string[]>([])
  private replaying = false

  constructor() {
    if (typeof window === 'undefined') return
    window.addEventListener('online', () => { this.online.set(true); void this.replay() })
    window.addEventListener('offline', () => this.online.set(false))
  }

  saveRead(key: string, body: unknown): void {
    const saved: SavedRead = { savedAt: new Date().toISOString(), body }
    const reads = pruneReads({ ...read<Record<string, SavedRead>>(READS_KEY, {}), [key]: saved })
    // Storage full: today's copies matter more than the older ones.
    if (!write(READS_KEY, reads)) write(READS_KEY, pruneReads(reads, Date.now(), 10))
    this.staleSince.set(null)
  }

  /** The device's copy of a read, and marks the page as showing saved data. */
  savedRead<T>(key: string): T | undefined {
    const saved = read<Record<string, { savedAt: string, body: T }>>(READS_KEY, {})[key]
    if (!saved) return undefined
    this.staleSince.set(saved.savedAt)
    this.online.set(false)
    return saved.body
  }

  /** False when the device could not keep it: what was typed must then stay on the screen. */
  enqueue(tick: Omit<QueuedTick, 'id' | 'method' | 'createdAt'>): boolean {
    const next: QueuedTick = { ...tick, id: crypto.randomUUID(), method: 'POST', createdAt: new Date().toISOString() }
    this.queue.update(queue => [...queue, next])
    this.online.set(false)
    return write(QUEUE_KEY, this.queue())
  }

  draft<T>(key: string): T | null { return read<T | null>(DRAFT_PREFIX + key, null) }

  /** Keeps a text being written, or forgets it (null) once it is saved. */
  keepDraft(key: string, value: unknown): void {
    if (value !== null) { write(DRAFT_PREFIX + key, value); return }
    try { localStorage.removeItem(DRAFT_PREFIX + key) } catch { /* nothing kept */ }
  }

  /** Sends the queued ticks in order; stops when the API cannot be reached, drops (and returns) the refused ones. */
  async replay(): Promise<string[]> {
    if (this.replaying || !this.queue().length || !apiBaseUrl) return []
    this.replaying = true
    const refused: string[] = []
    const waiting = new Set<string>()
    let removed = 0
    let reached = true
    try {
      for (const tick of [...this.queue()]) {
        // An item's ticks keep their order: none goes before an earlier one still waiting.
        if (waiting.has(tick.itemKey)) continue
        let status: number | null = null
        try { await firstValueFrom(this.http.post(`${apiBaseUrl}/api${tick.path}`, tick.body)) }
        catch (error) { status = error instanceof HttpErrorResponse ? error.status : 0 }
        const outcome = replayOutcome(status, tick.createdAt)
        if (outcome === 'retry') { reached = false; break }
        if (outcome === 'later') { waiting.add(tick.itemKey); continue }
        if (outcome === 'dropped') refused.push(tick.label)
        this.queue.update(queue => queue.filter(item => item.id !== tick.id))
        removed++
        write(QUEUE_KEY, this.queue())
      }
      if (refused.length) this.refused.set(refused)
      if (reached) this.online.set(true)
      if (!this.queue().length) this.staleSince.set(null)
      if (removed) this.replayed.update(count => count + 1)
    } finally {
      this.replaying = false
    }
    return refused
  }

  /** Sign-out: nothing of the account stays on the device. */
  clear(): void {
    try {
      localStorage.removeItem(READS_KEY)
      localStorage.removeItem(QUEUE_KEY)
      for (const key of Object.keys(localStorage)) if (key.startsWith(DRAFT_PREFIX)) localStorage.removeItem(key)
    } catch { /* nothing to clear */ }
    this.queue.set([])
    this.staleSince.set(null)
  }
}

/**
 * A request that never reached the API: status 0 without a service worker, 504 when the service worker
 * answers for a failed network (ADR 0024).
 */
export function isOffline(error: unknown): boolean {
  return error instanceof HttpErrorResponse && isOfflineStatus(error.status)
}
