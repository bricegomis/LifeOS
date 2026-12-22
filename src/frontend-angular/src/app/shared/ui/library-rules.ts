/** What every household library computes the same way (ADR 0041). Pure functions: no Angular import, tested with node:test. */

const MONTHS = ['janv.', 'févr.', 'mars', 'avr.', 'mai', 'juin', 'juil.', 'août', 'sept.', 'oct.', 'nov.', 'déc.']

/** Label, icon and `lo-tag` modifier of a state. */
export interface StateInfo { label: string, icon: string, tag: string }

/** One profile of the household and what it thinks of an item; rating and comment null = not rated. */
export interface ProfileRating { memberProfileId: string, profileName: string, rating: number | null, comment: string | null }

/** An item rated by the household's profiles. */
export interface RatedItem { ratings: ProfileRating[], mean: number | null, lovedByAll: boolean }

/** « Aimé »: a rating of 7 or more. */
export const LOVED = 7

/** Lower case, without accents, punctuation as spaces. */
export function normalize(text: string): string {
  return text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLocaleLowerCase('fr').replace(/[^\p{L}\p{N}]+/gu, ' ')
}

/** Every word searched is somewhere in the texts; nothing searched matches all. */
export function matchesText(query: string, texts: (string | null)[]): boolean {
  const words = normalize(query).split(' ').filter(Boolean)
  if (!words.length) return true
  const text = normalize(texts.filter(Boolean).join(' '))
  return words.every(w => text.includes(w))
}

/** The label (a genre, a category) is in the list, case ignored. */
export function hasLabel(labels: string[], label: string): boolean {
  return labels.some(l => l.toLocaleLowerCase('fr') === label.toLocaleLowerCase('fr'))
}

function distinct(labels: string[]): string[] {
  const seen = new Map<string, string>()
  for (const label of labels) if (!seen.has(label.toLocaleLowerCase('fr'))) seen.set(label.toLocaleLowerCase('fr'), label)
  return [...seen.values()]
}

/** The labels used, in alphabetical order, case ignored. */
export function usedLabels(labels: string[]): string[] {
  return distinct(labels).sort((a, b) => a.localeCompare(b, 'fr', { sensitivity: 'base' }))
}

/** Labels typed in one field, separated by commas; trimmed, without duplicates, 10 at most. */
export function parseLabels(text: string): string[] {
  return distinct(text.split(/[,;]/).map(p => p.trim()).filter(Boolean)).slice(0, 10)
}

/** A rating on 10 with a French decimal comma: « 7,5 ». */
export function ratingLabel(value: number | null): string {
  if (value === null) return '–'
  return Number.isInteger(value) ? String(value) : value.toFixed(1).replace('.', ',')
}

/** « 28 nov. 2026 ». */
export function dateLabel(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number)
  return `${d} ${MONTHS[(m ?? 1) - 1]} ${y}`
}

/** First letter of the name, for an item without a picture. */
export function initial(name: string): string {
  return (name.trim().match(/\p{L}|\p{N}/u)?.[0] ?? '?').toLocaleUpperCase('fr')
}

/** « 1 joueur », « 2-4 joueurs », « Dès 2 joueurs », « Jusqu’à 4 joueurs ». */
export function playersLabel(min: number | null, max: number | null): string {
  if (min === null && max === null) return ''
  if (min !== null && max !== null) return min === max ? `${min} joueur${min > 1 ? 's' : ''}` : `${min}-${max} joueurs`
  if (min !== null) return `Dès ${min} joueur${min > 1 ? 's' : ''}`
  return `Jusqu’à ${max} joueurs`
}

/** The household's profiles, read on the items (each one lists every profile). */
export function profilesOf(items: Pick<RatedItem, 'ratings'>[]): { id: string, name: string }[] {
  return items[0]?.ratings.map(r => ({ id: r.memberProfileId, name: r.profileName })) ?? []
}

/** What a profile gave the item; null = not rated. */
export function ratingOf(item: Pick<RatedItem, 'ratings'>, profileId: string): number | null {
  return item.ratings.find(r => r.memberProfileId === profileId)?.rating ?? null
}

/** Highest first, unknown last; 0 when they are equal. */
export function compareRatings(a: number | null, b: number | null): number {
  return a === b ? 0 : a === null ? 1 : b === null ? -1 : b - a
}

/** The item with one profile's rating replaced, mean and « aimé de tous » recomputed (the optimistic star). */
export function withRating<T extends RatedItem>(item: T, profileId: string, rating: number | null): T {
  const ratings = item.ratings.map(r => r.memberProfileId === profileId ? { ...r, rating } : r)
  const given = ratings.map(r => r.rating).filter((r): r is number => r !== null)
  const mean = given.length ? Math.round(given.reduce((a, b) => a + b, 0) / given.length * 10) / 10 : null
  return { ...item, ratings, mean, lovedByAll: ratings.length > 0 && ratings.every(r => r.rating !== null && r.rating >= LOVED) }
}
