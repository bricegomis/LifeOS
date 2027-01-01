/**
 * The domains an account may switch off (ADR 0044), and which pages belong to each. The API stores what is
 * off; this module decides what the screens show.
 */
export type UsageId = 'planning' | 'tasks' | 'notes' | 'budget' | 'food' | 'sport' | 'health' | 'reading' | 'screen' | 'games' | 'video-games'

export interface Usage { id: UsageId, group: string, label: string, description: string, icon: string }

export const USAGE_GROUPS = ['Organisation', 'Bien-être', 'Loisirs'] as const

export const USAGES: readonly Usage[] = [
  { id: 'planning', group: 'Organisation', label: 'Semainier', description: 'Les repas, les séances et les tâches de la semaine', icon: 'calendar_month' },
  { id: 'tasks', group: 'Organisation', label: 'Tâches', description: 'Todos, routines de la maison, projets, sacs à préparer', icon: 'task_alt' },
  { id: 'notes', group: 'Organisation', label: 'Notes', description: 'Pages, idées et liens, pour toi seul', icon: 'stylus_note' },
  { id: 'budget', group: 'Organisation', label: 'Budget', description: 'Dépenses et revenus du mois', icon: 'account_balance_wallet' },
  { id: 'food', group: 'Bien-être', label: 'Alimentation', description: 'Recettes, aliments, prix et besoins', icon: 'restaurant' },
  { id: 'sport', group: 'Bien-être', label: 'Sport', description: 'Séances, routines, défis, Garmin', icon: 'fitness_center' },
  { id: 'health', group: 'Bien-être', label: 'Santé', description: 'Compléments, symptômes, analyses, sommeil', icon: 'favorite' },
  { id: 'reading', group: 'Loisirs', label: 'Livres et BD', description: 'À lire, en cours, lus', icon: 'menu_book' },
  { id: 'screen', group: 'Loisirs', label: 'Films et séries', description: 'À voir, épisodes suivis, avis', icon: 'movie' },
  { id: 'games', group: 'Loisirs', label: 'Jeux de société', description: 'La ludothèque du foyer', icon: 'casino' },
  { id: 'video-games', group: 'Loisirs', label: 'Jeux vidéo', description: 'À jouer, en cours, terminés', icon: 'sports_esports' },
]

/** What is really off: the planner holds meals, sessions and tasks, so it goes once these three are off. */
export function effectiveOff(disabled: readonly string[]): ReadonlySet<string> {
  const off = new Set(disabled)
  if (off.has('food') && off.has('sport') && off.has('tasks')) off.add('planning')
  return off
}

export function enabledCount(disabled: readonly string[]): number {
  const off = effectiveOff(disabled)
  return USAGES.filter(usage => !off.has(usage.id)).length
}

/** Switches one usage on or off; null when it would leave nothing on. */
export function toggled(disabled: readonly string[], id: UsageId): string[] | null {
  const next = disabled.includes(id) ? disabled.filter(value => value !== id) : [...disabled, id]
  return enabledCount(next) ? next : null
}

/** First segment of a page's address, and the usages that show it (one is enough). */
const PAGES: Record<string, UsageId[]> = {
  planning: ['planning'], planner: ['planning'],
  recipes: ['food'], foods: ['food'], needs: ['food'], products: ['food'], stores: ['food'], tickets: ['food'],
  articles: ['food'], library: ['food'],
  sports: ['sport'],
  tasks: ['tasks'], todo: ['tasks'], routine: ['tasks'],
  notes: ['notes'],
  health: ['health'], supplement: ['health'],
  budget: ['budget'],
  reading: ['reading'],
  screen: ['screen'],
  games: ['games'],
  'video-games': ['video-games'],
}

/** The usages a page needs, none for the pages everyone has (Aujourd'hui, Paramètres…). */
export function usagesOfPage(url: string): UsageId[] {
  const path = url.split(/[?#(]/)[0] ?? ''
  // Garmin also feeds the sleep of Health: its page stays while one of the two is on.
  if (path.startsWith('/sports/garmin')) return ['sport', 'health']
  return PAGES[path.split('/')[1] ?? ''] ?? []
}

export function isPageOn(url: string, off: ReadonlySet<string>): boolean {
  const needed = usagesOfPage(url)
  return !needed.length || needed.some(id => !off.has(id))
}
