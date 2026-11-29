import { Injectable, signal } from '@angular/core'

/**
 * The computer's side panel (ADR 0023) changes an item next to its list: when the panel closes, the pages
 * that show such items reload (`changed` goes up).
 */
@Injectable({ providedIn: 'root' })
export class PanelEvents {
  readonly changed = signal(0)
  notify(): void { this.changed.update(count => count + 1) }
}
