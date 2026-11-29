/**
 * A page opened after a deploy: the browser (often the iPhone's home screen app) kept the previous
 * `index.html`, whose pages are files the server no longer has. The router then fails to load the
 * page and nothing changes on screen. Reloading fetches the new build.
 */
const STALE_BUILD_ERRORS = [
  'Failed to fetch dynamically imported module', // Chrome, Edge
  'Importing a module script failed', // Safari
  'error loading dynamically imported module', // Firefox
]

export const STALE_RELOAD_KEY = 'lifeos.stale-build.reload'
/** One reload per minute at most, so a server that is really down does not reload in a loop. */
export const STALE_RELOAD_GAP_MS = 60_000

export function isStaleBuildError(error: unknown): boolean {
  const message = error instanceof Error ? error.message : typeof error === 'string' ? error : ''
  return STALE_BUILD_ERRORS.some(text => message.includes(text))
}

/** True when the last reload for a stale build is old enough (or absent, or unreadable) to try again. */
export function mayReloadForStaleBuild(lastReload: string | null, now: number): boolean {
  const at = Number(lastReload)
  return !lastReload || !Number.isFinite(at) || at > now || now - at >= STALE_RELOAD_GAP_MS
}
