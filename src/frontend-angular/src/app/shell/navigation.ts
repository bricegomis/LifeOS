import { isPageOn } from '../core/usages/usages.ts'
import { settingsGroupOf } from '../household/settings-groups.ts'

export interface NavigationItem {
  path: string
  label: string
  /** Shows the number of receipts still to process. */
  receiptsBadge?: boolean
  /** Active only on this exact path (a module home whose sub-pages have their own entries). */
  exact?: boolean
  /** Title of the phone's top bar when the label alone is too long (« Sport » for « Sport du jour »). */
  title?: string
  /** Shorter label for the phone's page chips (« Sommeil » for « Sommeil et récupération »). */
  short?: string
}

export interface NavigationBlock {
  id: string
  title: string
  /** Material Symbol of the block (shared/ui/icons.ts). */
  icon: string
  items: NavigationItem[]
}

/**
 * Left menu of the computer (ADR 0016): one block per domain that opens on its pages; a block of a single page
 * (Aujourd'hui, Semainier) is a plain link at the menu's root. The phone uses
 * the tab bar, the « Plus » sheet and the page chips built from the same blocks (ADR 0023).
 */
export const NAVIGATION_BLOCKS: NavigationBlock[] = [
  {
    id: 'home',
    title: 'Aujourd’hui',
    icon: 'home',
    items: [{ path: '/today', label: 'Aujourd’hui' }],
  },
  {
    id: 'planning',
    title: 'Semainier',
    icon: 'calendar_month',
    items: [{ path: '/planning', label: 'Semainier' }],
  },
  {
    id: 'food',
    title: 'Alimentation',
    icon: 'restaurant',
    items: [
      { path: '/recipes', label: 'Recettes' },
      { path: '/foods', label: 'Aliments' },
      { path: '/needs', label: 'Besoins' },
      { path: '/products', label: 'Produits et prix', short: 'Produits' },
      { path: '/stores', label: 'Magasins' },
      { path: '/tickets', label: 'Tickets', receiptsBadge: true },
    ],
  },
  {
    id: 'sport',
    title: 'Sport',
    icon: 'fitness_center',
    items: [
      { path: '/sports', label: 'Sport du jour', short: 'Aujourd’hui', exact: true, title: 'Sport' },
      { path: '/sports/standing', label: 'Où j’en suis' },
      { path: '/sports/sessions', label: 'Séances' },
      { path: '/sports/progress', label: 'Progression' },
      { path: '/sports/vo2max', label: 'VO2max' },
      { path: '/sports/routines', label: 'Routines' },
      { path: '/sports/exercises', label: 'Exercices' },
      { path: '/sports/challenges', label: 'Défis' },
      { path: '/sports/goals', label: 'Objectifs' },
      { path: '/sports/templates', label: 'Séances types' },
      { path: '/sports/garmin', label: 'Garmin' },
    ],
  },
  {
    id: 'tasks',
    title: 'Tâches',
    icon: 'task_alt',
    items: [
      { path: '/tasks', label: 'Tâches du jour', short: 'Aujourd’hui', exact: true, title: 'Tâches' },
      { path: '/tasks/all', label: 'Toutes les tâches', short: 'Toutes' },
      { path: '/tasks/routines', label: 'Routines' },
      { path: '/tasks/projects', label: 'Projets' },
    ],
  },
  {
    id: 'notes',
    title: 'Notes',
    icon: 'stylus_note',
    items: [{ path: '/notes', label: 'Notes', exact: true }],
  },
  {
    id: 'health',
    title: 'Santé',
    icon: 'favorite',
    items: [
      { path: '/health', label: 'Santé du jour', short: 'Aujourd’hui', exact: true, title: 'Santé' },
      { path: '/health/sleep', label: 'Sommeil et récupération', short: 'Sommeil', title: 'Sommeil' },
      { path: '/health/supplements', label: 'Compléments' },
      { path: '/health/symptoms', label: 'Symptômes' },
      { path: '/health/markers', label: 'Marqueurs' },
      { path: '/health/analyses', label: 'Analyses' },
      { path: '/health/measures', label: 'Mesures' },
      { path: '/health/documents', label: 'Documents' },
      { path: '/health/appointments', label: 'Rendez-vous' },
    ],
  },
  {
    id: 'budget',
    title: 'Budget',
    icon: 'account_balance_wallet',
    items: [
      { path: '/budget', label: 'Mois', exact: true, title: 'Budget' },
      { path: '/budget/operations', label: 'Opérations' },
      { path: '/budget/lines', label: 'Lignes prévues', short: 'Lignes' },
      { path: '/budget/rules', label: 'Règles' },
      { path: '/budget/trend', label: 'Évolution' },
    ],
  },
  {
    id: 'leisure',
    title: 'Loisirs',
    icon: 'theater_comedy',
    items: [
      { path: '/reading', label: 'Livres et BD', exact: true },
      { path: '/screen', label: 'Films et séries', exact: true },
      { path: '/games', label: 'Jeux de société', exact: true },
      { path: '/video-games', label: 'Jeux vidéo', exact: true },
    ],
  },
]

