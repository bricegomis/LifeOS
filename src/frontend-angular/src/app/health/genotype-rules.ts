import type { GeneticVariantDto, GeneticVariantRequest, GenotypeDto } from './health.models.ts'

/** What a variant's genotype says about the watched allele (ADR 0026), as a label and a tag colour. */
export function variantReading(v: Pick<GeneticVariantDto, 'status' | 'copies' | 'watchAllele'>): { label: string, tag: string } {
  if (v.status === 'unread') return { label: 'Non lu', tag: '' }
  if (v.status === 'not_found') return { label: 'Non trouvé', tag: '' }
  if (v.status === 'no_call') return { label: 'Non lu par la puce', tag: '' }
  if (v.copies === null) return { label: 'Lu', tag: '' }
  return [{ label: 'Aucune copie', tag: 'is-ok' }, { label: 'Une copie', tag: 'is-warn' }, { label: 'Deux copies', tag: 'is-off' }][v.copies] ?? { label: 'Lu', tag: '' }
}

export function genotypeLabel(v: Pick<GeneticVariantDto, 'genotype' | 'status'>): string {
  return v.status === 'found' || v.status === 'no_call' ? v.genotype ?? '—' : '—'
}

/** The ApoE card: E3/E3, with or without E4, or indeterminate. */
export function apoeSummary(a: GenotypeDto['apoE']): { label: string, short: string, tag: string, tagLabel: string } {
  if (!a.label) return { label: 'indéterminé', short: '?', tag: '', tagLabel: 'Indéterminé' }
  const e4 = a.label.includes('E4')
  return { label: a.label, short: a.label.replaceAll('E', ''), tag: e4 ? 'is-warn' : 'is-ok', tagLabel: e4 ? 'Avec E4' : 'Sans E4' }
}

/** Variants by group, groups in the order given, ungrouped last. */
export function variantGroups(variants: GeneticVariantDto[]): { name: string, variants: GeneticVariantDto[] }[] {
  const groups = new Map<string, GeneticVariantDto[]>()
  for (const v of variants) groups.set(v.group || 'Autres', [...(groups.get(v.group || 'Autres') ?? []), v])
  return [...groups.entries()].map(([name, list]) => ({ name, variants: list }))
    .sort((a, b) => (a.name === 'Autres' ? 1 : 0) - (b.name === 'Autres' ? 1 : 0) || a.name.localeCompare(b.name, 'fr'))
}

export interface VariantDraft {
  rsid: string, gene: string, name: string, group: string, watchAllele: string, markerIds: string[], about: string, means: string, todo: string
}

export function variantDraftOf(v: GeneticVariantDto | null): VariantDraft {
  return {
    rsid: v?.rsid ?? '', gene: v?.gene ?? '', name: v?.name ?? '', group: v?.group ?? '', watchAllele: v?.watchAllele ?? '',
    markerIds: [...(v?.markerIds ?? [])], about: v?.about ?? '', means: v?.means ?? '', todo: v?.todo ?? '',
  }
}

export function normalizeRsid(value: string): string | null {
  const id = value.trim().toLowerCase()
  return /^rs[0-9]{1,12}$/.test(id) ? id : null
}

/** The request, or the message to show. */
export function variantRequest(d: VariantDraft): GeneticVariantRequest | string {
  const rsid = normalizeRsid(d.rsid)
  if (!rsid) return 'rsID invalide : « rs » suivi de chiffres, ex. rs1801133.'
  const text = (value: string) => value.trim() || null
  return {
    rsid, gene: text(d.gene), name: text(d.name), group: text(d.group), watchAllele: d.watchAllele || null, markerIds: d.markerIds,
    about: text(d.about), means: text(d.means), todo: text(d.todo),
  }
}
