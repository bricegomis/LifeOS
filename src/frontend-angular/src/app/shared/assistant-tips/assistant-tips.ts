/**
 * Assistant tips (ADR 0032): on the pages where Claude can act through the MCP connector, a floating
 * sparkle shows a few example requests. Each page has its label (for the settings) and its examples.
 * Keys are the menu paths of `shell/navigation.ts`; a tip shows on the page itself, not on its detail pages.
 */
export interface AssistantTip { label: string, examples: string[] }

export const ASSISTANT_TIPS: Record<string, AssistantTip> = {
  '/recipes': { label: 'Recettes', examples: [
    'Propose-moi trois recettes pour la semaine avec les aliments de la bibliothèque',
    'Ajoute la recette de cette page : [colle l’adresse]',
    'Mets 8/10 de la part de Mia au dhal de lentilles corail',
  ] },
  '/foods': { label: 'Aliments', examples: [
    'Ajoute le quinoa, le sarrasin et les lentilles vertes avec leurs valeurs Ciqual',
    'Complète les aliments marqués « À compléter »',
    'Trouve une photo pour chaque aliment qui n’en a pas',
  ] },
  '/planning': { label: 'Semainier', examples: [
    'Propose-moi les repas de la semaine prochaine, en regardant mon agenda',
    'Place mes séances de sport de la semaine prochaine pour tenir mes objectifs',
    'Ajoute à mes règles : poisson le mercredi, batch cooking le dimanche',
  ] },
  '/needs': { label: 'Besoins', examples: [
    'J’ai mangé 40 g de lentilles corail ce midi, ça a bien passé',
    'Note que Léo doit éviter les arachides',
    'On n’a pas de micro-ondes, et le four chauffe par le bas',
  ] },
  '/products': { label: 'Produits et prix', examples: [
    'Ajoute le riz basmati 1 kg à 3,49 € chez Carrefour',
    'Quel est le prix au kilo le plus bas pour les flocons d’avoine ?',
  ] },
  '/stores': { label: 'Magasins', examples: [
    'Ajoute les magasins Biocoop et Grand Frais',
  ] },
  '/tickets': { label: 'Tickets', examples: [
    'Lis mes tickets en attente et ajoute les prix des produits',
    'Marque le ticket du 3 décembre comme traité',
  ] },
  '/sports': { label: 'Sport', examples: [
    'J’ai couru 8 km ce matin en 45 minutes',
    'Comment s’est passée ma semaine de sport ?',
  ] },
  '/sports/standing': { label: 'Où j’en suis', examples: [
    'Où j’en suis en course, et quelle distance pour ma prochaine sortie longue ?',
    'Mon arrêt de novembre était une blessure, note-le',
    'J’ai mal au dos, mets mes défis en pause',
  ] },
  '/sports/sessions': { label: 'Séances', examples: [
    'Ajoute ma séance d’escalade d’hier soir, 1 h 30',
    'Lis la photo du WOD de ce soir et note les charges dans la séance',
    'J’ai encore mal aux cuisses depuis le crossfit de mardi, note-le',
  ] },
  '/sports/progress': { label: 'Progression', examples: [
    'Où en sont mes records à la chaise ?',
  ] },
  '/sports/routines': { label: 'Routines', examples: [
    'Crée-moi une routine de 10 minutes pour le dos, à faire le matin',
    'J’ai fait la chaise, 4 séries de 45 s',
    'Ajoute le gainage latéral à ma routine du soir',
  ] },
  '/sports/exercises': { label: 'Exercices', examples: [
    'Propose-moi des exercices pour renforcer les genoux, à la maison',
    'Décris le pont fessier comme le ferait un kiné',
    'Ajoute les mouvements CrossFit de haltérophilie avec leurs acronymes, photos et vidéos',
  ] },
  '/sports/challenges': { label: 'Défis', examples: [
    'J’ai fait 30 pompes',
    'Crée un défi de 50 squats par jour',
  ] },
  '/sports/goals': { label: 'Objectifs et consignes', examples: [
    'Fixe-moi un objectif de course de 30 km par semaine, +5 % chaque semaine',
    'Ajoute à mes consignes : jamais de jambes à moins de 48 h d’un footing',
    'Où en sont mes objectifs cette semaine ?',
  ] },
  '/sports/templates': { label: 'Séances types', examples: [
    'Crée une séance type « Fractionné 10 × 400 m »',
  ] },
  '/tasks': { label: 'Tâches', examples: [
    'Qu’est-ce qui me reste à faire aujourd’hui ?',
    'J’ai appelé le plombier ce matin, coche-le',
    'Reporte le rendez-vous à la banque à lundi',
  ] },
  '/tasks/all': { label: 'Toutes les tâches', examples: [
    'Rappelle-moi de renouveler l’assurance habitation avant le 15',
    'Trouve toutes mes tâches sur la voiture',
  ] },
  '/tasks/routines': { label: 'Routines du foyer', examples: [
    'Rappelle-moi de changer les draps toutes les deux semaines',
    'J’ai changé les draps hier',
  ] },
  '/tasks/projects': { label: 'Projets', examples: [
    'Crée un projet « Vacances d’été » avec ses étapes et des échéances',
    'Où en est le projet Déménagement ?',
  ] },
  '/tasks/bags': { label: 'Prêt à partir', examples: [
    'Crée un sac « Week-end chez mes parents » avec ce qu’il me faut pour deux jours',
    'Ajoute un cadenas à mon sac de piscine',
    'Duplique mon sac de sport pour la randonnée et adapte la liste',
  ] },
  '/health': { label: 'Santé', examples: [
    'J’ai pris ma vitamine D',
    'J’ai mal au ventre depuis midi, 6/10',
  ] },
  '/health/sleep': { label: 'Sommeil', examples: [
    'Comment ai-je dormi cette semaine ?',
  ] },
  '/health/supplements': { label: 'Compléments', examples: [
    'Ajoute le magnésium bisglycinate, 300 mg le soir, boîte de 120 à 24 €',
    'J’ai pris ma vitamine D',
  ] },
  '/health/symptoms': { label: 'Symptômes', examples: [
    'J’ai mal au ventre depuis midi, 6/10',
    'Rien à signaler aujourd’hui',
  ] },
  '/health/markers': { label: 'Marqueurs', examples: [
    'Suis la ferritine avec une cible entre 50 et 150',
    'Quels marqueurs dois-je refaire bientôt ?',
    'Propose-moi la fiche du catalogue de chacun de mes marqueurs',
  ] },
  '/health/analyses': { label: 'Analyses', examples: [
    'Lis mon dernier document d’analyses et enregistre les valeurs',
  ] },
  '/health/measures': { label: 'Mesures', examples: [
    'Ajoute mon poids de ce matin : 72,4 kg',
    'Suis mon tour de taille avec une cible de 85 cm',
  ] },
  '/health/documents': { label: 'Documents', examples: [
    'Lis mon dernier compte rendu et résume-le',
  ] },
  '/health/appointments': { label: 'Rendez-vous', examples: [
    'Ajoute mon rendez-vous chez le dentiste mardi à 9 h',
    'Voici l’e-mail de confirmation, ajoute le rendez-vous : [colle l’e-mail]',
  ] },
  '/budget': { label: 'Budget', examples: [
    'Où est-ce que j’ai dépassé ce mois-ci ?',
    'Classe les opérations non classées du mois',
  ] },
  '/budget/operations': { label: 'Opérations', examples: [
    'Classe les opérations non classées du mois',
    'Ajoute 45 € de pharmacie payés en espèces hier',
  ] },
  '/budget/lines': { label: 'Lignes prévues', examples: [
    'Crée mes lignes prévues depuis ce fichier Excel : [joins le fichier]',
    'Le loyer passe à 950 € à partir de janvier',
  ] },
  '/budget/rules': { label: 'Règles', examples: [
    'Crée une règle : ce qui contient « NETFLIX » va dans Abonnements',
  ] },
  '/budget/trend': { label: 'Évolution', examples: [
    'Comment évoluent mes courses depuis six mois ?',
  ] },
  '/notes': { label: 'Notes', examples: [
    'Range mes notes « À trier » : propose-moi une place pour chacune, puis déplace-les',
    'Résume ma page « Filtration d’eau » et ajoute les pièces à acheter à la fin',
    'Retrouve mes notes sur le chalet et crée une page qui les relie',
  ] },
  '/reading': { label: 'Livres et BD', examples: [
    'Voici ma liste Babelio, ajoute ces livres comme lus avec leur note : [colle la liste]',
    'Suggère-moi trois livres d’après mes notes',
    'Quels tomes me manquent dans mes séries ? Trouve aussi leurs jaquettes',
  ] },
  '/screen': { label: 'Films et séries', examples: [
    'Suggère-nous trois films à voir en famille ce week-end',
    'J’en suis à S2E5 de Severance',
    'On a vu Le Voyage de Chihiro hier soir avec Mia, 9/10 chacun',
  ] },
  '/games': { label: 'Jeux de société', examples: [
    'Suggère-nous un jeu coopératif pour 4 joueurs dès 8 ans',
    'Ajoute Azul et Les Aventuriers du Rail à la ludothèque',
    'Mets 8/10 de la part de Léo à Dixit',
  ] },
  '/video-games': { label: 'Jeux vidéo', examples: [
    'Ajoute mes jeux Switch à la bibliothèque',
    'Que me conseilles-tu après Zelda ?',
    'Mets 9/10 de la part de Léo à Mario Kart',
  ] },
}

