import type { FoodTrialDto, KitchenEquipmentDto, NeedEntryDto, NeedLevel, NeedRuleDto, TrialVerdict } from './needs.models'

/** Levels in display order (ADR 0030). */
export const NEED_LEVELS: { value: NeedLevel, label: string, icon: string, help: string }[] = [
  { value: 'avoid', label: 'Éviter', icon: 'block', help: 'Claude n’en met pas dans une recette, sauf si tu le demandes.' },
  { value: 'limit', label: 'Limiter', icon: 'do_not_disturb_on', help: 'En petite quantité ; la précision dit combien ou quoi préférer.' },
  { value: 'reintroduce', label: 'Réintroduire', icon: 'trending_up', help: 'À remettre peu à peu, au palier actuel, avec un journal d’essais.' },
]

export const VERDICTS: { value: TrialVerdict, label: string, one: string, many: string, icon: string, tag: string }[] = [
  { value: 'good', label: 'Bien passé', one: 'bien passé', many: 'bien passés', icon: 'check_circle', tag: 'is-ok' },
  { value: 'mild', label: 'Gêne légère', one: 'gêne légère', many: 'gênes légères', icon: 'sentiment_neutral', tag: 'is-warn' },
  { value: 'bad', label: 'Mal passé', one: 'mal passé', many: 'mal passés', icon: 'cancel', tag: 'is-off' },
]

/** « 1 bien passé », « 2 gênes légères ». */
export function verdictCount(verdict: TrialVerdict, count: number): string {
  const v = verdictOf(verdict)
  return `${count} ${count > 1 ? v.many : v.one}`
}

export function levelOf(level: NeedLevel) { return NEED_LEVELS.find(l => l.value === level) ?? NEED_LEVELS[0]! }
export function verdictOf(verdict: TrialVerdict | null) { return VERDICTS.find(v => v.value === verdict) ?? VERDICTS[0]! }

/** The reintroductions (shown as cards), then the other needs grouped by level, empty groups left out. */
export function splitRules(rules: NeedRuleDto[]): { reintroduce: NeedRuleDto[], groups: { level: NeedLevel, label: string, icon: string, rules: NeedRuleDto[] }[] } {
  const bySubject = (a: NeedRuleDto, b: NeedRuleDto) => a.subject.localeCompare(b.subject, 'fr')
  return {
    reintroduce: rules.filter(r => r.level === 'reintroduce').sort(bySubject),
    groups: NEED_LEVELS.filter(l => l.value !== 'reintroduce')
      .map(l => ({ level: l.value, label: l.label, icon: l.icon, rules: rules.filter(r => r.level === l.value).sort(bySubject) }))
      .filter(g => g.rules.length > 0),
  }
}

/** « 3 essais à ce palier », « Aucun essai à ce palier ». */
export function stepSummary(rule: NeedRuleDto): string {
  const n = rule.trialsOfStep
  return n === 0 ? 'Aucun essai à ce palier' : `${n} essai${n > 1 ? 's' : ''} à ce palier`
}

/** The verdict counts of the current step that are not zero. */
export function stepCounts(rule: NeedRuleDto): { verdict: TrialVerdict, count: number, label: string, icon: string, tag: string }[] {
  const counts: Record<TrialVerdict, number> = { good: rule.goodOfStep, mild: rule.mildOfStep, bad: rule.badOfStep }
  return VERDICTS.filter(v => counts[v.value] > 0).map(v => ({ verdict: v.value, count: counts[v.value], label: verdictCount(v.value, counts[v.value]), icon: v.icon, tag: v.tag }))
}

/** What a trial line says after the food link: « dhal · 40 g crues ». */
export function trialText(entry: Pick<NeedEntryDto, 'foodName' | 'what' | 'portion'>): string {
  return [entry.what, entry.portion].filter(x => x).join(' · ')
}

/** The last trial of the journal, if any. */
export function lastTrial(rule: NeedRuleDto): NeedEntryDto | null {
  return rule.journal.find(e => e.kind === 'trial') ?? null
}

/** « Moi : 3 essais, 2 bien passés, 1 gêne légère » for each profile who tried the food, in the order of the trials. */
export function trialsByProfile(trials: Pick<FoodTrialDto, 'profileId' | 'profileName' | 'verdict'>[]): string[] {
  const profiles = [...new Map(trials.map(t => [t.profileId, t.profileName])).entries()]
  return profiles.map(([id, name]) => {
    const own = trials.filter(t => t.profileId === id)
    const parts = VERDICTS.map(v => [v.value, own.filter(t => t.verdict === v.value).length] as const).filter(([, n]) => n > 0)
      .map(([verdict, n]) => verdictCount(verdict, n))
    return `${name} : ${own.length} essai${own.length > 1 ? 's' : ''}, ${parts.join(', ')}`
  })
}

/** Equipment the household has, then what it does not have, by name. */
export function equipmentGroups(equipment: KitchenEquipmentDto[]): { label: string, has: boolean, items: KitchenEquipmentDto[] }[] {
  const byName = (a: KitchenEquipmentDto, b: KitchenEquipmentDto) => a.name.localeCompare(b.name, 'fr')
  return [
    { label: 'Ce que le foyer a', has: true, items: equipment.filter(e => e.has).sort(byName) },
    { label: 'Ce que le foyer n’a pas', has: false, items: equipment.filter(e => !e.has).sort(byName) },
  ].filter(g => g.items.length > 0)
}

/** Trims a free text; an empty one becomes null. */
export function clean(value: string | null | undefined): string | null {
  const text = (value ?? '').trim()
  return text ? text : null
}
