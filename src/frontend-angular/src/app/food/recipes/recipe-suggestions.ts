import type { NutritionCell } from './recipe-nutrition'
import type { RecipeSuggestionDto } from './recipe.models'

/** « Pour Moi et Mia », « Pour Moi, Mia et Léo »; empty when meant for the whole household. */
export function suggestedForLabel(suggestion: Pick<RecipeSuggestionDto, 'for'> | null): string {
  const names = suggestion?.for.map(p => p.name) ?? []
  if (!names.length) return ''
  return 'Pour ' + (names.length === 1 ? names[0] : `${names.slice(0, -1).join(', ')} et ${names[names.length - 1]}`)
}

/** « 520 kcal · 24 g de protéines par portion », « ≈ » when a value is partial; empty when nothing is known. */
export function portionSummary(cells: readonly NutritionCell[]): string {
  const calories = cells.find(c => c.label === 'Calories')
  const proteins = cells.find(c => c.label === 'Protéines')
  const part = (cell: NutritionCell | undefined, text: (value: number) => string) =>
    cell && cell.perPortion > 0 ? `${cell.partial ? '≈ ' : ''}${text(Math.round(cell.perPortion))}` : ''
  const parts = [part(calories, v => `${v} kcal`), part(proteins, v => `${v} g de protéines`)].filter(x => x)
  return parts.length ? `${parts.join(' · ')} par portion` : ''
}
