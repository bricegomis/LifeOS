# ADR 0013 — Module Sport : séances, objectifs de la semaine et défis du jour

Statut : accepté et livré, 2026-11-13. Cadrage de l'étape 2 de la [roadmap](../../01-roadmap.md).
Applique l'[ADR 0009](0009-modular-monolith-and-planning-core.md) (module Sport,
schéma `sport`) et l'[ADR 0011](0011-conversational-assistant-mcp.md) (outils de
l'assistant). Maquette validée le 2026-11-13 (canevas des maquettes, rangée « Étape 2 — Sport »).
Complété par l'[ADR 0045](0045-sport-standing.md) : page « Où j'en suis », défis à la semaine.

## Contexte

Le module Sport ne contient que des séances types (nom, sport en texte libre, durée,
distance, intensité, calories). Rien ne permet de noter ce qui a été fait, de suivre
une semaine ni de tenir une habitude quotidienne. Besoins exprimés : voir
[semainier-retour-experience.md](../../semainier-retour-experience.md) et la séance
de cadrage du 2026-11-13.

Sports pratiqués : course et marche, vélo et natation, musculation, crossfit, sports
collectifs et autres, et de petites sessions de renforcement quotidiennes (pompes,
tractions, dos, mobilité).

## Décision

Le module couvre trois choses, utilisables sans semainier : les **séances réalisées**,
les **objectifs de la semaine** et les **défis du jour**. Tout porte un profil ; seul
l'utilisateur principal est affiché à cette étape, ouvrir les autres profils ne
demandera pas de migration. Sans profil précisé, l'API et l'assistant utilisent le
profil principal du foyer, son premier profil.

### Séances réalisées

Une séance réalisée porte : profil, date, heures de début et de fin, sport, séance type d'origine
(facultative), durée active, calories, et en option distance, effort, sensation, fréquence cardiaque
moyenne et maximale, notes. Elle porte aussi sa source, `manual` ou `garmin` (ADR 0019).

- **Saisie depuis une séance type** en un geste : ses valeurs sont recopiées puis
  modifiables. La séance garde ses propres valeurs ; modifier la séance type ne
  réécrit pas les séances passées.
- **Calories saisies**, jamais calculées (pas de formule durée × intensité × poids).
  Une valeur inconnue reste inconnue, et le total de la semaine est alors marqué
  incomplet, comme la nutrition.
- **Effort et sensation** : effort perçu de 1 (très facile) à 10 (maximal) et sensation en cinq
  niveaux, comme sur la montre ; une séance a aussi une heure de début et de fin
  ([ADR 0019](0019-garmin-import.md)). Le commentaire va dans les notes.
- **Musculation et crossfit** : notes libres, puis, depuis l'[ADR 0036](0036-sport-in-planner.md), des **photos** (le tableau
  du WOD), des **charges et résultats** facultatifs (toujours un exercice de la bibliothèque, ADR 0014 ; s'il manque,
  Claude le crée ; kg, séries × reps) et une fiche **« Suites de la séance »** (zones, intensité maximale 1 à 10, nombre
  de jours de gêne, « m'a empêché de m'entraîner », note), une seule par séance, sans journal quotidien. Pas de format
  AMRAP / EMOM.
- **Sport : liste fixe** de codes stables, libellés français à l'écran, comme les
  familles d'aliments (ADR 0012) : `running` (Course), `walking` (Marche), `hiking`
  (Randonnée), `cycling` (Vélo), `swimming` (Natation), `strength` (Musculation),
  `crossfit`, `bodyweight` (Renforcement), `mobility` (Mobilité), `team_sport` (Sport
  collectif), `racket` (Sport de raquette), `other` (Autre). Seuls les cinq premiers
  acceptent une distance. Une liste fixe est nécessaire pour
  les objectifs par sport et pour le futur semainier.
- **Heures obligatoires** depuis l'ADR 0019. Les jours sont ceux de l'Europe/Paris ; la
  semaine va du lundi au dimanche.

### Objectifs de la semaine

Il n'y a pas de séances attendues datées : un objectif fixe ce qui doit être fait dans
la semaine, et seules les séances enregistrées comptent. La confirmation explicite
demandée plus tôt est donc respectée sans étape de confirmation.

Un objectif appartient à un profil et prend une des quatre formes :

| Forme | Exemple | Ce qui compte |
| --- | --- | --- |
| Par séance type | « Footing 45 min » ×2 | les séances créées depuis cette séance type |
| Par sport | course ×2 | les séances de ce sport |
| Global en séances | 4 séances | toutes les séances |
| Global en volume | 1 500 kcal, 20 km ou 3 h | la somme des calories, distances ou durées |

- **Volume par sport** (ADR 0036) : un objectif en volume peut porter sur un sport (« running 30 km »), avec une
  **progression en % par semaine** et une semaine de départ ; l'objectif de chaque semaine suivante est calculé à la
  lecture (30 → 31,5 → 33,1 → 34,7 km). Sans semaine allégée automatique. Seul le sport choisi compte (le running,
  pas la marche ni le vélo). Les routines ne comptent dans aucun objectif.
