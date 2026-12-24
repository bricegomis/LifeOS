import { computed, linkedSignal, type Signal } from '@angular/core'

/** Items a long list shows at first, then adds each time its end comes near. */
export const PAGE_SIZE = 60

/** How much of a long list is on the page; `app-show-more`, placed after the list, asks for the rest. */
export interface Pager<T> {
  /** The items to draw. */
  readonly items: Signal<T[]>
  /** How many are left. */
  readonly remaining: Signal<number>
  more(): void
}

/**
 * A long list drawn page by page (ADR 0041): the counts, the search and the sort keep working on all the items, only the rows
 * and their pictures wait. `restart` reads what changes the list (tab, search, filters, sort): the list then starts again
 * from its first page. An item changed in place keeps the pages already shown.
 */
export function pager<T>(items: () => T[], restart: () => unknown = () => null): Pager<T> {
  // `restart` answers a new array each time one of the signals it reads changes, hence a new limit.
  const limit = linkedSignal<unknown, number>({ source: restart, computation: () => PAGE_SIZE })
  return {
    items: computed(() => items().slice(0, limit())),
    remaining: computed(() => Math.max(0, items().length - limit())),
    more: () => limit.update(n => n + PAGE_SIZE),
  }
}
