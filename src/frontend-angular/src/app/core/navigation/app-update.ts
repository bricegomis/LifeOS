/**
 * When a new version of the web app is ready (ADR 0024): the installed iPhone app keeps the version
 * its service worker holds until something asks for the new one.
 */

/** Just opened or brought back: nothing is under way yet, the new version replaces the old one at once. */
export const QUIET_AFTER_RESUME_MS = 15_000

/**
 * Reload without asking when the new version is ready shortly after the app was opened or brought back to the
 * screen, and no window is open; otherwise the app asks first (« Recharger »).
 */
export function reloadsWithoutAsking(readyAt: number, resumedAt: number, windowOpen: boolean): boolean {
  return !windowOpen && readyAt >= resumedAt && readyAt - resumedAt <= QUIET_AFTER_RESUME_MS
}
