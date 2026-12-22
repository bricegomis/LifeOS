/** Part of the next item kept visible beside the active one, in px: it tells that the row scrolls. */
const PEEK = 24

/** Where a sideways row must scroll to show an item whole, centred; null when it already shows. */
export function scrollToShow(left: number, width: number, scrolled: number, visible: number): number | null {
  if (visible <= 0) return null
  if (left >= scrolled && left + width + (left > 0 ? PEEK : 0) <= scrolled + visible) return null
  return Math.max(0, Math.round(left - (visible - width) / 2))
}
