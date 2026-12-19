import type { BudgetLineDto, BudgetMonthDto } from './budget.models.ts'

/**
 * Postes on the income (ADR 0020): each poste's share of the month's planned income, drawn as one bar where a mark
 * shows where the income ends and what goes past it. 100 % is always the planned income of the month.
 */

export interface PosteAmount { name: string, value: number }
export type ShareSlot = 1 | 2 | 3 | 4 | 5 | 6 | 'other' | 'unclassified'
export interface SharePart { name: string, value: number, slot: ShareSlot, members: string[] }
export interface ShareBlock extends SharePart { widthPercent: number, startPercent: number }
export interface ShareBar { label: string, total: number, blocks: ShareBlock[], incomePercent: number, over: number, overPercent: number }

export const CHART_SLOTS = 6
export const OTHER_POSTES = 'Autres postes'
export const UNCLASSIFIED = 'Non classées'

/** The six biggest postes keep a colour of their own, biggest first; the others share « Autres postes ». */
export function posteSlots(amounts: PosteAmount[]): Map<string, ShareSlot> {
  const sorted = amounts.filter(a => a.value > 0).sort((a, b) => b.value - a.value || a.name.localeCompare(b.name, 'fr'))
  return new Map(sorted.map((a, i): [string, ShareSlot] => [a.name, i < CHART_SLOTS ? (i + 1) as ShareSlot : 'other']))
}

/** The parts of one bar, in the colours' order so that a planned and a real bar line up; unclassified operations last. */
export function shareParts(amounts: PosteAmount[], slots: Map<string, ShareSlot>, unclassified = 0): SharePart[] {
  const positive = amounts.filter(a => a.value > 0)
  const slotOf = (name: string) => slots.get(name)
  const own = positive.filter(a => typeof slotOf(a.name) === 'number')
    .sort((a, b) => (slotOf(a.name) as number) - (slotOf(b.name) as number))
    .map((a): SharePart => ({ name: a.name, value: a.value, slot: slotOf(a.name)!, members: [] }))
  const others = positive.filter(a => typeof slotOf(a.name) !== 'number')
  if (others.length) {
    own.push({ name: OTHER_POSTES, value: others.reduce((t, a) => t + a.value, 0), slot: 'other', members: others.map(a => a.name) })
  }
  if (unclassified > 0) own.push({ name: UNCLASSIFIED, value: unclassified, slot: 'unclassified', members: [] })
  return own
}

/** The common scale of the bars of a card: the income or the biggest total when it goes past the income. */
export function shareScale(income: number, ...totals: number[]): number {
  return Math.max(income, ...totals, 1)
}

export function shareBar(label: string, parts: SharePart[], income: number, scale: number): ShareBar {
  let start = 0
  const blocks = parts.map(p => {
    const widthPercent = p.value / scale * 100
    const block = { ...p, widthPercent, startPercent: start }
    start += widthPercent
    return block
  })
  const total = parts.reduce((t, p) => t + p.value, 0)
  const over = total - income
  return { label, total, blocks, incomePercent: income / scale * 100, over, overPercent: Math.max(0, over) / scale * 100 }
}

/** Share of the income, rounded: « 27 % »; nothing without an income. */
export function incomeShare(value: number, income: number): string {
  return income > 0 ? `${Math.round(value / income * 100)}\u00a0%` : ''
}

/** A block prints its share only when wide enough and when the income mark does not cross its text. */
export function blockShowsShare(block: ShareBlock, bar: ShareBar, widthPx: number): boolean {
  const px = block.widthPercent / 100 * widthPx
  const startPx = block.startPercent / 100 * widthPx
  const markPx = bar.incomePercent / 100 * widthPx
  return px >= 44 && !(markPx >= startPx - 4 && markPx <= startPx + 48)
}

export interface PlannedSummary { income: number, expenses: number, fixed: number, envelopes: number, postes: PosteAmount[] }

/** The planned month of the active lines: incomes, expenses split into fixed and envelopes, and the planned amount per poste. */
export function plannedSummary(lines: BudgetLineDto[]): PlannedSummary {
  const active = lines.filter(l => l.active)
  const sum = (kind: BudgetLineDto['kind']) => active.filter(l => l.kind === kind).reduce((t, l) => t + l.planned, 0)
  const byPoste = new Map<string, number>()
  for (const l of active) {
    if (l.kind !== 'fixed' && l.kind !== 'envelope') continue
    byPoste.set(l.category, (byPoste.get(l.category) ?? 0) + l.planned)
  }
  const fixed = sum('fixed')
  const envelopes = sum('envelope')
  return { income: sum('income'), expenses: fixed + envelopes, fixed, envelopes, postes: [...byPoste].map(([name, value]) => ({ name, value })) }
}

export interface MonthShare { income: number, slots: Map<string, ShareSlot>, bars: ShareBar[] }

/** The month: the planned bar, and the real one (unclassified operations included) once the month has started. */
export function monthShare(month: BudgetMonthDto): MonthShare {
  const income = month.plannedIncome
  const planned = month.categories.map(c => ({ name: c.category, value: c.planned }))
  const real = month.categories.map(c => ({ name: c.category, value: Math.max(0, c.real) }))
  const slots = posteSlots(planned.some(p => p.value > 0) ? planned : real)
  const plannedParts = shareParts(planned, slots)
  const realParts = shareParts(real, slots, Math.max(0, -month.unclassifiedTotal))
  const withReal = month.status !== 'future'
  const total = (parts: SharePart[]) => parts.reduce((t, p) => t + p.value, 0)
  const scale = shareScale(income, total(plannedParts), withReal ? total(realParts) : 0)
  const bars = [shareBar('Prévu', plannedParts, income, scale)]
  if (withReal) bars.push(shareBar('Réel', realParts, income, scale))
  return { income, slots, bars }
}

/** Theme colours of a part (ADR 0016: `--lo-chart-*` for the six postes, the theme's neutrals for the rest). */
export function slotBackground(slot: ShareSlot | undefined): string {
  if (typeof slot === 'number') return `var(--lo-chart-${slot})`
  if (slot === 'unclassified') return 'repeating-linear-gradient(45deg, var(--mat-sys-surface-container-highest) 0 4px, var(--mat-sys-outline-variant) 4px 8px)'
  return 'var(--mat-sys-outline-variant)'
}

export function slotInk(slot: ShareSlot | undefined): string {
  return typeof slot === 'number' ? `var(--lo-chart-ink-${slot})` : 'var(--mat-sys-on-surface)'
}
