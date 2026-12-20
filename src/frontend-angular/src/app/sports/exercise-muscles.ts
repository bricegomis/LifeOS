import type { ExerciseContraction, ExerciseDto, ExerciseKind, ExerciseLevel, ExerciseProposalDto, ExerciseProposalLineDto, ExerciseWeekSetsDto } from './sports.models'

/** What the filters and the muscle search read: a library exercise or a catalogue one. */
export type ExerciseCard = Pick<ExerciseDto, 'name' | 'aliases' | 'kind' | 'contraction' | 'level' | 'atHome' | 'atGym' | 'equipment' | 'primaryMuscles' | 'secondaryMuscles'>

/**
 * Rules of the exercise card and of the exercises page (ADR 0028): 36 muscles in 16 zones (same codes as the API's
 * ExerciseCatalog), labels of the fixed lists, this week's heat on the silhouette, filters and the muscle search.
 */
export interface Zone { code: string, name: string, muscles: readonly string[] }

export const ZONES: readonly Zone[] = [
  { code: 'neck', name: 'Cou', muscles: ['neck', 'nape', 'traps-upper'] },
  { code: 'shoulders', name: 'Épaules', muscles: ['shoulder-front', 'shoulder-side', 'deltoid-rear'] },
  { code: 'chest', name: 'Pectoraux', muscles: ['chest-upper', 'chest-lower', 'serratus-anterior'] },
  { code: 'upper_back', name: 'Haut du dos', muscles: ['traps-mid', 'traps-lower', 'lats-upper', 'lats-mid', 'lats-lower'] },
  { code: 'lower_back', name: 'Lombaires', muscles: ['lower-back-erectors', 'lower-back-ql'] },
  { code: 'abs', name: 'Abdominaux', muscles: ['abs-upper', 'abs-lower'] },
  { code: 'obliques', name: 'Obliques', muscles: ['obliques'] },
  { code: 'biceps', name: 'Biceps', muscles: ['biceps'] },
  { code: 'triceps', name: 'Triceps', muscles: ['triceps-long', 'triceps-lateral'] },
  { code: 'forearms', name: 'Avant-bras', muscles: ['forearm', 'forearm-flexors', 'forearm-extensors'] },
  { code: 'hips', name: 'Hanches', muscles: ['hip-flexor'] },
  { code: 'glutes', name: 'Fessiers', muscles: ['gluteus-maximus', 'gluteus-medius'] },
  { code: 'quadriceps', name: 'Quadriceps', muscles: ['quads'] },
  { code: 'hamstrings', name: 'Ischios', muscles: ['hamstrings-medial', 'hamstrings-lateral'] },
  { code: 'adductors', name: 'Adducteurs', muscles: ['adductors'] },
  { code: 'calves', name: 'Mollets', muscles: ['calves-gastroc-medial', 'calves-gastroc-lateral', 'calves-soleus', 'tibialis-anterior'] },
]

export const MUSCLES: Readonly<Record<string, string>> = {
  'neck': 'Sterno-cléido-mastoïdien', 'nape': 'Nuque', 'traps-upper': 'Trapèze supérieur',
  'shoulder-front': 'Deltoïde antérieur', 'shoulder-side': 'Deltoïde latéral', 'deltoid-rear': 'Deltoïde postérieur',
  'chest-upper': 'Pectoral haut', 'chest-lower': 'Pectoral bas', 'serratus-anterior': 'Dentelé antérieur',
  'traps-mid': 'Trapèze moyen et rhomboïdes', 'traps-lower': 'Trapèze inférieur', 'lats-upper': 'Grand dorsal haut',
  'lats-mid': 'Grand dorsal milieu', 'lats-lower': 'Grand dorsal bas', 'lower-back-erectors': 'Érecteurs du rachis',
  'lower-back-ql': 'Carré des lombes', 'abs-upper': 'Grand droit haut', 'abs-lower': 'Grand droit bas', 'obliques': 'Obliques',
  'biceps': 'Biceps', 'triceps-long': 'Triceps, long chef', 'triceps-lateral': 'Triceps, vaste latéral', 'forearm': 'Avant-bras',
  'forearm-flexors': 'Fléchisseurs du poignet', 'forearm-extensors': 'Extenseurs du poignet', 'hip-flexor': 'Fléchisseurs de hanche',
  'gluteus-maximus': 'Grand fessier', 'gluteus-medius': 'Moyen fessier', 'quads': 'Quadriceps', 'hamstrings-medial': 'Ischios internes',
  'hamstrings-lateral': 'Biceps fémoral', 'adductors': 'Adducteurs', 'calves-gastroc-medial': 'Gastrocnémien interne',
  'calves-gastroc-lateral': 'Gastrocnémien externe', 'calves-soleus': 'Soléaire', 'tibialis-anterior': 'Jambier antérieur',
}

