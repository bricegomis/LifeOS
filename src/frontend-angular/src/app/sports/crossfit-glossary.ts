/**
 * Glossary of CrossFit terms and acronyms (ADR 0040): formats of a WOD, levels, loads and movement acronyms. Fixed text
 * changed by pull request; a movement entry (`movement`) points to the exercises page, searched by that acronym.
 */
export type GlossaryCategory = 'format' | 'level' | 'load' | 'movement'

export interface GlossaryEntry {
  term: string
  category: GlossaryCategory
  /** French explanation. */
  meaning: string
  /** The English words behind the acronym. */
  english: string
  /** The search to run on the exercises page for a movement. */
  movement?: string
}

export const GLOSSARY_CATEGORIES: Readonly<Record<GlossaryCategory, string>> = {
  format: 'Format', level: 'Niveau', load: 'Charge', movement: 'Mouvement',
}

export const GLOSSARY: readonly GlossaryEntry[] = [
  { term: 'WOD', category: 'format', meaning: 'L’entraînement du jour, affiché au tableau.', english: 'Workout Of the Day' },
  { term: 'AMRAP', category: 'format', meaning: 'Faire le plus de tours (ou de répétitions) possible dans un temps donné.', english: 'As Many Rounds (Reps) As Possible' },
  { term: 'EMOM', category: 'format', meaning: 'Une série au début de chaque minute ; le temps restant est du repos.', english: 'Every Minute On the Minute' },
  { term: 'E2MOM', category: 'format', meaning: 'Comme l’EMOM, mais toutes les deux minutes.', english: 'Every 2 Minutes On the Minute' },
  { term: 'For Time', category: 'format', meaning: 'Finir le travail prescrit le plus vite possible ; le score est le temps.', english: 'For Time' },
  { term: 'Time cap', category: 'format', meaning: 'Durée maximale d’un For Time : au-delà, on s’arrête et le score compte les répétitions faites.', english: 'Time cap' },
  { term: 'Tabata', category: 'format', meaning: '8 tours de 20 s d’effort et 10 s de repos, soit 4 minutes.', english: 'Tabata' },
  { term: 'Chipper', category: 'format', meaning: 'Une longue liste de mouvements à enchaîner une seule fois, chacun en grand nombre.', english: 'Chipper' },
  { term: 'Rounds', category: 'format', meaning: 'Un nombre de tours fixé, par exemple 5 tours de la même série.', english: 'Rounds for time' },
  { term: 'Rx', category: 'level', meaning: 'Séance faite comme prescrite : charges, hauteurs et mouvements du tableau.', english: 'As prescribed' },
  { term: 'Scaled', category: 'level', meaning: 'Version adaptée à ton niveau : charge, mouvement ou volume allégés.', english: 'Scaled' },
  { term: 'Rx+', category: 'level', meaning: 'Version plus difficile que la prescrite, proposée par certaines salles.', english: 'Rx plus' },
  { term: 'RM', category: 'load', meaning: 'Charge maximale pour un nombre de répétitions : 1RM, 3RM, 5RM.', english: 'Repetition Maximum' },
  { term: 'PR', category: 'load', meaning: 'Record personnel sur un mouvement ou un WOD.', english: 'Personal Record' },
  { term: 'lb / kg', category: 'load', meaning: 'Les charges américaines sont en livres : 95 lb ≈ 43 kg, 65 lb ≈ 29 kg, 135 lb ≈ 61 kg.', english: 'Pounds / kilograms' },
  { term: 'T2B', category: 'movement', meaning: 'Suspendu à la barre, amener les orteils à la barre.', english: 'Toes To Bar', movement: 'T2B' },
  { term: 'K2E', category: 'movement', meaning: 'Suspendu à la barre, amener les genoux aux coudes.', english: 'Knees To Elbows', movement: 'K2E' },
  { term: 'C2B', category: 'movement', meaning: 'Traction où la poitrine touche la barre.', english: 'Chest To Bar pull-up', movement: 'C2B' },
  { term: 'DU', category: 'movement', meaning: 'Saut à la corde où elle passe deux fois sous les pieds.', english: 'Double Under', movement: 'DU' },
  { term: 'SU', category: 'movement', meaning: 'Saut à la corde simple, un passage par saut.', english: 'Single Under', movement: 'SU' },
  { term: 'WB', category: 'movement', meaning: 'Squat suivi d’un lancer de médecine-ball sur une cible au mur.', english: 'Wall Ball', movement: 'WB' },
  { term: 'KBS', category: 'movement', meaning: 'Balancé de la kettlebell par l’extension des hanches.', english: 'Kettlebell Swing', movement: 'KBS' },
  { term: 'HSPU', category: 'movement', meaning: 'Pompe en équilibre sur les mains, pieds au mur.', english: 'Handstand Push-Up', movement: 'HSPU' },
  { term: 'HSW', category: 'movement', meaning: 'Marche sur les mains.', english: 'Handstand Walk', movement: 'HSW' },
  { term: 'MU', category: 'movement', meaning: 'Traction suivie d’un dip pour passer au-dessus de la barre (BMU) ou des anneaux (RMU).', english: 'Muscle-Up (Bar / Ring)', movement: 'MU' },
  { term: 'C&J', category: 'movement', meaning: 'Épaulé jeté : la barre monte du sol aux épaules, puis au-dessus de la tête.', english: 'Clean and Jerk', movement: 'C&J' },
  { term: 'SN', category: 'movement', meaning: 'Arraché : la barre monte du sol au-dessus de la tête en un seul geste.', english: 'Snatch', movement: 'SN' },
  { term: 'OHS', category: 'movement', meaning: 'Squat avec la barre tenue bras tendus au-dessus de la tête.', english: 'Overhead Squat', movement: 'OHS' },
  { term: 'FS', category: 'movement', meaning: 'Squat avec la barre posée sur l’avant des épaules.', english: 'Front Squat', movement: 'FS' },
  { term: 'BS', category: 'movement', meaning: 'Squat avec la barre posée sur les trapèzes.', english: 'Back Squat', movement: 'BS' },
  { term: 'DL', category: 'movement', meaning: 'Soulevé de terre : lever la barre du sol jusqu’à la position debout.', english: 'Deadlift', movement: 'DL' },
  { term: 'SDHP', category: 'movement', meaning: 'Tirage menton avec une barre ou une kettlebell, départ en soulevé de terre.', english: 'Sumo Deadlift High Pull', movement: 'SDHP' },
  { term: 'GHD', category: 'movement', meaning: 'Banc pour travailler abdominaux et lombaires (sit-up, extension).', english: 'Glute-Ham Developer', movement: 'GHD' },
  { term: 'BJ', category: 'movement', meaning: 'Burpee suivi d’un saut par-dessus la barre ou un obstacle.', english: 'Bar-facing burpee / Burpee Jump', movement: 'BJ' },
  { term: 'BBJO', category: 'movement', meaning: 'Burpee avec saut sur ou par-dessus la barre.', english: 'Burpee Box Jump Over', movement: 'BBJO' },
]

const plain = (text: string) => text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase()

/** Entries of a category (every one when empty) whose term, meaning or English words contain each typed word. */
export function filterGlossary(query: string, category: GlossaryCategory | '' = ''): GlossaryEntry[] {
  const words = plain(query).split(/\s+/).filter(Boolean)
  return GLOSSARY.filter(g => (!category || g.category === category)
    && words.every(w => plain(`${g.term} ${g.meaning} ${g.english}`).includes(w)))
}