/** The menu of an account: the blocks and pages of the usages that are on (ADR 0044). */
export function navigationBlocks(off: ReadonlySet<string>): NavigationBlock[] {
  return NAVIGATION_BLOCKS
    // A domain goes as a whole (Garmin, reachable from Sommeil, does not keep the Sport block).
    .filter(block => !off.has(block.id))
    .map(block => ({ ...block, items: block.items.filter(item => isPageOn(item.path, off)) }))
    .filter(block => block.items.length > 0)
}

/** A tab of the phone's bottom bar (ADR 0023); « Plus » opens a sheet instead of a page. */
export interface PhoneTab { id: string, label: string, icon: string, path: string | null, blocks: string[] }

/** The domains that may have a tab, in order: the first three switched on get one. */
const TAB_CANDIDATES: PhoneTab[] = [
  // « Semainier » (ADR 0035): the week's meals.
  { id: 'planning', label: 'Semainier', icon: 'calendar_month', path: '/planning', blocks: ['planning'] },
  { id: 'tasks', label: 'Tâches', icon: 'task_alt', path: '/tasks', blocks: ['tasks'] },
  { id: 'sport', label: 'Sport', icon: 'fitness_center', path: '/sports', blocks: ['sport'] },
  { id: 'food', label: 'Alimentation', icon: 'restaurant', path: '/recipes', blocks: ['food'] },
  { id: 'health', label: 'Santé', icon: 'favorite', path: '/health', blocks: ['health'] },
  { id: 'budget', label: 'Budget', icon: 'account_balance_wallet', path: '/budget', blocks: ['budget'] },
]

/** « Maintenant », three domains, « Plus » with the rest (ADR 0023, ADR 0044). */
export function phoneTabs(off: ReadonlySet<string> = new Set()): PhoneTab[] {
  const domains = TAB_CANDIDATES.filter(tab => !off.has(tab.id)).slice(0, 3)
  const taken = new Set(domains.flatMap(tab => tab.blocks))
  return [
    // « Maintenant » (ADR 0024): the present moment; Aujourd'hui is one tap away from it.
    { id: 'now', label: 'Maintenant', icon: 'bolt', path: '/now', blocks: ['home'] },
    ...domains,
    {
      id: 'more', label: 'Plus', icon: 'more_horiz', path: null,
      blocks: [...TAB_CANDIDATES.map(tab => tab.id), 'notes', 'leisure', 'settings'].filter(id => !taken.has(id)),
    },
  ]
}

/** Tab of a URL: the one holding its domain; Paramètres, Notifications and the domains of « Plus » light up « Plus ». */
export function phoneTabOf(url: string, tabs: PhoneTab[] = phoneTabs()): string {
  const block = pathOf(url).startsWith('/settings') || pathOf(url) === '/notifications' || isNotification(url) ? 'settings' : currentEntry(url)?.block.id
  return tabs.find(tab => block && tab.blocks.includes(block))?.id ?? 'now'
}

/** Pages shown first as chips on the phone; the others go behind « Plus… ». */
const CHIP_FIRST: Record<string, string[]> = {
  sport: ['/sports', '/sports/standing', '/sports/sessions', '/sports/routines', '/sports/challenges'],
  health: ['/health', '/health/supplements', '/health/symptoms', '/health/analyses', '/health/sleep'],
}
export const VISIBLE_CHIPS = 5

/**
 * Page chips of a domain on the phone (ADR 0023): five chips, then « Plus… » for the rest. The page
 * shown is always among the chips; a domain of six pages or fewer shows them all.
 */
export function phoneChips(url: string): { visible: NavigationItem[], more: NavigationItem[] } | null {
  const entry = currentEntry(url)
  if (!entry || !entry.item || entry.block.items.length < 2) return null
  const items = entry.block.items
  if (items.length <= VISIBLE_CHIPS + 1) return { visible: items, more: [] }
  const first = CHIP_FIRST[entry.block.id] ?? items.slice(0, VISIBLE_CHIPS).map(item => item.path)
  const visible = first.map(path => items.find(item => item.path === path)!).filter(Boolean)
  if (!visible.includes(entry.item)) visible[visible.length - 1] = entry.item
  return { visible, more: items.filter(item => !visible.includes(item)) }
}