export const KINDS: Readonly<Record<ExerciseKind, string>> = { strength: 'Renforcement', core: 'Gainage', mobility: 'Mobilité', stretch: 'Étirement', cardio: 'Cardio', crossfit: 'CrossFit' }
export const CONTRACTIONS: Readonly<Record<ExerciseContraction, string>> = {
  concentric_eccentric: 'Concentrique et excentrique', isometric: 'Isométrique', eccentric: 'Excentrique',
  static_stretch: 'Étirement statique', active_mobility: 'Mobilité active', motor_control: 'Contrôle moteur',
}
export const LEVELS: Readonly<Record<ExerciseLevel, string>> = { beginner: 'Débutant', intermediate: 'Intermédiaire', advanced: 'Avancé' }
export const EQUIPMENT: Readonly<Record<string, string>> = {
  bodyweight: 'Poids du corps', mat: 'Tapis', band: 'Élastique', dumbbell: 'Haltère', kettlebell: 'Kettlebell', bench: 'Banc',
  chair: 'Chaise', step: 'Marche', barbell: 'Barre', cable: 'Poulie', machine: 'Machine',
  pullup_bar: 'Barre de traction', foam_roller: 'Rouleau de massage', exercise_ball: 'Swiss ball', medicine_ball: 'Médecine-ball',
  rings: 'Anneaux', jump_rope: 'Corde à sauter', plyo_box: 'Box de saut', rower: 'Rameur', assault_bike: 'Vélo d’assaut',
  climbing_rope: 'Corde à grimper', sandbag: 'Sac de sable',
}

/** The muscle of a silhouette path (`biceps-left` → `biceps`); null for the head, hands, knees and other regions without one. */
export function muscleOfPath(pathId: string): string | null {
  const code = pathId.replace(/-(left|right)$/, '')
  return code in MUSCLES ? code : null
}

export function zoneOf(muscle: string): Zone | undefined { return ZONES.find(zone => zone.muscles.includes(muscle)) }

export function isZoneSelected(selected: ReadonlySet<string>, zone: Zone): boolean { return zone.muscles.every(m => selected.has(m)) }

/** Selects every muscle of the zone, or clears them when they all were selected. */
export function toggleZone(selected: ReadonlySet<string>, zone: Zone): Set<string> {
  const next = new Set(selected)
  const all = isZoneSelected(selected, zone)
  for (const muscle of zone.muscles) {
    if (all) next.delete(muscle)
    else next.add(muscle)
  }
  return next
}

export function toggleMuscle(selected: ReadonlySet<string>, muscle: string): Set<string> {
  const next = new Set(selected)
  if (!next.delete(muscle)) next.add(muscle)
  return next
}

export interface SelectionChip { label: string, muscles: readonly string[] }

/** One chip per whole zone (when it has several muscles), else one per muscle, in the zones' order. */
export function selectionChips(selected: ReadonlySet<string>): SelectionChip[] {
  return ZONES.flatMap(zone => {
    const picked = zone.muscles.filter(m => selected.has(m))
    if (!picked.length) return []
    if (picked.length === zone.muscles.length && picked.length > 1) return [{ label: zone.name, muscles: picked }]
    return picked.map(m => ({ label: MUSCLES[m] ?? m, muscles: [m] }))
  })
}

