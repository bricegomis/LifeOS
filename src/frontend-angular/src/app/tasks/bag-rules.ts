import type { BagDto, BagItemRequest, BagRequest } from './tasks.models.ts'

/** Rules of the « Prêt à partir » bags (ADR 0051), without Angular. */

export const MAX_BAG_ITEMS = 50
export const MAX_BLANK_CARDS = 20
const CARDS_PER_SHEET = 10

export const BAG_ICONS = [
  { value: 'pool', label: 'Piscine' },
  { value: 'fitness_center', label: 'Sport' },
  { value: 'work', label: 'Travail' },
  { value: 'luggage', label: 'Valise' },
  { value: 'backpack', label: 'Sac à dos' },
  { value: 'hiking', label: 'Randonnée' },
  { value: 'beach_access', label: 'Plage' },
  { value: 'child_care', label: 'Enfant' },
]

export const BAG_COLORS = [
  { value: 'blue', label: 'Bleu' },
  { value: 'orange', label: 'Orange' },
  { value: 'green', label: 'Vert' },
  { value: 'red', label: 'Rouge' },
  { value: 'purple', label: 'Violet' },
  { value: 'teal', label: 'Turquoise' },
  { value: 'pink', label: 'Rose' },
  { value: 'grey', label: 'Gris' },
]

/** The filled drawing of a bag's icon, as on the printed cards. */
export function bagIcon(icon: string): string { return `${icon}_fill` }

/** The bag's colour, a `--lo-bag-*` token of the theme. */
export function bagColor(color: string): string { return `var(--lo-bag-${color})` }

export function cardLabel(bag: Pick<BagDto, 'cardState'>): string {
  return bag.cardState === 'never' ? 'À imprimer' : bag.cardState === 'stale' ? 'À réimprimer' : 'Fiche à jour'
}

const count = (n: number, one: string) => `${n} ${one}${n > 1 ? 's' : ''}`

export function contentLabel(bag: BagDto): string {
  const options = bag.items.filter(item => item.optional).length
  return count(bag.items.length - options, 'élément') + (options ? ` + ${options} en option` : '')
}

/** « 3 sur 6 dans le sac »: the optional items don't count. */
export function packing(bag: BagDto): { done: number, total: number, percent: number } {
  const wanted = bag.items.filter(item => !item.optional)
  const done = wanted.filter(item => item.packed).length
  return { done, total: wanted.length, percent: wanted.length ? Math.round(done / wanted.length * 100) : 0 }
}

/** One card of the preview; a blank one has no bag. */
export interface PreviewCard { icon: string | null, color: string | null }
export interface PreviewSheet { front: (PreviewCard | null)[], back: (PreviewCard | null)[] }

/** The A4 sheets to print: ten places each, seen with the cards upright (two rows of five), each row of the backs reversed. */
export function previewSheets(bags: BagDto[], blankCards: number): PreviewSheet[] {
  const cards: PreviewCard[] = [
    ...bags.flatMap(bag => Array.from({ length: bag.cards }, () => ({ icon: bag.icon, color: bag.color }))),
    ...Array.from({ length: blankCards }, () => ({ icon: null, color: null })),
  ]
  return Array.from({ length: Math.ceil(cards.length / CARDS_PER_SHEET) }, (_, sheet) => {
    const front = Array.from({ length: CARDS_PER_SHEET }, (_, place) => cards[sheet * CARDS_PER_SHEET + place] ?? null)
    const row = CARDS_PER_SHEET / 2
    return { front, back: [...front.slice(0, row).reverse(), ...front.slice(row).reverse()] }
  })
}

export function previewLabel(sheets: PreviewSheet[]): string {
  const cards = sheets.flatMap(sheet => sheet.front).filter(card => card).length
  return `${count(cards, 'fiche')} sur ${count(sheets.length, 'feuille')} A4`
}

export interface BagItemDraft { id: string | null, label: string }
export interface BagDraft { name: string, icon: string, color: string, items: BagItemDraft[], options: BagItemDraft[] }

export function bagDraft(bag: BagDto | null): BagDraft {
  const section = (optional: boolean) => bag?.items.filter(item => item.optional === optional).map(({ id, label }) => ({ id, label })) ?? []
  return { name: bag?.name ?? '', icon: bag?.icon ?? 'backpack', color: bag?.color ?? 'blue', items: section(false), options: section(true) }
}

/** What to send, empty lines left out; a message when something is missing. */
export function bagRequest(draft: BagDraft): BagRequest | string {
  const name = draft.name.trim()
  if (!name) return 'Donne un nom au sac.'
  const lines = (section: BagItemDraft[], optional: boolean): BagItemRequest[] =>
    section.filter(item => item.label.trim()).map(item => ({ id: item.id, label: item.label.trim(), optional }))
  const items = [...lines(draft.items, false), ...lines(draft.options, true)]
  if (items.length > MAX_BAG_ITEMS) return `Un sac compte au plus ${MAX_BAG_ITEMS} éléments, options comprises.`
  return { name, icon: draft.icon, color: draft.color, items }
}