/** The menu entry of a URL: the longest matching path, so `/sports/routine/42` belongs to Sport. */
export function currentEntry(url: string): { block: NavigationBlock, item: NavigationItem | null } | null {
  const path = pathOf(url)
  let best: { block: NavigationBlock, item: NavigationItem, length: number } | null = null
  for (const block of NAVIGATION_BLOCKS) {
    for (const item of block.items) {
      const matches = path === item.path || path.startsWith(item.path + '/')
      if (matches && (!best || item.path.length > best.length)) best = { block, item, length: item.path.length }
    }
  }
  if (!best) return null
  // A sub-page of a module home (the routine of the day) is not the home itself.
  const item = best.item.exact && path !== best.item.path ? null : best.item
  return { block: best.block, item }
}

/**
 * Title of the phone's top bar: the page alone (« Routines », « Sport » for the module home), the
 * domain on a detail page, or Paramètres. The domain is already given by the menu.
 */
export function pageTitle(url: string): string {
  if (pathOf(url).startsWith('/settings')) return settingsGroupOf(pathOf(url))?.title ?? 'Paramètres'
  if (pathOf(url) === '/notifications') return 'Notifications'
  if (isNotification(url)) return 'Notification'
  if (pathOf(url) === '/now') return 'Maintenant'
  const entry = currentEntry(url)
  if (!entry) return 'LifeOS'
  return entry.item ? entry.item.title ?? entry.item.label : entry.block.title
}

/** One notification's message (ADR 0034), below the bell's page. */
function isNotification(url: string): boolean {
  return pathOf(url).startsWith('/notifications/')
}

/** A page below a menu entry (a todo, a routine, a book): the phone's top bar offers a way back. */
export function isDetailPage(url: string): boolean {
  if (settingsGroupOf(pathOf(url)) || isNotification(url)) return true
  const entry = currentEntry(url)
  return entry !== null && entry.item === null
}

/** Where the top bar's back arrow goes without a history of its own (opened on a detail page): the closest menu page above it. */
export function fallbackBackPath(url: string): string {
  const path = pathOf(url)
  if (settingsGroupOf(path)) return '/settings'
  if (isNotification(url)) return '/notifications'
  const home = NAVIGATION_BLOCKS.flatMap(block => block.items).filter(item => path.startsWith(item.path + '/'))
    .sort((a, b) => b.path.length - a.path.length)[0]
  return home?.path ?? currentEntry(url)?.block.items[0]?.path ?? '/today'
}

/**
 * Menu groups open after a navigation: only the domain of the new page, so the menu never grows
 * with every domain visited. A group unfolded by hand stays open until the next page change.
 */
export function openBlocksAfterNavigation(url: string): Set<string> {
  const block = currentEntry(url)?.block.id
  return new Set(block ? [block] : [])
}

/**
 * Menu page whose assistant tip may show (ADR 0032): the page itself, not its detail pages (`/recipes`, not `/recipes/12`).
 * The tips of `shared/assistant-tips` say which of these pages have one.
 */
export function assistantTipPage(url: string): string | null {
  const path = pathOf(url)
  return currentEntry(url)?.item?.path === path ? path : null
}

/** The page's path: without query, fragment, nor the side panel's outlet (`/tasks(panel:todo/7)`). */
function pathOf(url: string): string {
  return url.split(/[?#(]/)[0] ?? ''
}

/** Items opened in the computer's side panel (ADR 0023), with their full page. */
const PANEL_PAGES: Record<string, string> = { todo: '/tasks/todo/', routine: '/tasks/routine/', supplement: '/health/supplement/' }

/** The side panel's content in a URL (`todo/7`), or null. */
export function panelOf(url: string): string | null {
  const match = /\(panel:([^)]+)\)/.exec(url)
  return match?.[1] ?? null
}

/** Full page of what the side panel shows: `todo/7` → `/tasks/todo/7`. */
export function panelFullPage(panel: string): string {
  const [kind = '', id = ''] = panel.split('/')
  return PANEL_PAGES[kind] ? PANEL_PAGES[kind] + id : '/today'
}

const MENU_KEY = 'lifeos.menu-open'

/** The open/closed desktop menu is a per-browser convenience; storage may be unavailable. */
export function readMenuOpen(storage: Pick<Storage, 'getItem'> | undefined = globalThis.localStorage): boolean {
  try { return storage?.getItem(MENU_KEY) !== 'false' } catch { return true }
}

export function writeMenuOpen(open: boolean, storage: Pick<Storage, 'setItem'> | undefined = globalThis.localStorage): void {
  try { storage?.setItem(MENU_KEY, String(open)) } catch { /* private mode: the menu simply reopens */ }
}
