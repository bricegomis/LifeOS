export interface MoreSummaries { health: string, budget: string, reading: string, screen: string, games: string }

/** What waits in each domain of the « Plus » sheet; an unknown count (failed read) gives an empty line. */
export function moreSummaries(
  supplements: { isStopped: boolean, status: { active: boolean }, takenToday: boolean }[] | null,
  unclassified: number | null,
  reading: number | null,
  series: number | null,
  gameSuggestions: number | null,
): MoreSummaries {
  const active = supplements?.filter(s => !s.isStopped && s.status.active) ?? null
  const left = active?.filter(s => !s.takenToday).length ?? 0
  return {
    health: active === null ? '' : !active.length ? 'Aucune prise aujourd’hui' : left ? `${left} prise${left > 1 ? 's' : ''} à faire` : 'Prises faites',
    budget: unclassified === null ? '' : unclassified ? `${unclassified} opération${unclassified > 1 ? 's' : ''} à ranger` : 'Tout est rangé',
    reading: reading === null ? '' : reading ? `${reading} livre${reading > 1 ? 's' : ''} en cours` : 'Aucun livre en cours',
    screen: series === null ? '' : series ? `${series} série${series > 1 ? 's' : ''} en cours` : 'Aucune série en cours',
    games: gameSuggestions === null ? '' : gameSuggestions ? `${gameSuggestions} suggestion${gameSuggestions > 1 ? 's' : ''} de Claude` : 'Ludothèque',
  }
}
