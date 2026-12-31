# ADR 0036 — Sport dans le semainier : séances prévues validées par Garmin, routines placées par Claude

Statut : accepté, 2026-12-13 ; lot 0 (Sport), lot 1 (API du Planning et outils de Claude), lot 2 (page Semainier) et lot 3 (accueil, notifications) livrés le 2026-12-13. Cadrage mené avec l'utilisateur le 2026-12-13, maquette validée le même jour. Étend l'[ADR 0035](0035-meal-planner.md) (le semainier, lot « sport »), applique
l'[ADR 0009](0009-modular-monolith-and-planning-core.md) (Planning, propositions, agent externe) et s'appuie sur les
[ADR 0013](0013-sport-module.md) (séances, objectifs de la semaine), [ADR 0014](0014-sport-daily-routines.md) et
[ADR 0015](0015-sport-pages-and-routine-sessions.md) (routines, passages), [ADR 0019](0019-garmin-import.md) (séances Garmin),
[ADR 0028](0028-exercises-by-muscle.md) (muscles des exercices) et [ADR 0034](0034-notifications.md) (rappels).
Modifié par l'[ADR 0050](0050-tasks-and-events-in-planner.md) : « + Séance » devient « Ajouter » (tâche, séance ou repas), et deux blocs qui se chevauchent, quels qu'ils soient, portent ⚠.

## Contexte