/** One click on the edit silhouette: none → primary → secondary → none. */
export function cycleMuscle(primary: readonly string[], secondary: readonly string[], muscle: string): { primary: string[], secondary: string[] } {
  if (primary.includes(muscle)) return { primary: primary.filter(m => m !== muscle), secondary: [...secondary, muscle] }
  if (secondary.includes(muscle)) return { primary: [...primary], secondary: secondary.filter(m => m !== muscle) }
  return { primary: [...primary, muscle], secondary: [...secondary] }
}

/** Sets of the last 7 days per muscle: 1 per set for a primary muscle, ½ for a secondary one. */
export function weekHeat(exercises: readonly ExerciseDto[], week: readonly ExerciseWeekSetsDto[]): Record<string, number> {
  const heat: Record<string, number> = Object.fromEntries(Object.keys(MUSCLES).map(m => [m, 0]))
  const byId = new Map(exercises.map(e => [e.id, e]))
  for (const { exerciseId, sets } of week) {
    const exercise = byId.get(exerciseId)
    if (!exercise) continue
    for (const m of exercise.primaryMuscles) if (m in heat) heat[m] = (heat[m] ?? 0) + sets
    for (const m of exercise.secondaryMuscles) if (m in heat) heat[m] = (heat[m] ?? 0) + sets / 2
  }
  return heat
}

/** 0 (none), then 1-2, 3-5, 6-9, 10 and more sets. */
export function heatLevel(sets: number): 0 | 1 | 2 | 3 | 4 {
  if (sets <= 0) return 0
  if (sets < 3) return 1
  if (sets < 6) return 2
  if (sets < 10) return 3
  return 4
}

/** Zones without a single set this week. */
export function idleZones(heat: Readonly<Record<string, number>>): string[] {
  return ZONES.filter(zone => zone.muscles.every(m => !heat[m])).map(zone => zone.name)
}

export interface ExerciseFilters {
  query: string
  where: '' | 'home' | 'gym'
  kinds: ReadonlySet<ExerciseKind>
  contraction: ExerciseContraction | ''
  equipment: string
  level: ExerciseLevel | ''
}

export function emptyFilters(): ExerciseFilters { return { query: '', where: '', kinds: new Set(), contraction: '', equipment: '', level: '' } }

const plain = (text: string) => text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase()
/** A word of the name or of an acronym (T2B), accents and case ignored. */
const nameMatches = (exercise: Pick<ExerciseCard, 'name' | 'aliases'>, word: string) =>
  plain(exercise.name).includes(word) || (exercise.aliases ?? []).some(a => plain(a).includes(word))

export function matchesFilters(exercise: ExerciseCard, f: ExerciseFilters): boolean {
  const query = plain(f.query.trim())
  return (!query || nameMatches(exercise, query))
    && (f.where !== 'home' || exercise.atHome) && (f.where !== 'gym' || exercise.atGym)
    && (!f.kinds.size || (!!exercise.kind && f.kinds.has(exercise.kind)))
    && (!f.contraction || exercise.contraction === f.contraction)
    && (!f.equipment || exercise.equipment.includes(f.equipment))
    && (!f.level || exercise.level === f.level)
}

/**
 * Exercises to add to a routine, found by words of their name (accents and case ignored): the household's own and the
 * shared ones it uses first, then the other shared ones, by name; archived and excluded ones left out.
 */
export function pickExercises<T extends Pick<ExerciseDto, 'id' | 'name' | 'aliases' | 'isArchived'>>(
  exercises: readonly T[], query: string, mine: ReadonlySet<string>, excluded: ReadonlySet<string>, limit = 40,
): T[] {
  const words = plain(query).split(/\s+/).filter(Boolean)
  return exercises
    .filter(e => !e.isArchived && !excluded.has(e.id) && words.every(w => nameMatches(e, w)))
    .sort((a, b) => Number(mine.has(b.id)) - Number(mine.has(a.id)) || a.name.localeCompare(b.name, 'fr'))
    .slice(0, limit)
}

