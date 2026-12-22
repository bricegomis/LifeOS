# ADR 0023 — Navigation et journée

Statut : accepté, 2026-11-28. Plan 2 de la revue UX du 2026-11-28 ; cadrage fait le même jour,
maquette cliquable « Maquette navigation et journée » validée le même jour, avec les trois points
ouverts. Livré par étapes : barre d'onglets, feuille « Plus » et puces ; ligne unique et défi compact ;
saisie rapide ; palette Ctrl K et panneau de détail ; accueil par moments avec le moment des routines
(migration `RoutineMoments`) (2026-11-28). Modifie
l'[ADR 0015](0015-sport-pages-and-routine-sessions.md) (plus de barre d'onglets sur téléphone),
l'[ADR 0016](0016-angular-material-ui-kit.md) (conventions d'écran), l'[ADR 0017](0017-tasks-module.md)
(saisie rapide) et l'[ADR 0021](0021-today-home.md) (accueil rangé par moment). Modifiée par
l'[ADR 0035](0035-meal-planner.md) (onglet Semainier) et
l'[ADR 0044](0044-usages-per-account.md) (onglets et menus selon les usages du compte).

## Contexte

La revue UX du 2026-11-28 a relevé que, sur téléphone, changer de module coûte trois appuis
(menu ☰, domaine, page) parmi 7 domaines et 36 entrées, que les pages « Aujourd'hui » de
l'accueil, de Sport, de Tâches et de Santé montrent un même todo, défi ou complément sous trois
formes différentes, qu'il faut une fenêtre de 7 à 22 champs pour noter quoi que ce soit, et que
sur ordinateur chaque détail remplace la liste. Le plan 1 (menu stable, barre du haut compacte,
coche immédiate, chargement, tutoiement) est livré ; ce plan traite la navigation et la journée.

## Décision

### Téléphone : barre d'onglets

- Une barre d'onglets en bas remplace le menu ☰ : **Aujourd'hui, Tâches, Sport, Alimentation,
  Plus** (choix de l'utilisateur, 2026-11-28). Depuis l'[ADR 0024](0024-iphone-web-app.md), le premier
  onglet est « Maintenant », qui mène aussi à toute la journée. À la livraison du semainier, la barre devient
  Maintenant, **Semainier**, Tâches, Sport, Plus : l'Alimentation passe dans « Plus » ([ADR 0035](0035-meal-planner.md)).
- **Plus** ouvre une feuille avec Santé, Budget, Lecture et Paramètres, chacun avec ce qui
  l'attend (prises du jour, opérations à ranger, livres en cours).
- Dans un module, les pages sont des **puces** en haut de page (Sport : Aujourd'hui, Séances,
  Routines, Défis, Progrès, puis « Plus… » pour le reste). La puce de la page ouverte est toujours amenée à l'écran.
  Chaque onglet garde sa position de défilement.
- Le menu, la palette et les titres disent « Tâches du jour », « Sport du jour » et « Santé du jour » : « Aujourd'hui » seul est
  l'accueil (et la puce, à l'intérieur d'un domaine).
- Sur ordinateur, le menu latéral reste (un seul domaine ouvert, ADR 0016).

### Une seule ligne à cocher

- Un composant partagé (`app-check-row`) : case à gauche, point de couleur du module, titre,
  détail, action à droite (« Démarrer », « +20 »). Il sert à l'accueil et aux pages du jour de
  Tâches, Sport et Santé.
- Sans photo, plus de pastille d'initiale : le point de couleur suffit.
- Sur téléphone, **glisser une ligne vers la gauche** la coche (comme sur iOS), ou décoche une ligne
  faite ; un **appui long** reporte un todo (demain, lundi prochain, dans une semaine, sans date) ou
  saute une routine du foyer cette fois ; un bouton au bout de la ligne fait la même chose, car rien n'annonce un geste. La case reste pour l'accessibilité et pour la souris.
- Au clavier, ↑ ↓ passent d'une ligne à l'autre et Espace coche la ligne choisie.
- **Défi compact** : « +n » refait la dernière série ; « ⋯ » ouvre les autres valeurs et le retrait.
  La carte complète reste sur la page du défi.

### Accueil rangé par moment

- L'accueil range ce qui reste à faire par moment : **En retard, Matin, Dans la journée, Soir**,
  puis la semaine (objectifs, pas). La nuit et l'énergie tiennent en une ligne sous la date.
- Les compléments gardent leur moment. Les todos vont dans « Dans la journée ». Le moment des
  routines du foyer et des routines sportives est à trancher (point ouvert ci-dessous).
- Les pages du jour de Tâches, Sport et Santé **restent** (choix de l'utilisateur), avec la même
  ligne et les mêmes gestes que l'accueil.

### Saisie rapide

- Une barre « Noter… » en bas de l'accueil ouvre une feuille courte :
  - **Todo** : titre et quand (Aujourd'hui, Demain, Ce week-end, Sans date) ;
  - **Symptôme** : type et intensité 1 à 10, maintenant.
- « Détails… » ouvre la fenêtre complète actuelle. Pas de boîte de réception, pas d'analyse du
  texte : la feuille appelle les endpoints de création existants.

### Ordinateur

- **Palette Ctrl K** : aller à une page, chercher dans les modules (par leurs recherches
  existantes) et créer un todo.
- **Panneau de détail** à droite pour les todos, routines du foyer et compléments ; la liste reste en
  place. Les opérations du budget s'ouvrent déjà dans une fenêtre sur place ; les recettes, aliments et
  livres gardent leur page.
- Le panneau est une sortie de routeur nommée (`/tasks(panel:todo/7)`) : « Page complète » ouvre la page,
  Échap ou la croix ferme, et les listes se rechargent à la fermeture. Un ctrl-clic ouvre toujours la page.
- Palette : ↑ ↓ choisissent, Entrée ouvre, Échap ferme ; elle s'ouvre aussi par la loupe (menu sur
  ordinateur, barre du haut sur téléphone). Les éléments viennent des listes des modules (todos ouverts,
  routines du foyer, recettes, aliments, livres, compléments), filtrés sans accents ni majuscules.

## Points tranchés (2026-11-28)

1. Moment facultatif (Matin, Midi, Soir) sur les routines du foyer et les routines sportives, avec
   une migration par module ; sans moment, « Dans la journée ».
2. Cinq puces visibles, puis « Plus… » (Sport : Aujourd'hui, Séances, Routines, Défis, Progression ;
   Santé : Aujourd'hui, Compléments, Symptômes, Analyses, Sommeil). Un domaine de six pages ou moins
   les montre toutes ; la page affichée est toujours parmi les puces.
3. Panneau de détail sur ordinateur pour les todos, routines du foyer et compléments (les opérations du
   budget s'ouvrent déjà dans une fenêtre sans quitter la liste).

## Livraison

Une PR par étape, chacune utilisable seule : barre d'onglets et feuille « Plus » ; puces ; ligne
unique et défi compact ; accueil par moments (et migrations si retenues) ; saisie rapide ;
palette Ctrl K ; panneau de détail. Les docs (ADR 0015, 0016, 0017, 0021, `docs/PROJECT.md`,
`src/frontend-angular/CLAUDE.md`) suivent chaque étape.

## Conséquences

- Le futur widget « à faire aujourd'hui » (étape 6) et la vue « jour » du semainier (étape 4)
  reprendront l'accueil par moments.
- Le menu ☰ ne sert plus que sur ordinateur.
- Aucun module ne lit un autre : l'accueil, la feuille « Plus » et la palette passent par les
  endpoints publiés de chaque module (ADR 0009).
