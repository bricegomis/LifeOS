/** The Material Symbol of a sport code (SportCatalog), shared by the Sport pages and the Semainier (ADR 0036). */
const SPORT_ICONS: Record<string, string> = {
  running: 'directions_run', walking: 'directions_walk', hiking: 'hiking', cycling: 'directions_bike', swimming: 'pool',
  crossfit: 'sports_gymnastics', strength: 'fitness_center', bodyweight: 'fitness_center', mobility: 'self_improvement',
}

export function sportIcon(sport: string): string { return SPORT_ICONS[sport] ?? 'sports' }