/** Choices kept on the device: the global switch, the pages where the sparkle is hidden, and those already shown once. */
export interface AssistantTipsPrefs { enabled: boolean, hidden: string[], seen: string[] }

export const DEFAULT_TIPS_PREFS: AssistantTipsPrefs = { enabled: true, hidden: [], seen: [] }

const KEY = 'lifeos.assistant-tips'

/** Stored choices; anything unreadable gives the defaults. Unknown pages are dropped. */
export function parseTipsPrefs(raw: string | null): AssistantTipsPrefs {
  if (!raw) return DEFAULT_TIPS_PREFS
  try {
    const value = JSON.parse(raw) as Partial<Record<keyof AssistantTipsPrefs, unknown>>
    const pages = (list: unknown) => Array.isArray(list) ? [...new Set(list.filter((page): page is string => typeof page === 'string' && page in ASSISTANT_TIPS))] : []
    return { enabled: value.enabled !== false, hidden: pages(value.hidden), seen: pages(value.seen) }
  } catch {
    return DEFAULT_TIPS_PREFS
  }
}

export function readTipsPrefs(storage: Pick<Storage, 'getItem'> | undefined = globalThis.localStorage): AssistantTipsPrefs {
  try { return parseTipsPrefs(storage?.getItem(KEY) ?? null) } catch { return DEFAULT_TIPS_PREFS }
}