- Des **consignes pour Claude** (texte libre, sans chiffres) se saisissent dans la même page Sport.
- L'avancement (« 1 / 2 ») se calcule à la lecture, jamais stocké.
- **Un objectif modifié vaut à partir de la semaine en cours** ; les semaines passées
  restent jugées avec l'objectif d'alors (période de validité sur l'objectif).
- Un objectif peut être arrêté ; il disparaît des semaines suivantes.

### Défis du jour

Un défi est une habitude quotidienne chiffrée : « 100 pompes », « 20 min de
mobilité ». Il porte un profil, un nom, une unité (`reps` ou `minutes`), une cible
par jour et un nombre de jokers par semaine (0 à 2).

- **Saisie par séries cumulées** : chaque ajout (+20, +15…) est une entrée datée et
  horodatée, supprimable ; le total du jour est leur somme. Ajout depuis l'écran
  (boutons rapides et valeur libre) ou en le disant à l'assistant.
- **Pas de calories** sur les défis ; ils ne comptent pas dans le bilan calorique.
- Le défi n'est pas une séance : 100 pompes en dix fois ne créent pas dix séances.
- Une cible modifiée vaut à partir du jour même, comme les objectifs.

Gamification, toute calculée à la lecture :

- **Série** : nombre de jours d'affilée où la cible est atteinte, avec le record.
  Un jour manqué est couvert par un joker s'il en reste dans sa semaine : la série
  continue sans compter ce jour. Sinon la série repart à zéro. Le jour en cours ne casse jamais la série avant minuit.
- **Calendrier** : une case par jour, colorée selon le pourcentage de la cible
  atteint (0, moins de 50 %, moins de 100 %, atteint, joker).
- **Totaux et paliers** : cumul depuis le début et sur l'année (« 12 400 pompes en
  2026 ») ; paliers fixes célébrés à l'écran (1 000, 5 000, 10 000, 25 000, 50 000,
  100 000 pour les répétitions ; 10 h, 50 h, 100 h, 250 h, 500 h pour les minutes).

### Écrans

- **Accueil Sport (aujourd'hui + semaine)** : les défis du jour avec leur compteur,
  des boutons d'ajout rapide et la série en cours ; les objectifs de la semaine
  (fait / prévu) ; les calories de la semaine ; les dernières séances ; un bouton
  « Ajouter une séance ». Conçu pour le téléphone d'abord.
- **Ajouter / modifier une séance** : choix d'une séance type ou d'un sport, puis
  les champs ci-dessus.
- **Historique** : séances groupées par semaine, bilan en tête de chaque semaine.
- **Progression** : calories, nombre de séances, distance et durée sur une période
  au choix — 7 ou 30 jours (par jour), 8 semaines (par semaine, avec l'atteinte des
  objectifs), 6 ou 12 mois (par mois) —, pour toutes les disciplines ou une seule
  (les objectifs, qui comptent tous les sports, sont alors masqués) ; une barre
  touchée affiche son détail ; par défi, calendrier, série, record, totaux et
  paliers.
- **Réglages du sport** : séances types (créées et modifiées sur ordinateur),
  objectifs, défis.

Sur téléphone, le Sport garde un seul onglet et ses quatre pages ont des sous-onglets ;
sur ordinateur, le bloc Sport du menu les liste.

### Assistant

Le module livre ses outils MCP (lecture et écriture), qui appellent les mêmes cas
d'usage que l'écran : séances types, séances réalisées (ajouter, modifier,
supprimer, lister), objectifs, défis, ajout d'une série à un défi (« j'ai fait 30
pompes »), et un bilan de la semaine ou d'un défi.

### Contrat publié

Pour le futur semainier (ADR 0009) : séances réalisées par jour et par profil
(sport, durée, calories), objectifs de la semaine et leur avancement, état des défis
du jour.

## Hors périmètre

- **Import Garmin** : cadré par l'[ADR 0019](0019-garmin-import.md) (heures de début
  et de fin, effort et sensation à la place du ressenti, synchro depuis Garmin Connect).
- Plans d'entraînement sur plusieurs semaines, séances attendues à date fixe.
- Détail structuré de la musculation et du crossfit.
- Notifications et rappels (étape 6).
- Toute dépense calorique calculée.

## Conséquences

- Nouvelles tables dans le schéma `sport` : séances réalisées, objectifs, défis et
  entrées de défi, toutes filtrées par foyer, avec des références composites vers
  le foyer et le profil.
- La séance type passe à la liste fixe de sports. Les séances types existantes ne
  peuvent pas être rattachées par leur nom : la migration `SportModule` les supprime
  (accord de l'utilisateur, 2026-11-13).
- L'intensité de la séance type est retirée, car le ressenti de la séance réalisée
  la remplace.
- Ajouter un sport demande une migration et la mise à jour des listes du domaine, du
  frontend et de l'aide de l'assistant.
