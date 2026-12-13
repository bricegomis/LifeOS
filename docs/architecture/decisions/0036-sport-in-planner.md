# ADR 0036 — Sport dans le semainier : séances prévues validées par Garmin, routines placées par Claude

Statut : proposé, 2026-12-13. Cadrage mené avec l'utilisateur le 2026-12-13. Maquette à faire et à valider avant tout
code (roadmap, règles communes). Étend l'[ADR 0035](0035-meal-planner.md) (le semainier, lot « sport »), applique
l'[ADR 0009](0009-modular-monolith-and-planning-core.md) (Planning, propositions, agent externe) et s'appuie sur les
[ADR 0013](0013-sport-module.md) (séances, objectifs de la semaine), [ADR 0014](0014-sport-daily-routines.md) et
[ADR 0015](0015-sport-pages-and-routine-sessions.md) (routines, passages), [ADR 0019](0019-garmin-import.md) (séances Garmin),
[ADR 0028](0028-exercises-by-muscle.md) (muscles des exercices) et [ADR 0034](0034-notifications.md) (rappels).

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
- **Règles du sport** : un second texte libre dans le Planning, modifiable dans l'appli et par Claude, comme les règles
  du semainier des repas (« jambes jamais à moins de 48 h d'un footing », « gainage le matin », « un jour de repos le
  dimanche »). Claude le lit avant de proposer.
- Claude lit aussi, pour proposer, les **objectifs de la semaine**, le **sommeil et la récupération** de Garmin
  (seule partie de la santé qu'il peut lire, ADR 0019), les séances réalisées récentes et **Google Agenda** (lu par
  Claude lui-même, jamais par l'API).

### Propositions

Même mécanique que les repas (ADR 0035 § Propositions de Claude) : Claude propose les séances prévues d'une plage de
jours avec une **explication**, l'utilisateur **accepte, modifie puis accepte, refuse (avec une raison) ou laisse pour
plus tard**, séance par séance, « Tout accepter » et « Tout refuser » s'appliquant aux séances encore en attente. Une
proposition peut contenir repas et séances ; les décisions restent distinctes. Un bloc proposé dont le jour est passé
expire. Le planning se change seulement par action directe de l'utilisateur ou proposition acceptée.

### Conflits avec les repas

L'application **avertit** (sans empêcher) quand une séance prévue **chevauche** un repas planifié. Le semainier montre
l'avertissement sur les deux blocs. L'usage voulu : **le repas se déplace juste après la séance, jamais avant**. L'appli
ne déplace rien toute seule ; l'utilisateur déplace le repas à la main, ou Claude propose le repas déplacé (proposition
de repas, ADR 0035). Le signal est calculé à la lecture dans le Planning.

### Écrans

À fixer par la maquette, à valider avant le code :

- **Ordinateur** : les séances prévues sont des blocs du même calendrier que les repas (couleur propre), glissables et
  redimensionnables, avec l'état (prévue, faite, à valider, pas faite), le sport réellement fait quand Garmin a pris
  le dessus, et l'avertissement de chevauchement. Une popup de séance : jour, début, durée, sport, contenu (séance type
  ou routine), note, « Me prévenir ». Une séance « à valider » offre « Faite » et « Pas faite ». Le bandeau de
  proposition porte repas et séances.
- **Téléphone** : même jour au quart d'heure, appui long pour glisser (ADR 0035).
- **Accueil, « Maintenant »** : les séances du jour dans leur moment, « à valider » en tête, hors ligne comme les repas.
- **Règles du sport** : une popup à côté des règles des repas.

### Assistant (outils MCP)

Lire les séances prévues d'une plage (avec état et séance Garmin liée) ; créer, modifier, supprimer une séance prévue à la
demande de l'utilisateur ; créer une proposition de séances ; lire et écrire les règles du sport ; marquer une séance
« faite » ou « pas faite » à la demande. Les descriptions d'outils disent de lire règles, objectifs, historique prévu /
fait, sommeil et récupération, Google Agenda et muscles des routines avant de proposer. Les routes (`/api/planning/...`,
ADR 0031) et noms d'outils sont fixés à l'implémentation.

### Organisation du code

Le Planning (schéma `planning`) porte les séances prévues, leur état, les propositions et les règles du sport. Il lit
les séances réalisées, séances types, routines, passages et muscles par le **contrat publié** du Sport, jamais ses
tables ; le Sport ne connaît pas le Planning. L'appariement avec Garmin est un calcul du Planning à la lecture et à
l'arrivée d'une séance (événement ou relecture), sans écrire dans le Sport sauf la séance créée par « faite ». Pas de
nouveau stockage de fichiers.

### Livraison (à confirmer)

1. API Planning : séances prévues, appariement, états, conflits, règles du sport, propositions, outils de Claude.
2. Page Semainier : blocs, popup, bandeau, avertissements, « À valider », barre du téléphone.
3. Accueil, « Maintenant », notifications « Me prévenir » et « À traiter ».

### Rythme de la synchro Garmin

Pour que les séances arrivent à des heures utiles au semainier, le service `garmin-sync` passe de 7 h, 13 h, 19 h et
23 h à **9 h, 14 h et 19 h** (Europe/Paris). Le bouton « Synchroniser maintenant » reste, pour déclencher une synchro à la
main. Modifie l'ADR 0019 (§ Rythme) ; livré avec cette ADR (variable `GARMIN_SYNC_HOURS`, défaut du code et de la pile).

## Hors V1

- Calendrier de l'utilisateur (Outlook ou Google) rempli depuis le semainier : **ADR suivante**. Claude lira le semainier
  par les outils MCP et écrira dans le calendrier lui-même ; l'API n'appellera aucun calendrier.
- Règles de cohérence structurées et vérifiées par l'appli, charge d'entraînement calculée, planification des autres
  profils du foyer (seul le profil principal est affiché en Sport).
- Séances prévues récurrentes automatiques : Claude les repropose chaque semaine.

## Questions ouvertes

- Aucune bloquante ; le sport affiché pour une séance prévue d'une routine (« renforcement » ou un sport de la routine)
  se règle à la maquette.

## Conséquences

- L'ADR 0035 et l'ADR 0034 renvoient à celle-ci pour le sport. `docs/01-roadmap.md` décrit ce lot ; `docs/PROJECT.md`,
  `docs/02-core-model.md`, `CLAUDE.md` et `AGENTS.md` le décriront à la livraison.
- Garmin devient la source de vérité du fait ; l'utilisateur ne valide à la main que ce que la montre n'a pas vu.
