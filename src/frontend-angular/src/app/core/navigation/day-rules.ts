/** Away longer than this, the page may show what other devices or Claude changed since. */
const AWAY_MS = 5 * 60_000

/** Whether an open page must read its data again: the day turned, or the app comes back after a while. */
export function mustReload(shownDay: string, today: string, hiddenSince: number | null, now: number): boolean {
  return shownDay !== today || (hiddenSince !== null && now - hiddenSince >= AWAY_MS)
}

/** The month a page stays on when the day turns: one left on the current month follows it, one chosen by hand stays. */
export function followMonth(selected: string, previousDay: string, today: string): string {
  return selected === previousDay.slice(0, 7) ? today.slice(0, 7) : selected
}
