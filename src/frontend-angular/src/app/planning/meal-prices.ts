import { shareLabel } from './planner-rules.ts'
import type { MealCostDto, MealElementCostDto, PlannedMealDto } from './planning.models'

/** Prices of the planned meals (ADR 0047): computed from the app's prices, else estimated by Claude, else unknown. */

const euro = new Intl.NumberFormat('fr-FR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const number = new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 2 })

/** 3.36 → « 3,36 € », with an ordinary space so that it reads the same everywhere. */
export function price(value: number): string { return `${euro.format(value).replace(/[\u202f\u00a0]/g, ' ')} €` }

/** Adds up the prices of several meals; a meal without elements to price (« Rien à prévoir ») counts for nothing. */
export function sumCosts(meals: Pick<PlannedMealDto, 'cost'>[]): MealCostDto & { mealsUnpriced: number, meals: number } {
  const costs = meals.map(m => m.cost).filter(c => !!c)
  const sum = (key: keyof MealCostDto) => Math.round(costs.reduce((total, c) => total + c[key], 0) * 100) / 100
  return { total: sum('total'), computed: sum('computed'), estimated: sum('estimated'), unpriced: sum('unpriced'),
    meals: costs.length, mealsUnpriced: costs.filter(c => c.unpriced > 0).length }
}

/** « 3,36 € » when all is computed, « environ 5,20 € » with an estimate or a missing price, « Sans prix » when nothing is priced. */
export function costText(cost: MealCostDto | null | undefined): string {
  if (!cost || (cost.total === 0 && cost.unpriced === 0 && cost.estimated === 0 && cost.computed === 0)) return ''
  if (cost.total === 0 && cost.unpriced > 0) return 'Sans prix'
  return (cost.estimated > 0 || cost.unpriced > 0 ? 'environ ' : '') + price(cost.total)
}

/** « 22,47 € calculés, 9,15 € estimés, 1 repas sans prix complet » */
export function splitText(cost: { computed: number, estimated: number }, mealsUnpriced: number): string {
  return [
    cost.computed > 0 ? `${price(cost.computed)} calculés` : '',
    cost.estimated > 0 ? `${price(cost.estimated)} estimés` : '',
    mealsUnpriced ? `${mealsUnpriced} repas sans prix complet` : '',
  ].filter(Boolean).join(', ')
}

/** Prices the elements shown in the meal window. */
export function costOfElements(costs: (MealElementCostDto | null)[]): MealCostDto {
  const of = (source: string) => costs.filter(c => c?.source === source)
  const sum = (source: string) => of(source).reduce((total, c) => total + (c!.amount ?? 0), 0)
  const computed = sum('computed'), estimated = sum('estimated')
  return { total: computed + estimated, computed, estimated, unpriced: of('none').length }
}

export const COST_TAGS: Record<MealElementCostDto['source'], { label: string, icon: string }> = {
  computed: { label: 'Calculé', icon: 'calculate' },
  estimated: { label: 'Estimé par Claude', icon: 'star_shine' },
  none: { label: 'Sans prix', icon: 'help' },
}

/** « 3,36 € », « ≈ 0,35 € » or « – ». */
export function elementAmount(cost: MealElementCostDto): string {
  return cost.amount === null ? '–' : (cost.source === 'estimated' ? '≈ ' : '') + price(cost.amount)
}

/** The short price under a name: « 3,36 € », « ≈ 0,35 €, estimé » or « sans prix ». */
export function shortPrice(cost: MealElementCostDto): string {
  return cost.amount === null ? 'sans prix' : elementAmount(cost) + (cost.source === 'estimated' ? ', estimé' : '')
}

export interface PricedElement { kind: string, share?: number | null, quantity: number | null, unit: string | null, estimateNote: string | null }

/** Where the price comes from: « 150 g × 2,59 €/kg · Riz basmati, Biocoop », Claude's note, or what is missing. */
export function costDetail(element: PricedElement, cost: MealElementCostDto): string {
  const missing = cost.missingPrices.length ? `Il manque le prix de : ${cost.missingPrices.join(', ')}` : ''
  if (cost.source === 'estimated') return [element.estimateNote, missing].filter(Boolean).join(' · ')
  if (cost.source === 'none')
    return missing || (element.kind === 'dish' ? (element.share ? 'Les ingrédients de ce plat ne permettent pas de calculer son prix.' : 'Dis quelle part du plat est mangée pour le calculer.')
      : element.kind === 'food' ? 'Donne la quantité mangée pour le calculer.' : 'Précise l’aliment et la quantité, ou demande à Claude de l’estimer.')
  if (element.kind === 'dish') return `${shareLabel(element.share ?? null)}, au prix de ses ingrédients`
  const from = [cost.productName, cost.storeName].filter(Boolean).join(', ')
  return `${number.format(element.quantity ?? 0)} ${element.unit} × ${price(cost.unitPrice ?? 0)}/${cost.perUnit} · ${from}${cost.usual ? '' : ' (dernier prix noté)'}`
}
