/**
 * « Nouveautés » (ADR 0024): what each delivery changes for the user, shown once per device when the
 * app opens on a new version. A delivery with a visible change adds an entry at the top of `RELEASES`,
 * with the next `id`, in French and in the user's words; a technical delivery adds nothing.
 */
export interface Release {
  /** Grows with each entry; the device remembers the last one it was shown. */
  id: number
  /** Delivery day, `YYYY-MM-DD`. */
  date: string
  items: string[]
}

/** Newest first. */
export const RELEASES: Release[] = [
  { id: 34, date: '2027-01-01', items: [
    'Notifications : un rappel dans la journée si tes routines sportives n’avancent pas assez (« Squat profond : 1 sur 6 séries »), à 12 h, 15 h et 18 h, ou aux heures que tu choisis dans Paramètres › Notifications.',
  ] },
  { id: 33, date: '2027-01-01', items: [
    'Prêt à partir : les fiches ont la taille d’une carte bancaire, 10 par feuille A4.',
  ] },
  { id: 32, date: '2027-01-01', items: [
    'Tâches : « Prêt à partir » garde la liste de tes sacs (piscine, sport, travail…). Coche en préparant, puis « Réinitialiser » pour la prochaine fois.',
    'Prêt à partir : « Générer les fiches » fait un PDF à imprimer recto verso, à découper et à plastifier ; un sac modifié depuis passe « À réimprimer ».',
    'Claude peut lire, créer et modifier tes sacs.',
  ] },
  { id: 31, date: '2026-12-31', items: [
    'Semainier : tes todos et routines du foyer y sont. Ceux qui ont une heure sont à leur place dans la journée, les autres en haut du jour ; coche-les sur place.',
    'Semainier : glisse un todo vers une autre heure ou un autre jour, ou du haut du jour vers une heure (appui long sur téléphone).',
    'Semainier : « Ajouter », ou un clic sur un horaire vide, propose une tâche, une séance ou un repas.',
    'Semainier : un triangle signale tout ce qui se chevauche, et la fenêtre dit avec quoi.',
    'Outlook : les tâches qui ont une heure y partent aussi ; « Privé » n’y écrit que « Occupé ».',
  ] },
  { id: 30, date: '2026-12-27', items: [
    'Films et séries : sur une suggestion de Claude, « Déjà vu » la note comme vue, sans passer par « À voir ».',
  ] },
  { id: 29, date: '2026-12-27', items: [
    'Semainier : un onglet « Repas » montre tous les repas de la semaine en une liste ; touche un repas pour l’ouvrir.',
    'Téléphone : dans le Semainier, pince le calendrier avec deux doigts (ou touche le bouton) pour voir toute la journée sur un écran.',
  ] },
  { id: 28, date: '2026-12-27', items: [
    'Séances de sport : les notes (séance prévue, séance faite, charges, WOD, suites) se lisent en entier, sur plusieurs lignes, avec des retours à la ligne si tu veux.',
    'Semainier sur téléphone : la note d’une séance prévue s’affiche maintenant dans la journée.',
  ] },
  { id: 27, date: '2026-12-27', items: [
    'Repas : une longue note se lit en entier dans la fenêtre du repas, sur plusieurs lignes, avec des retours à la ligne si tu veux.',
    'Semainier sur téléphone : la note d’un repas s’affiche sur plusieurs lignes dans la journée.',
  ] },
  { id: 26, date: '2026-12-24', items: [
    'Opérations : sous « À valider », une opération cochée ou validée avec « Tout valider » disparaît aussitôt de la liste ; « Annuler » la fait revenir.',
    'Recherche : une croix vide le champ d’un geste.',
    'Opérations : après une recherche ou un filtre, « Tout ranger » met toute la liste dans une ligne en une fois, avec une règle pour les prochaines.',
  ] },
  { id: 25, date: '2026-12-24', items: [
    'Films et séries : la page s’ouvre bien plus vite, même avec des centaines de titres.',
    'Longues listes (films, livres, jeux, aliments, recettes, produits, tickets, exercices, tâches, opérations) : la suite s’affiche en descendant, et les images se chargent à l’approche de l’écran.',
  ] },
  { id: 24, date: '2026-12-24', items: [
    'Opérations : la liste montre toutes tes opérations d’un coup, plus seulement un mois ; la recherche porte sur toutes les dates.',
    'Opérations : la période devient un filtre (ce mois-ci, le mois dernier, 3, 6 ou 12 derniers mois, cette année, ou du… au…).',
    'Opérations : « Tout valider » coche en une fois toutes les opérations rangées de la liste, par exemple après une recherche.',
  ] },
  { id: 23, date: '2026-12-23', items: [
    'Aujourd’hui : une page plus claire, rangée en cartes (À rattraper, À faire, Bouger, Compléments, Ma semaine), sur téléphone comme sur ordinateur.',
    'Téléphone : « Maintenant » et « Aujourd’hui » ne font plus qu’un seul onglet.',
    'Aujourd’hui : les défis sont des anneaux ; « + » ajoute une série, toucher l’anneau permet de choisir une autre quantité.',
    'Aujourd’hui : les compléments sont des pastilles à toucher, avec « Tout cocher ».',
    'Reporter un todo depuis l’accueil garde maintenant son heure et son rappel.',
  ] },
  { id: 22, date: '2026-12-23', items: [
    'Aujourd’hui et Maintenant : les repas ne sont plus à cocher ; ils comptent comme pris.',
    'Aujourd’hui et Maintenant : le prochain repas s’affiche en haut, et le toucher ouvre sa fenêtre pour le modifier.',
    'Repas : « Pas pris », dans la fenêtre d’un repas du jour ou passé, note celui que tu as sauté.',
  ] },
  { id: 21, date: '2026-12-23', items: [
    'Semainier : fini les portions. Un repas liste des aliments avec leur quantité et des plats qui gardent leur nom.',
    'Semainier : ouvre un plat pour voir ce qu’il faut cuisiner, le diviser ou le doubler, changer ses ingrédients et dire quelle part est mangée.',
    'Semainier : un même plat peut servir à plusieurs repas ; chaque repas compte le prix de sa part.',
    'Recettes : les ingrédients, la nutrition et le coût sont ceux du plat entier ; le nombre de portions disparaît.',
    'Outlook : le nom des plats et la part mangée remplacent la liste des ingrédients.',
  ] },
  { id: 20, date: '2026-12-23', items: [
    'Notes : ajoute des images et des PDF à une page, par le bouton de l’éditeur, un collage, un glisser-déposer ou une photo du téléphone.',
  ] },
  { id: 19, date: '2026-12-23', items: [
    'Semainier : un onglet « Bilan » rassemble ta semaine (sport, sommeil, repas, tâches), avec le mot de Claude et un champ pour ton ressenti.',
  ] },
  { id: 18, date: '2026-12-23', items: [
    'Budget : rouvre une ligne arrêtée depuis sa page, ou demande-le à Claude.',
    'Budget : une ligne dont l’arrêt est à venir affiche « S’arrête en … » et reste dans l’évolution tant qu’elle compte.',
  ] },
  { id: 17, date: '2026-12-23', items: [
    'Nouveau : les Notes. Des pages en Markdown rangées en arbre, avec étiquettes, favoris, recherche et archives, visibles par toi seul.',
    '« Noter », en haut de chaque page, met une idée ou un lien dans « À trier », même sans réseau. Un lien collé seul prend le titre de sa page.',
    'Tape [[ dans une page pour en lier une autre ; chaque page montre celles qui la citent.',
    'Une page s’enregistre toute seule, et te demande quoi garder si elle a changé sur un autre appareil.',
    'Rattache une note à un projet : elle apparaît sur la page du projet.',
    'Claude peut chercher, lire, écrire et ranger tes notes ; il ne peut pas les supprimer définitivement.',
  ] },
  { id: 16, date: '2026-12-23', items: [
    'Semainier : chaque repas affiche son prix, calculé avec tes prix notés ou estimé par Claude, avec le total du jour et de la semaine.',
    'Aliments : choisis « Mon prix de référence », le produit que tu achètes d’habitude ; il sert à calculer tes repas.',
    'Budget : une enveloppe peut afficher le prix des repas prévus. Coche la case en modifiant ta ligne « Courses ».',
  ] },
  { id: 15, date: '2026-12-23', items: [
    'La cloche annonce les repas et les séances que Claude te propose dans le Semainier, tant que tu n’as pas répondu.',
  ] },
  { id: 14, date: '2026-12-23', items: [
    'Supprime une notification avec la corbeille ou, sur téléphone, en la glissant vers la gauche ; « Annuler » la fait revenir.',
  ] },
  { id: 13, date: '2026-12-23', items: [
    'Budget : coche une opération pour valider son rangement, et retrouve dans « À valider » celles qu’une règle ou Claude a rangées.',
    'Budget : en ouvrant une opération, tu vois la règle qui l’a rangée.',
  ] },
  { id: 12, date: '2026-12-23', items: [
    'Toucher une notification ouvre son message en entier, avec un bouton vers la page concernée.',
  ] },
  { id: 11, date: '2026-12-22', items: [
    'Les compteurs s’accordent au singulier : « 1 complément suivi », « 1 épisode coché ».',
  ] },
  { id: 10, date: '2026-12-22', items: [
    'Sport : demande à Claude de mettre un exercice en favori, ou de te lister tes favoris.',
  ] },
  { id: 9, date: '2026-12-22', items: [
    'Sport : mets un exercice en favori avec l’étoile, et retrouve-le dans l’onglet « Favoris » des exercices.',
  ] },
  { id: 8, date: '2026-12-22', items: [
    'Livres et BD : Claude peut te suggérer des lectures, avec sa raison. Tu les acceptes ou les écartes dans l’onglet « Suggérés ».',
    'Les livres suggérés s’affichent aussi dans « À traiter ».',
  ] },
  { id: 7, date: '2026-12-22', items: [
    'Sur téléphone, l’étincelle de Claude passe dans la barre du haut : elle ne cache plus de boutons.',
    'La cloche affiche le nombre de notifications à voir, et la page ouverte reste visible dans les puces du haut.',
    'Reporter un todo ou sauter une routine a maintenant son bouton au bout de la ligne ; l’appui long marche toujours.',
    'Livres, films, jeux de société et jeux vidéo : même onglet « Tous » à l’arrivée, mêmes filtres et tris, même pastille de note.',
    'Opérations, tickets et prix s’ajoutent aussi avec le « + » du téléphone.',
  ] },
  { id: 6, date: '2026-12-22', items: [
    'Sport : la page « Où j’en suis », avec ton temps de course sans arrêt, tes distances comparées aux Français et ta prochaine sortie longue.',
    'Sport : tes heures par semaine, toutes disciplines, et tes arrêts de course, dont tu peux noter la raison.',
    'Défis de la semaine, dans « Où j’en suis » : des niveaux à gagner un par un, et l’app te propose le suivant quand ta semaine est réussie.',
    'Mal quelque part ? Mets tes défis en pause : ta série, tes jokers et tes niveaux restent.',
  ] },
  { id: 5, date: '2026-12-22', items: [
    'Choisis ce que tu utilises dans Paramètres › Usages : ce que tu coupes disparaît des menus, de la journée et des rappels, sans rien effacer.',
  ] },
  { id: 4, date: '2026-12-22', items: [
    'Tu restes connecté quand LifeOS redémarre, et tes coches faites hors ligne ne se perdent plus.',
    'Les pages du jour et le Semainier se mettent à jour quand le jour change ou quand tu reviens sur l’app.',
    'Les jeux vidéo suggérés par Claude apparaissent dans « À traiter ».',
    'Se déconnecter depuis Paramètres efface aussi les données gardées sur l’appareil.',
  ] },
  { id: 3, date: '2026-12-22', items: [
    'Après une mise à jour, cette fenêtre te dit ce qui a changé. Tu la retrouves dans Paramètres › Compte et appareil.',
  ] },
  { id: 2, date: '2026-12-21', items: [
    'Jeux vidéo, dans Loisirs : la bibliothèque du foyer, avec la note de chacun, les fiches et la note IGDB, et les suggestions de Claude.',
    'Les propositions de Claude sortent de « À traiter » dès que tu les as vues.',
  ] },
  { id: 1, date: '2026-12-20', items: [
    'Semainier : un statut par jour (au bureau, télétravail, en déplacement, congé).',
    'Sport : le WOD d’une séance de CrossFit, avec son score et la comparaison avec la dernière fois.',
    'Sport : la fiche des mouvements CrossFit, leurs acronymes et un glossaire.',
  ] },
]

/** A device that never saw the window gets this many releases. */
export const FIRST_SHOWN = 3
/** A device back after a long time gets the latest ones only; Paramètres keeps the whole list. */
export const MAX_SHOWN = 5

const KEY = 'lifeos.release-notes.seen'

export function unseenReleases(releases: Release[], seen: number | null): Release[] {
  if (seen === null) return releases.slice(0, FIRST_SHOWN)
  return releases.filter(release => release.id > seen).slice(0, MAX_SHOWN)
}

export function readSeenRelease(storage: Pick<Storage, 'getItem'> | undefined = globalThis.localStorage): number | null {
  try {
    const value = Number(storage?.getItem(KEY) ?? '')
    return Number.isInteger(value) && value > 0 ? value : null
  } catch { return null }
}

export function writeSeenRelease(id: number, storage: Pick<Storage, 'setItem'> | undefined = globalThis.localStorage): void {
  try { storage?.setItem(KEY, String(id)) } catch { /* private mode: the window comes back at the next start */ }
}
