import { DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core'
import { parisToday } from '@/app/core/paris-day'
import { mustReload } from './day-rules'

/** The current day for the pages that stay open: an installed app is often brought back the next morning, never reloaded. */
@Injectable({ providedIn: 'root' })
export class DayService {
  readonly today = signal(parisToday())
  /** Goes up when the open page must read its data again. */
  private readonly turns = signal(0)
  private hiddenSince: number | null = null

  constructor() {
    if (typeof document === 'undefined') return
    const timer = setInterval(() => { if (document.visibilityState === 'visible') this.check() }, 60_000)
    const visibility = (): void => {
      if (document.visibilityState === 'visible') this.check()
      else this.hiddenSince = Date.now()
    }
    document.addEventListener('visibilitychange', visibility)
    inject(DestroyRef).onDestroy(() => {
      clearInterval(timer)
      document.removeEventListener('visibilitychange', visibility)
    })
  }

  /** Runs `load` each time the page must be read again; the first load stays the page's. Call it in a constructor or a field. */
  onReload(load: () => unknown): void {
    let seen = untracked(this.turns)
    effect(() => {
      const turns = this.turns()
      if (turns === seen) return
      seen = turns
      untracked(() => void load())
    })
  }

  private check(): void {
    const today = parisToday()
    const reload = mustReload(this.today(), today, this.hiddenSince, Date.now())
    this.hiddenSince = null
    this.today.set(today)
    if (reload) this.turns.update(turns => turns + 1)
  }
}
