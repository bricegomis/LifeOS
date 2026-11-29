import { HttpInterceptorFn } from '@angular/common/http'
import { computed, inject, Injectable, signal } from '@angular/core'
import { finalize } from 'rxjs'

/** Requests shorter than this show nothing, so that a fast API never makes the bar flicker. */
export const PENDING_BAR_DELAY_MS = 300

/** Counts HTTP requests in flight; `visible` turns on once one has lasted longer than the delay. */
@Injectable({ providedIn: 'root' })
export class PendingRequestsService {
  private readonly count = signal(0)
  private readonly late = signal(false)
  private timer: ReturnType<typeof setTimeout> | undefined
  readonly visible = computed(() => this.count() > 0 && this.late())

  start(): void {
    this.count.update(n => n + 1)
    if (this.count() === 1) this.timer = setTimeout(() => this.late.set(true), PENDING_BAR_DELAY_MS)
  }

  end(): void {
    this.count.update(n => Math.max(0, n - 1))
    if (this.count() > 0) return
    clearTimeout(this.timer)
    this.late.set(false)
  }
}

/** Every request (loads, saves, uploads) counts until it ends, fails or is cancelled. */
export const pendingInterceptor: HttpInterceptorFn = (request, next) => {
  const pending = inject(PendingRequestsService)
  pending.start()
  return next(request).pipe(finalize(() => pending.end()))
}