export function writeTipsPrefs(prefs: AssistantTipsPrefs, storage: Pick<Storage, 'setItem'> | undefined = globalThis.localStorage): void {
  try { storage?.setItem(KEY, JSON.stringify(prefs)) } catch { /* private mode: the choices last until the page is reloaded */ }
}

/** The tip of a page, when the sparkle shows there: tips switched on and the page not hidden. */
export function visibleTip(page: string | null, prefs: AssistantTipsPrefs): AssistantTip | null {
  if (!page || !prefs.enabled || prefs.hidden.includes(page)) return null
  return ASSISTANT_TIPS[page] ?? null
}

/** The bubble opens by itself only on the first visit of a page. */
export function opensByItself(page: string | null, prefs: AssistantTipsPrefs): boolean {
  return visibleTip(page, prefs) !== null && !prefs.seen.includes(page!)
}

export function withPage(list: string[], page: string): string[] {
  return list.includes(page) ? list : [...list, page]
}

/**
 * A request as shown in the bubble, in French typography: inside « » and with a non-breaking space before : ; ? !,
 * so a quote mark or a punctuation mark never starts a line alone. The link and the copy keep the plain text.
 */
export function quotedRequest(request: string): string {
  return `«\u00a0${request.replace(/ ([:;?!»])/g, '\u00a0$1').replace(/« /g, '«\u00a0')}\u00a0»`
}

/** A new Claude conversation with the request already typed, to adjust before sending. */
export function claudeUrl(request: string): string {
  return `https://claude.ai/new?q=${encodeURIComponent(request)}`
}
