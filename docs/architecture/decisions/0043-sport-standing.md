# ADR 0043 — « Où j'en suis » : paliers de sport sans se blesser, défis à la semaine

Statut : accepté, 2026-12-22. Cadrage mené avec l'utilisateur et maquette validée le même jour (canevas « LifeOS — Maquettes »,
planches « Où j'en suis » ordinateur et téléphone). Livré le 2026-12-22 en deux lots : la page Course et Tous les sports, puis les
défis à la semaine. Complète l'[ADR 0013](0013-sport-module.md) (séances, défis) et
l'[ADR 0019](0019-garmin-import.md) (séances et VO2max de la montre).

## Contexte

L'utilisateur veut voir où il en est pour rester motivé, avec des paliers, son passé et une idée de la suite. Son but est de
continuer à faire du sport **sans se blesser**, pas d'aller vite ni de viser un marathon. Les défis à atteindre sur la semaine le
motivent ; une série de jours qui retombe à zéro après un arrêt le décourage. Les comparaisons doivent être françaises et venir
de publications solides.

## Décision

### Ce que la page récompense

- **La régularité d'abord.** Le chiffre principal est le temps couru **sans arrêt**. Un arrêt, c'est **14 jours ou plus** entre
  deux courses (constante `RunningStanding.StopDays`, choisie par l'utilisateur, peut-être abaissée plus tard). Paliers : 4, 8, 12
  et 26 semaines, 1 an. Un palier gagné reste gagné.
- **Pas de points, de niveaux généraux ni de badges**, pas de classement entre profils.
- **Rien n'est stocké de calculé** : tout se lit des séances, donc une séance corrigée ou importée en retard corrige la page.

### Lot 1 : page « Où j'en suis » (`/sports/standing`)

Onglet **Course** :

- temps sans arrêt, prochain palier et sa date, premier palier jamais atteint, record ;
- **prochaine sortie longue** : au plus 10 % de plus que la plus longue des 30 derniers jours, arrondi au dixième inférieur. C'est
  un repère tiré d'une étude de cohorte, dit comme tel, jamais une garantie ;
- **distances** (5, 10, 15 km, semi, marathon) : nombre de sorties, première date, part des Français qui l'ont fait. Un semi et un
  marathon comptent dès 21 et 42 km, une trace GPS étant souvent un peu courte ;
- **vers le semi** : dates si la plus longue sortie gagne 10 % chaque semaine, toutes les 2 ou 3 semaines (calcul de l'écran) ;
- **kilomètres par semaine** sur deux ans (un an sur téléphone) et **liste des arrêts**, chacun avec la sortie inhabituelle (plus
  de 10 % au-dessus de la plus longue des 30 jours d'avant) qui l'a précédé de moins de 21 jours, présentée comme un indice, et une
  **raison** facultative : blessure, maladie, vacances, autre. Un code, pas de texte. C'est la seule donnée écrite
  (`sports.running_stop_reasons`, par profil et jour de la dernière course) ;
- **VO2max** située dans sa tranche d'âge et son sexe (profil du foyer, ADR 0033), par pas de 5 % ; sans ces deux données, la page
  invite à les remplir.

Onglet **Tous les sports** : durée par semaine sur 26 semaines entières, moyenne des 12 dernières, semaines de l'année à 2 h 30 ou
plus, avec ou sans la marche ; heures et kilomètres de l'année par discipline. La semaine en cours n'est pas comptée.

- **API** (ADR 0031) : `GET /api/sport/standing`, `PUT` et `DELETE /api/sport/standing/stops/{lastRunOn}`.
- **Outils de Claude** : `get_sport_standing`, `set_running_stop_reason` (raison donnée par l'utilisateur, jamais devinée).

### Chiffres de référence

`Api/Sports/Catalog/standing.json`, livré avec l'API, modifié par une PR, jamais téléchargé par l'API. Un chiffre sans source
solide n'y entre pas : la page dit « Pas de chiffre fiable » (15 km).

| Chiffre | Source | Limite |
| --- | --- | --- |
| Part des Français ayant couru 5 km, 10 km, un semi, un marathon ; coureurs hebdomadaires | Odoxa, avril 2026, 1 005 personnes | Déclaré, environ 3 points de marge |
| Repère des 10 % sur la sortie longue | British Journal of Sports Medicine, 2025, 5 205 coureurs | Association, pas une cause |
| 150 minutes par semaine | OMS | Activité modérée |
| 73 % des hommes et 59 % des femmes aux recommandations | Santé publique France, Baromètre 2021 | Toute activité physique, déclaré |
| VO2max par sexe et âge | Registre FRIEND, 2022 | Tests sur tapis aux États-Unis ; valeurs reprises du programme public FRIENDanalysis, pas de l'article |

Les parts mondiales entendues dans un podcast ne sont pas reprises, faute de source.

### Lot 2 : onglet « Défis de la semaine »

Posé sur les défis du jour existants et leurs séries, sans double saisie :

- un défi peut avoir jusqu'à 12 **niveaux**, des totaux par semaine (lundi à dimanche). Le niveau en cours fixe aussi la cible du
  jour : un septième de la semaine, arrondi au-dessus ;
- une semaine qui atteint le total est réussie, et l'appli **propose** le niveau suivant. L'utilisateur accepte, ou reste : la
  proposition revient alors après une autre semaine réussie. Un niveau accepté vaut dès cette semaine, ou lundi prochain si la
  semaine est déjà réussie. On peut descendre d'un niveau à tout moment ;
- une semaine manquée ne remet rien à zéro, et un niveau gagné reste gagné ;
- une **pause** (« Mal quelque part ? ») concerne tous les défis du profil, pas les routines, qui peuvent être celles du kiné :
  aucun jour manqué, aucun joker utilisé, aucun rappel « Série en jeu », rien sur l'accueil. Elle dure jusqu'à « Reprendre » ;
- avec des niveaux, l'accueil et la page Sport montrent le total de la semaine plutôt que la série de jours.

Données : les niveaux et la dernière semaine où l'utilisateur a choisi de rester (`sports.daily_challenges`), le niveau demandé à
partir de chaque lundi (`sports.daily_challenge_weekly_targets`) et les pauses (`sports.challenge_pauses`, une seule ouverte par
profil). Semaines réussies, niveaux gagnés et proposition se calculent à la lecture (`ChallengeWeek`).

API : `PUT /api/sport/challenges/{id}/levels`, `PUT …/level`, `POST …/keep-level`, `PUT` et `DELETE /api/sport/challenge-pause`.
Outils de Claude : `set_challenge_levels`, `change_challenge_level`, `pause_daily_challenges`, `resume_daily_challenges`.

## Conséquences

- La page demande des séances datées avec distance ; sans Garmin, la saisie manuelle suffit.
- Les autres disciplines pourront avoir leurs paliers plus tard ; le sommeil reste dans Santé.
- Les chiffres vieillissent : les revoir quand une nouvelle édition paraît (Odoxa, Baromètre).
- Une raison d'arrêt est une donnée de Sport, visible du foyer ; le détail d'une douleur reste dans Santé.
