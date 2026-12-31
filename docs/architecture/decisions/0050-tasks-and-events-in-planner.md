# ADR 0050 — Tâches et événements dans le semainier

Statut : accepté, 2026-12-31 (cadrage et maquette
[« Maquette tâches et événements LifeOS »](https://claude.ai/artifact/A9MryUGLt8C9xdgHVpRstT) validés le même jour ; lot 1 livré en
code le 2026-12-31, lots 2 à 4 à venir).
Modifie l'[ADR 0035](0035-meal-planner.md) et l'[ADR 0036](0036-sport-in-planner.md) (contenu et horaires
du semainier), l'[ADR 0037](0037-planner-calendar-feed.md) et l'[ADR 0038](0038-planner-outlook-sync.md) (ce qui part dans
Outlook), l'[ADR 0044](0044-usages-per-account.md) (disponibilité du semainier) et la
[vision](../../00-vision.md) (LifeOS tient les rendez-vous personnels).

## Contexte

Le semainier ne montre que les repas et les séances de sport. « Aller à la laverie, 1 h 15 » peut être un todo avec une
heure, une durée et un rappel, mais n'y apparaît pas, et rien ne dit s'il chevauche une séance. Un dîner chez des amis
n'a pas de place du tout. L'utilisateur doit passer par Claude, seul à lire son agenda, pour savoir si quelque chose
passe. Il veut tout avoir dans LifeOS et pouvoir s'en servir sans l'assistant.

## Décision

### Deux natures

- **Tâche** : une chose à faire, qu'on coche, en retard si elle n'est pas faite (laverie). Elle reste dans le module Tâches.
- **Événement** : un moment occupé (dîner, train, cours des enfants). Rien à cocher, jamais en retard, il passe tout seul.
  C'est un nouvel objet du module Planning, sans domaine derrière lui.
- En créant un bloc dans le semainier, on choisit repas, séance, tâche ou événement.
- Les **rendez-vous personnels se tiennent dans LifeOS**, qui les écrit dans Outlook. Le travail reste dans son agenda.

### Tâches

- Un todo ou une routine du foyer **avec une heure** est un bloc à cette heure, à cocher sur place.
- Ceux du jour **sans heure** sont dans un **bandeau en haut du jour**. Glisser un todo du bandeau sur une heure la lui donne.
- Déplacer un todo change **sa date et son heure** dans Tâches : le semainier n'en garde pas de copie.
  Un todo n'a **qu'une date** : glisser au mercredi ce qui était pour vendredi en fait une tâche du mercredi. Pas
  d'échéance distincte du créneau ; une limite se note dans le titre ou la note.
- Une **routine** se coche mais ne se glisse pas : son jour et son heure valent pour toutes les fois, ils se changent dans sa fiche.
- L'heure d'une tâche est à la minute près et s'affiche telle quelle ; glisser la cale au quart d'heure.
- **Sans durée**, le bloc a la hauteur de 30 minutes et porte « durée inconnue » ; aucune durée n'est inventée ailleurs.
- Une tâche en retard reste au jour prévu, marquée en retard ; l'accueil la montre déjà.

### Événements

- Titre, lieu et note facultatifs, **profils concernés** (un au moins), « Me prévenir » (non, à l'heure, 15 min ou 1 h avant), « Privé ».
- Soit **à l'heure** (début et fin, 24 h au plus, minuit peut être franchi), soit sur **un ou plusieurs jours entiers**, dans le bandeau.
- **Répétition** facultative : toutes les N semaines, jours choisis, date de fin facultative.
  - Une date peut être **déplacée** ou **annulée** seule.
  - Une **pause** couvre une période (vacances) sans rien supprimer.
  - Une modification porte sur cette date, sur celle-ci et les suivantes, ou sur toute la série. « Les suivantes » termine la
    série et en ouvre une autre : le passé ne change pas.
- Les dates d'une série sont calculées à la lecture ; seules les exceptions et les pauses sont enregistrées.

### Rendez-vous de santé

- Le semainier les montre à leur heure (dans le bandeau sans heure), **au seul compte propriétaire**, en lecture : ils se modifient dans Santé.
- Un rendez-vous n'a pas de durée aujourd'hui : même règle que les tâches sans durée.
- Ils ne partent **jamais** dans Outlook ni dans le flux .ics, partagés par le foyer.

### Chevauchements

- Le semainier **avertit sans empêcher** quand deux blocs du profil principal se chevauchent, quelle que soit leur nature.
  Un événement qui ne le concerne pas n'avertit de rien.
- Une journée entière n'avertit pas. Pour un bloc sans durée, seule son heure de début compte.
- Le signal est calculé à la lecture (ADR 0009). L'application ne déplace rien toute seule.

### Écrans

- La grille va de 6 h à 21 h et **s'étend seulement si un bloc le demande**, jusqu'à minuit le soir et plus tôt le matin. Repas et
  séances gardent leurs bornes de 6 h à 21 h.
  Un événement qui passe minuit est dessiné jusqu'à minuit et porte sa vraie heure de fin.
- Le bandeau du jour porte les tâches sans heure et les journées entières, replié au-delà de quelques lignes.
- L'accueil montre les événements du jour, hors ligne aussi. Les tâches y sont déjà.

### Outlook et flux .ics

- Les tâches à l'heure et les événements y partent comme les repas et les séances. Les tâches sans heure n'y partent pas.
- Titre et lieu visibles par défaut. L'interrupteur **« Privé »** d'une tâche ou d'un événement n'écrit que « **Occupé** », sans
  lieu, ni note, ni lien.
- Une tâche sans durée y occupe 30 minutes ; une tâche faite y porte ✓.
- Une routine y est écrite pour ses 8 prochaines semaines.
- Les événements repris d'Outlook y sont ensuite supprimés par l'utilisateur, sinon ils apparaissent deux fois. Claude peut
  aider à la reprise, avec son accord.

### Claude

- **Demandé par l'utilisateur** (« ajoute la laverie à 15 h ») : écrit directement.
- **Imaginé par Claude** (placer les tâches de la semaine) : une **proposition**, acceptée, modifiée ou refusée bloc par bloc,
  avec la mécanique de l'ADR 0035. Accepter le placement d'un todo change sa date et son heure dans Tâches ; si le todo a été
  fait ou supprimé entre-temps, la proposition expire.
- Outils : lire, créer, modifier et supprimer un événement, annuler ou déplacer une date, mettre en pause, proposer des
  événements et des placements de todos. Claude continue de lire l'agenda du travail.

### Architecture

- **Planning** possède les événements, leurs exceptions et pauses, et les propositions (schéma `planning`). Il lit les tâches par
  `TaskReadContract` et les rendez-vous par `HealthReadContract`, à étendre, jamais leurs tables. Tâches et Santé ne connaissent
  pas le Planning.
- Cocher ou déplacer une tâche passe par les routes de Tâches ; accepter un placement passe par un cas d'usage de Tâches.
- « Privé » est un champ du todo, de la routine et de l'événement.
- Les Rappels lisent les événements du jour par `PlanningReadContract`.
- **Usages** : le semainier ne dépend plus de l'Alimentation ni du Sport ; chaque usage désactivé retire sa part.
- Aucun fichier stocké : pas de changement de compose.

## Livraison

1. **Tâches dans le semainier** : blocs, bandeau, coche, glisser, chevauchements, « Privé », Outlook. Règle le cas de la laverie.
   Livré le 2026-12-31 (migration `PrivateTasks`).
2. **Événements** uniques et journées entières, grille étendue, accueil, rappels, Outlook, outils de Claude.
3. **Répétition** : exceptions, pauses, séries ; puis la reprise des rendez-vous d'Outlook.
4. **Propositions** d'événements et de placements ; rendez-vous de santé.

## Hors périmètre

- La **lecture d'un agenda externe par l'API** (créneaux du travail) : ADR suivante.
- Les **notifications plus poussées** (heure de départ, fin de tâche, conflit, report depuis la notification) : ensuite, une fois la
  journée entière connue.
- Répétitions au mois ou à l'année, invitations, trajets, placement automatique par l'application.