L'utilisateur a mis en place des routines sportives qu'il n'arrive pas à toutes tenir. Il veut **planifier ses séances
dans le semainier** à côté des repas, sans ressaisir ce que sa montre enregistre déjà, et que **Claude place les
routines là où elles sont cohérentes** (pas de routine des jambes la veille ou le jour d'un footing, par exemple).

## Décision

### Séance prévue

Le Planning porte un nouveau bloc du semainier, la **séance prévue**, pour le profil principal. Elle a :

- une **date**, une **heure de début** et une **durée approximative** (mêmes bornes que les repas : 6 h à 21 h, pas de
  15 minutes, 15 minutes au moins) ;
- un **sport** de la liste fixe (ADR 0013) ;
- un **contenu facultatif**, un seul au choix :
  - une **séance type** (ADR 0013) : le sport et la durée en sont recopiés, puis modifiables ;
  - une **routine** de l'appli (ADR 0014), avec ses exercices. Une séance prévue d'une routine a le sport « renforcement »
    ou celui que la routine porte, et se fait en passage de routine ;
  - rien : « Running 45 min » suffit ;
- une **distance prévue** facultative pour les sports à distance (le running surtout) ;
- une **note** facultative, et un **« Me prévenir »** (aucun, à l'heure, 15 min, 1 h avant) comme sur les todos
  (ADR 0034). Cela lève la mention « les séances de sport datées attendent le semainier » de l'ADR 0034.

Plusieurs séances prévues le même jour sont permises (pas d'unicité par moment comme les repas). Une séance prévue est
un lien faible : modifier la séance type ou la routine ne la réécrit pas, elle en garde les valeurs recopiées.

### Validation par Garmin, puis à la main

Une séance prévue a un état : **prévue**, **faite**, **pas faite**, **à valider**.

1. **Garmin d'abord.** Quand une séance réalisée arrive de Garmin (ADR 0019) à la date d'une séance prévue encore
   « prévue », elle peut la **valider automatiquement** (règles ci-dessous). La séance Garmin **prend le dessus** : si
   la prévue était un footing et que le HIIT/crossfit est fait, la séance prévue devient « faite » et affiche la
   séance réellement faite. Les valeurs de la prévue (sport, durée) ne servent plus que d'historique de ce qui était
   prévu.
2. **Appariement** (calculé par le Planning, une séance Garmin valide au plus une prévue). Les sports sont rangés en
   trois familles :
   - **grosses séances** : running, HIIT/crossfit et les autres sports d'effort (musculation, natation, etc.). Une
     grosse séance Garmin valide une grosse séance prévue **de n'importe quel sport** (le footing prévu est remplacé par
     le HIIT fait) ;
   - **vélo** (en particulier les trajets du matin et du soir les jours de travail) : une séance de vélo prévue est
     validée **seulement par une séance de vélo** ; une séance de vélo ne valide jamais une grosse séance prévue
     (le HIIT prévu le soir en rentrant n'est pas remplacé par le trajet à vélo) ;
   - **marche** : elle **ne valide rien** et n'est pas appariée, c'est un « en plus » (comme dans les objectifs globaux,
     ADR 0013). Seules les grosses séances et le vélo se planifient.
   - Même jour, une prévue pour une Garmin ; si plusieurs de chaque, la plus proche par heure de début d'abord, à égalité
     le même sport d'abord. Deux trajets à vélo le même jour (matin et soir) s'apparient chacun à sa séance prévue par
     l'heure ;
   - une séance Garmin supprimée ou modifiée (Garmin écrase) refait l'appariement.
3. **Sinon, à la main.** Quand le jour de la séance prévue est passé sans séance Garmin qui l'apparie, elle devient
   **« à valider »** : l'utilisateur la marque **faite** (une séance réalisée est créée avec ses valeurs prévues, qu'il
   peut corriger) ou **pas faite** (avec une raison facultative, que Claude lit). « À valider » apparaît dans
   « À traiter » (ADR 0034) et sur l'accueil.
4. Une séance Garmin qui arrive **après** une validation manuelle suit la fusion de l'ADR 0019 (même sport qui se
   chevauche) ; sinon les deux séances restent et l'utilisateur supprime la sienne.
5. **Routines** : une séance prévue d'une routine est **validée par le passage** de cette routine fait ce jour-là
   (ADR 0015). Sans passage, elle suit le point 3 (faite ou pas faite à la main).

Les **objectifs de la semaine** (ADR 0013) ne comptent que les séances **réalisées**. Le semainier montre à côté
l'avancement « fait / prévu » de chaque objectif, calculé à la lecture.

### Routines dans le semainier

- Une **routine** se place dans le semainier comme une séance prévue (date, heure, durée approximative). La routine garde
  ses jours et son moment facultatif ; sans semainier rempli, la page Aujourd'hui se comporte comme avant. Une routine
  placée à une heure s'affiche dans le moment de cette heure.
- **Toutes les routines ne sont pas à placer.** Claude choisit ce qui est réaliste : il lit l'**historique prévu / fait**
  (séances « pas faites » et leurs raisons) et ne surcharge pas la semaine. Une routine non placée n'est pas une erreur.
- **Cohérence musculaire** : Claude lit les muscles des exercices de chaque routine (ADR 0028) et les séances prévues ou
  réalisées autour (Garmin compris) pour éviter de charger deux fois les mêmes zones : pas de routine des jambes la
  veille, le jour ou le lendemain d'un footing ou d'une séance de jambes, par exemple. L'appli **ne vérifie pas** cette
  cohérence en V1 (comme les règles de repas) : Claude l'applique et l'explique.
- **Consignes pour Claude** : un texte libre saisi dans Sport (§ Objectifs et consignes), modifiable dans l'appli et par
  Claude (« jambes jamais à moins de 48 h d'un footing », « un jour de repos le dimanche »), lu avant de proposer.
- Claude lit aussi, pour proposer, les **objectifs de la semaine**, le **sommeil et la récupération** de Garmin
  (seule partie de la santé qu'il peut lire, ADR 0019), les séances réalisées récentes et **Google Agenda** (lu par
  Claude lui-même, jamais par l'API).

### Objectifs et consignes (dans Sport, pas dans le semainier)

Saisis dans Sport (page « Objectifs et consignes »), étendant les objectifs de l'[ADR 0013](0013-sport-module.md) :
nombre de sorties par sport (3 running, 2 crossfit), **volume par sport avec progression en % par semaine**
(30 km, +5 % → 31,5 → 33,1 → 34,7), et des **consignes pour Claude** en texte libre (« jambes jamais à moins de 48 h d'un footing »).
Les objectifs sont ce qui est compté, les consignes ce qui ne l'est pas. Le semainier n'affiche que l'avancement fait /
prévu / proposé. Claude lit objectifs, consignes, séances faites, récupération Garmin (sommeil, VFC, Body Battery),
calcule le reste de la semaine et ajuste, allonge, raccourcit ou ajoute des sorties pour éviter le surentraînement.
**Pas de semaine allégée** automatique : Claude tient compte de la récupération s'il la détecte. Seul le running compte
dans le volume ; un compteur de vélo (3 jours de bureau, 20 km par jour) viendra plus tard. Les routines ne comptent
dans aucun objectif (l'utilisateur peut en créer un « Renforcement »).

### Notes, photos, charges et suites d'une séance faite

Une séance réalisée (Sport) peut recevoir : des **notes**, des **photos** (le tableau du WOD), des **charges et
résultats** facultatifs et une fiche **« Suites de la séance »** (voir ADR 0013). Les charges pointent toujours un
exercice de la bibliothèque ; s'il manque, Claude le crée (`create_exercise`) et la bibliothèque est donc toujours
complète. La progression se lit avec « dernière fois » et l'écart. La fiche Suites sert à Claude pour espacer les
séances et placer le prochain WOD du même type ; ses jours de gêne s'affichent en rose dans le semainier. Les photos
vont dans le volume existant `lifeos_sport_images` : **aucun changement de compose**.

### Propositions

Même mécanique que les repas (ADR 0035 § Propositions de Claude) : Claude propose les séances prévues d'une plage de
jours avec une **explication**, l'utilisateur **accepte, modifie puis accepte, refuse (avec une raison) ou laisse pour
plus tard**, séance par séance, « Tout accepter » et « Tout refuser » s'appliquant aux séances encore en attente. Une
proposition peut contenir repas et séances ; les décisions restent distinctes. Un bloc proposé dont le jour est passé
expire. Le planning se change seulement par action directe de l'utilisateur ou proposition acceptée.

### Conflits avec les repas

L'application **avertit** (sans empêcher) quand une séance prévue **chevauche** un repas planifié. Le semainier montre
l'avertissement sur les deux blocs. L'usage voulu : **le repas se déplace juste après la séance, jamais avant**. L'appli
ne déplace rien toute seule et n'a pas de bouton « décaler le repas » : l'utilisateur déplace le repas à la main, ou Claude propose le repas déplacé (proposition
de repas, ADR 0035). Le signal est calculé à la lecture dans le Planning.

### Écrans

À fixer par la maquette, à valider avant le code :

- **Ordinateur** : les séances prévues sont des blocs du même calendrier que les repas (couleur propre), glissables et
  redimensionnables, avec l'état (prévue, faite, à valider, pas faite), le sport réellement fait quand Garmin a pris
  le dessus, et l'avertissement de chevauchement. Une popup de séance : jour, début, durée, sport, contenu (séance type
  ou routine), note, « Me prévenir ». Une séance « à valider » offre « Faite » et « Pas faite ». Le bandeau de
  proposition porte repas et séances.
- **Création** : cliquer un horaire vide du calendrier (survol : séance fantôme de 15 min ; clic-tiré : heure et durée), ou « + » sur téléphone.
- **Téléphone** : même jour au quart d'heure, appui long pour glisser (ADR 0035).
- **Accueil** : les séances du jour dans « Bouger », celles à valider dans « À rattraper » ([ADR 0021](0021-today-home.md)), hors ligne comme les repas.
- **Objectifs et consignes** : une page de Sport, avancement affiché dans le semainier.

### Assistant (outils MCP)

Lire les séances prévues d'une plage (avec état et séance Garmin liée) ; créer, modifier, supprimer une séance prévue à la
demande de l'utilisateur ; créer une proposition de séances ; lire et écrire les consignes et objectifs du sport ; marquer une séance
« faite » ou « pas faite » à la demande. Les descriptions d'outils disent de lire règles, objectifs, historique prévu /
fait, sommeil et récupération, Google Agenda et muscles des routines avant de proposer. Les routes (`/api/planning/...`,
ADR 0031) et noms d'outils sont fixés à l'implémentation.

### Organisation du code

Le Planning (schéma `planning`) porte les séances prévues, leur état, les propositions. Les objectifs et consignes vivent dans le Sport, que Planning lit par son contrat publié. Il lit
les séances réalisées, séances types, routines, passages et muscles par le **contrat publié** du Sport, jamais ses
tables ; le Sport ne connaît pas le Planning. L'appariement avec Garmin est un calcul du Planning à la lecture et à
l'arrivée d'une séance (événement ou relecture), sans écrire dans le Sport sauf la séance créée par « faite ». Pas de
nouveau stockage de fichiers.

### Livraison

0. Sport : photos, notes, charges, suites, objectifs en volume avec progression, page « Objectifs et consignes » (livré le
   2026-12-13). La distance prévue appartient à la séance prévue, au lot 1.
1. API Planning : séances prévues, appariement, états, conflits, propositions, outils de Claude (livré le 2026-12-13).
   Fixé à l'implémentation : routes `/api/planning/sessions` (`/{id}/move`, `/accept`, `/refuse`, `/done`, `/not-done`,
   `DELETE /{id}/outcome`) et `/api/planning/sport-weeks/{jour}` (objectifs fait / prévu / proposé, séances faites en plus,
   jours de gêne) ; une séance saisie à la main dans Sport valide comme une séance Garmin ; seule la marche est de la famille
   « marche » (la randonnée est une grosse séance) ; une séance prévue d'une routine n'est jamais appariée à une séance
   faite ; « Faite » ne crée rien pour une routine ni quand une séance faite la valide déjà ; une nouvelle proposition fait
   expirer les séances encore en attente des mêmes jours.
2. Page Semainier : blocs, popup, bandeau, avertissements, « À valider », barre du téléphone (livré le 2026-12-13).
   Amendé le 2026-12-17 : les séances faites qui ne valident aucune séance prévue (`extraSessions` de
   `/api/planning/sport-weeks/{jour}`) s'affichent aussi, en lecture seule, comme blocs « En plus » (pointillés, sans
   état ni « Faite / Pas faite ») à leur heure réelle de Paris, bornée à la grille 6:00-21:00 ; une séance qui passe minuit
   reste sur son jour de début (heures réelles dans le libellé, « +1 j »). Un clic ouvre `sports/session/:id`. Elles
   n'entrent ni dans les objectifs prévus, ni dans les états, ni dans les rappels.
   Fixé à l'implémentation : les blocs qui se chevauchent (repas et séances) se partagent la colonne côte à côte ; une
   séance faite se place à l'heure réelle de la séance faite ; seules les séances prévues, proposées ou à valider se
   glissent ; « Faite » et « Pas faite » sont dans la popup (« Finalement faite » ou « Remettre à valider » ensuite,
   « Annuler « Faite » » pour une séance marquée faite à la main, qui efface aussi, après confirmation, la séance réalisée que
   « Faite » avait créée, comme sur l'accueil) ; une séance faite ouvre la page de la séance faite ;
   les jours de gêne sont teintés et notés dans l'en-tête (zones et intensité) ; le bandeau compte repas et séances et
   « Voir la semaine » mène à une proposition hors des jours affichés ; « + Séance » propose aujourd'hui à 18 h 30
   pendant 45 min.
3. Accueil, notifications « Me prévenir » et « À traiter » (livré le 2026-12-13). Fixé à l'implémentation :
   l'accueil demande pour chaque séance des 28 derniers jours restée à valider si elle est faite (Non, Oui) ; les séances prévues
   du jour sont dans la carte « Bouger », par heure de début, avec « Faite »,
   repliées dans « Fait aujourd'hui » une fois faites (Garmin, passage ou à la main ; décocher annule seulement « Faite » à la
   main, et efface la séance réalisée qu'il avait créée) ;
   « Faite » et « Pas faite » attendent le réseau hors ligne comme les repas ; « Me prévenir » suit l'interrupteur des tâches à
   l'heure et ouvre le semainier ; « N séances à valider » rejoint le groupe Garmin de « À traiter » et ouvre l'accueil. Les
   Rappels lisent les séances par le contrat publié `PlanningReadContract`.

### Rythme de la synchro Garmin

Pour que les séances arrivent à des heures utiles au semainier, le service `garmin-sync` passe de 7 h, 13 h, 19 h et
23 h à **9 h, 14 h et 19 h** (Europe/Paris). Le bouton « Synchroniser maintenant » reste, pour déclencher une synchro à la
main. Modifie l'ADR 0019 (§ Rythme) ; livré avec cette ADR (variable `GARMIN_SYNC_HOURS`, défaut du code et de la pile).

## Hors V1

- Calendrier de l'utilisateur (Outlook ou Google) rempli depuis le semainier : [ADR 0037](0037-planner-calendar-feed.md),
  un calendrier abonné publié par l'API, qui n'appelle aucun calendrier.
- Règles de cohérence structurées et vérifiées par l'appli, charge d'entraînement calculée, planification des autres
  profils du foyer (seul le profil principal est affiché en Sport).
- Séances prévues récurrentes automatiques : Claude les repropose chaque semaine.

## Questions ouvertes

- Aucune bloquante. Une séance prévue d'une routine affiche le sport « renforcement » (maquette).

## Conséquences

- L'ADR 0035 et l'ADR 0034 renvoient à celle-ci pour le sport. `docs/01-roadmap.md` décrit ce lot ; `docs/PROJECT.md`,
  `docs/02-core-model.md`, `CLAUDE.md` et `AGENTS.md` le décriront à la livraison.
- Garmin devient la source de vérité du fait ; l'utilisateur ne valide à la main que ce que la montre n'a pas vu.
