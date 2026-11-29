import { HttpClient, HttpErrorResponse } from '@angular/common/http'
import { computed, inject, Injectable, signal } from '@angular/core'
import { firstValueFrom } from 'rxjs'
import { apiBaseUrl } from '@/environments/environment'
import { isOfflineStatus, queuedMarks, replayOutcome, type QueuedTick } from './offline-rules'

const READS_KEY = 'lifeos.offline.reads'
const QUEUE_KEY = 'lifeos.offline.queue'

function read<T>(key: string, fallback: T): T {
  try { return JSON.parse(localStorage.getItem(key) ?? 'null') as T ?? fallback } catch { return fallback }
}

function write(key: string, value: unknown): void {
  try { localStorage.setItem(key, JSON.stringify(value)) } catch { /* full or private mode: offline copies are a convenience */ }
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
    const reads = read<Record<string, { savedAt: string, body: unknown }>>(READS_KEY, {})
    reads[key] = { savedAt: new Date().toISOString(), body }
    write(READS_KEY, reads)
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

  enqueue(tick: Omit<QueuedTick, 'id' | 'method' | 'createdAt'>): void {
    const next: QueuedTick = { ...tick, id: crypto.randomUUID(), method: 'POST', createdAt: new Date().toISOString() }
    this.queue.update(queue => [...queue, next])
    write(QUEUE_KEY, this.queue())
    this.online.set(false)
  }

  /** Sends the queued ticks in order; stops at the first network failure, drops (and returns) the refused ones. */
  async replay(): Promise<string[]> {
    if (this.replaying || !this.queue().length || !apiBaseUrl) return []
    this.replaying = true
    const refused: string[] = []
    try {
      for (const tick of [...this.queue()]) {
        let status: number | null = null
        try { await firstValueFrom(this.http.post(`${apiBaseUrl}/api${tick.path}`, tick.body)) }
        catch (error) { status = error instanceof HttpErrorResponse ? error.status : 0 }
        const outcome = replayOutcome(status)
        if (outcome === 'retry') break
        if (outcome === 'dropped') refused.push(tick.label)
        this.queue.update(queue => queue.filter(item => item.id !== tick.id))
        write(QUEUE_KEY, this.queue())
      }
      if (refused.length) this.refused.set(refused)
      if (!this.queue().length) { this.online.set(true); this.staleSince.set(null) }
      this.replayed.update(count => count + 1)
    } finally {
      this.replaying = false
    }
    return refused
  }

  /** Sign-out: nothing of the account stays on the device. */
  clear(): void {
    try { localStorage.removeItem(READS_KEY); localStorage.removeItem(QUEUE_KEY) } catch { /* nothing to clear */ }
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
