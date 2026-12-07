import { Injectable, signal } from '@angular/core'
import { readTipsPrefs, withPage, writeTipsPrefs, type AssistantTipsPrefs } from './assistant-tips'

/** The assistant tips' choices of this device (ADR 0032), shared by the floating sparkle and the settings. */
@Injectable({ providedIn: 'root' })
export class AssistantTipsStore {
  private readonly state = signal<AssistantTipsPrefs>(readTipsPrefs())
  readonly prefs = this.state.asReadonly()

  setEnabled(enabled: boolean): void { this.save({ ...this.state(), enabled }) }

  hide(page: string): void { this.save({ ...this.state(), hidden: withPage(this.state().hidden, page) }) }

  show(page: string): void { this.save({ ...this.state(), hidden: this.state().hidden.filter(hidden => hidden !== page) }) }

  markSeen(page: string): void { this.save({ ...this.state(), seen: withPage(this.state().seen, page) }) }

  /** « Revoir toutes les astuces »: on again everywhere, each bubble opening once more by itself. */
  reset(): void { this.save({ enabled: true, hidden: [], seen: [] }) }

  private save(prefs: AssistantTipsPrefs): void {
    this.state.set(prefs)
    writeTipsPrefs(prefs)
  }
}
