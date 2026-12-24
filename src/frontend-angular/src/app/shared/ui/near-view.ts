/** The area that scrolls around an element: the shell's content, a window's body, a list with its own scroll; null = the page. */
function scrollAreaOf(element: Element): Element | null {
  for (let parent = element.parentElement; parent; parent = parent.parentElement) {
    if (/auto|scroll/.test(getComputedStyle(parent).overflowY)) return parent
  }
  return null
}

/**
 * Calls `onNear` once, when the element is on the screen or less than `margin` pixels above or below it; at once when it
 * already is. An element that is not displayed waits to be. Returns what stops waiting.
 */
export function whenNearView(element: Element, margin: number, onNear: () => void): () => void {
  // A host with `display: contents` has no box of its own: its content is watched instead.
  const target = getComputedStyle(element).display === 'contents' ? element.firstElementChild ?? element : element
  const observer = new IntersectionObserver(entries => {
    if (!entries.some(entry => entry.isIntersecting)) return
    observer.disconnect()
    onNear()
  }, { root: scrollAreaOf(target), rootMargin: `${margin}px 0px` })
  observer.observe(target)
  return () => observer.disconnect()
}
