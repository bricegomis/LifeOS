import { isPageOn } from '../core/usages/usages.ts'
import { NAVIGATION_BLOCKS } from './navigation.ts'

/**
 * Ctrl K palette (ADR 0023): go to a page, find an item of a module, or create a todo with what was typed.
 * Items come from the modules' own list endpoints; the search runs here, ignoring case and accents.
 */
export interface PaletteEntry {
  key: string
  group: 'Aller à' | 'Éléments' | 'Actions'
  label: string
  sub: string
  icon: string
  /** Page to open; for an action, the action's own route. */
  link: string
}

export interface PaletteItem { id: string, label: string }
/** `matched`: the items already answer the query (notes are searched by the API, in their text too). */
export interface PaletteSource { matched?: boolean, kind: string, label: string, icon: string, link: (id: string) => string, items: PaletteItem[] }

export function normalize(text: string): string {
  return text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLocaleLowerCase('fr').trim()
}

const PAGES: PaletteEntry[] = [
  ...NAVIGATION_BLOCKS.flatMap(block => block.items.map((item): PaletteEntry => ({
    key: `page-${item.path}`, group: 'Aller à', label: item.title ?? item.label,
    sub: item.title && item.title !== item.label ? `${block.title} · ${item.label}` : block.title, icon: block.icon, link: item.path,
  }))),
  { key: 'page-/settings', group: 'Aller à', label: 'Paramètres', sub: 'Foyer, notifications, calendrier, assistant', icon: 'settings', link: '/settings' },
]

/** Entries for a query: pages, then items (8 at most), then « Ajouter un todo ». Without a query, the pages only. */
export function paletteEntries(query: string, sources: PaletteSource[], off: ReadonlySet<string> = new Set()): PaletteEntry[] {
  const open = PAGES.filter(page => isPageOn(page.link, off))
  const wanted = normalize(query)
  const matches = (text: string) => normalize(text).includes(wanted)
  if (!wanted) return open.slice(0, 12)
  const pages = open.filter(page => matches(page.label) || matches(page.sub)).slice(0, 6)
  const items = sources.filter(source => isPageOn(source.link(''), off)).flatMap(source => source.items.filter(item => source.matched || matches(item.label)).map((item): PaletteEntry => ({
    key: `${source.kind}-${item.id}`, group: 'Éléments', label: item.label, sub: source.label, icon: source.icon, link: source.link(item.id),
  })))
    // Titles starting with the query first.
    .sort((a, b) => Number(!normalize(a.label).startsWith(wanted)) - Number(!normalize(b.label).startsWith(wanted)))
    .slice(0, 8)
  const title = query.trim()
  const create: PaletteEntry = {
    key: 'action-todo', group: 'Actions', label: `Ajouter un todo « ${title} »`, sub: 'Tâches', icon: 'add',
    link: `/tasks?new=${encodeURIComponent(title)}`,
  }
  return off.has('tasks') ? [...pages, ...items] : [...pages, ...items, create]
}