/** Exercises where a selected muscle is primary, then those where one is only secondary, each sorted by name. */
export function byMuscles<T extends ExerciseCard>(exercises: readonly T[], selected: ReadonlySet<string>): { primary: T[], secondary: T[] } {
  const sorted = [...exercises].sort((a, b) => a.name.localeCompare(b.name, 'fr'))
  const primary = sorted.filter(e => e.primaryMuscles.some(m => selected.has(m)))
  const secondary = sorted.filter(e => !primary.includes(e) && e.secondaryMuscles.some(m => selected.has(m)))
  return { primary, secondary }
}

/** Type, contraction and level, then equipment, as short tags. */
export function cardTags(exercise: ExerciseCard): string[] {
  return [
    exercise.kind ? KINDS[exercise.kind] : null,
    exercise.contraction ? CONTRACTIONS[exercise.contraction] : null,
    exercise.level ? LEVELS[exercise.level] : null,
    ...exercise.equipment.map(code => EQUIPMENT[code] ?? code),
  ].filter((tag): tag is string => !!tag)
}

export function whereLabel(exercise: Pick<ExerciseDto, 'atHome' | 'atGym'>): string {
  if (exercise.atHome && exercise.atGym) return 'Maison ou salle'
  return exercise.atGym ? 'Salle' : 'Maison'
}

/** Non-empty lines of a text typed one item per line. */
export function textLines(text: string | null | undefined): string[] {
  return (text ?? '').split('\n').map(line => line.trim()).filter(Boolean)
}

/** The privacy-enhanced embed of a YouTube link, or null for any other link (opened outside). */
export function youtubeEmbed(url: string | null | undefined): string | null {
  if (!url) return null
  let parsed: URL
  try { parsed = new URL(url) } catch { return null }
  if (parsed.protocol !== 'https:') return null
  const host = parsed.hostname.replace(/^(www|m)\./, '')
  let videoId: string | null = null
  if (host === 'youtu.be') videoId = parsed.pathname.slice(1)
  else if (host === 'youtube.com' || host === 'youtube-nocookie.com') {
    videoId = parsed.pathname === '/watch' ? parsed.searchParams.get('v') : parsed.pathname.match(/^\/(?:embed|shorts)\/([^/]+)/)?.[1] ?? null
  }
  return videoId && /^[\w-]{6,20}$/.test(videoId) ? `https://www.youtube-nocookie.com/embed/${videoId}` : null
}

/** « 3 × 45 s par côté à 2 kg » for a proposed exercise. */
export function proposalTarget(line: Pick<ExerciseProposalLineDto, 'sets' | 'target' | 'measure' | 'perSide' | 'loadKg'>): string {
  const load = line.loadKg ? ` à ${String(line.loadKg).replace('.', ',')} kg` : ''
  return `${line.sets} × ${line.target}${line.measure === 'hold' ? ' s' : ' rép.'}${line.perSide ? ' par côté' : ''}${load}`
}

const DAY_NAMES = ['lun', 'mar', 'mer', 'jeu', 'ven', 'sam', 'dim']

/** What accepting does: « Nouvelle routine « Récup course » · mar, jeu, sam · soir » or « Ajout à « Dos et épaules » ». */
export function proposalEffect(p: Pick<ExerciseProposalDto, 'routineId' | 'routineName' | 'days' | 'moment' | 'lines'>): string {
  const count = `${p.lines.length} exercice${p.lines.length > 1 ? 's' : ''}`
  if (p.routineId) return `Ajout de ${count} à « ${p.routineName} », dès aujourd’hui`
  const days = p.days.length === 7 ? 'tous les jours' : p.days.map(d => DAY_NAMES[d - 1]).join(', ')
  return `Nouvelle routine « ${p.routineName} » · ${days}${p.moment ? ' · ' + p.moment : ''} · ${count}`
}
