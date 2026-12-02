# ADR 0025 — Films et séries : une bibliothèque suivie épisode par épisode, avec les suggestions de Claude

Statut : accepté, 2026-11-29. Maquette validée le 2026-11-29 (canevas des maquettes, « Films et séries — ordinateur » et
« Films et séries — smartphone ») ; livré en code le même jour. Étape 9 de la [roadmap](../../01-roadmap.md).
Applique l'[ADR 0009](0009-modular-monolith-and-planning-core.md) (module à part, contrat publié),
l'[ADR 0011](0011-conversational-assistant-mcp.md) (outils de l'assistant, l'API n'appelle aucun
service externe) et l'[ADR 0016](0016-angular-material-ui-kit.md) (UI kit). Reprend la forme de la
Lecture ([ADR 0022](0022-reading-module.md)) : états calculés par les visionnages, note sur 10, menu « Loisirs ».

## Contexte

L'utilisateur veut garder la trace de ce qu'il a vu, de ce qu'il veut voir et de ce qu'il a écarté,
savoir où il en est dans chaque série, et que Claude lui propose quoi regarder ensuite. Il veut suivre
les séries épisode par épisode, sans plateforme de diffusion, seul (sans les autres profils du foyer),
et retrouver les propositions de Claude dans l'appli plutôt que seulement dans la conversation.

## Décision

### Périmètre de la V1

- Une **bibliothèque de titres** : films et séries, avec un état par titre.
- Séries suivies **épisode par épisode** : saisons, épisodes, une coche par épisode vu.
- Notes sur 10 **par visionnage** et **par saison** (pour une série).
- Une liste **« Suggérés »** remplie par Claude, à accepter ou refuser dans l'appli.
- Pas de plateforme de diffusion, pas d'abonnements, pas de « vu avec ». Un profil sur chaque
  donnée ; seul l'utilisateur principal est affiché (comme le Sport et la Lecture). Les données sont
  filtrées par foyer.
- Rien sur l'accueil « Aujourd'hui » : il n'y a rien à cocher chaque jour.

### Titre

- **Type** : film ou série (obligatoire, fixé à la création).
- **Titre** (obligatoire), **année** facultative, **affiche** facultative (image stockée comme les
  couvertures de livres, trouvée par Claude ou envoyée à la main), **genres** (étiquettes libres du
  foyer, plusieurs par titre), **notes** libres.
- Film : **durée** facultative en minutes.
- Série : **statut de production**, « En production » par défaut :
  - **En production** : d'autres saisons peuvent venir ;
  - **Terminée** : la série a une vraie fin ;
  - **Annulée** : arrêtée par la production en cours de route, sans vraie fin.

  « Terminée » et « Annulée » comptent toutes deux comme finies (pas d'état « À jour », fin du visionnage
  proposée au dernier épisode). « Annulée » se voit sur la fiche et dans les listes, se filtre (« Séries
  annulées ») et sert à Claude dans ses suggestions. Claude le règle par ses outils ; à la main, dans la
  popup de modification. Ne pas confondre avec « Abandonné », qui dit que l'utilisateur a arrêté de regarder.

### Saisons et épisodes

- Une série a des **saisons** numérotées (1, 2, …) ; une saison a des **épisodes** numérotés, avec un
  titre et une date de diffusion facultatifs.
- À la main : « Ajouter une saison » avec son nombre d'épisodes crée les épisodes numérotés, sans titre.
  Une saison et un épisode se corrigent ou se retirent.
- Claude remplit saisons, titres et dates par ses outils. L'API ne demande à TMDB et OMDb que les
  notes du public et une affiche manquante ([ADR 0027](0027-public-ratings-from-rating-sites.md)).

### Visionnages

Un **visionnage** est une fois où l'on voit le titre en entier. Il a une date de début, une date de
fin facultative pour un visionnage passé (comme une lecture : on peut ajouter un film vu il y a
longtemps sans date), une issue (en cours, vu, abandonné avec une raison facultative), une **note**
facultative de 0 à 10 et un **avis** facultatif. 0 est une note, pas « non noté ».

- **Film** : « Vu » crée un visionnage terminé daté du jour, puis propose la note et l'avis. Un film
  n'a pas d'état « en cours » ; « Abandonné en route » garde un film arrêté avant la fin.
- **Série** : cocher un épisode commence un visionnage s'il n'y en a pas en cours. Chaque coche est
  datée (aujourd'hui par défaut) et peut se retirer. « Vu jusqu'ici » coche d'un coup un épisode et
  tous ceux d'avant, pour une série ajoutée en cours de route. L'**épisode suivant** est le premier
  épisode non coché dans l'ordre. Chaque saison du visionnage peut recevoir une **note** de 0 à 10
  facultative. « Terminer » clôt le visionnage avec sa note et son avis ; LifeOS le propose quand le
  dernier épisode d'une série terminée ou annulée est coché.
- **Revoir** un titre vu ajoute un nouveau visionnage daté ; pour une série, les coches et les notes de
  saison repartent de zéro, et les visionnages précédents restent dans l'historique avec les leurs.
  Un seul visionnage en cours à la fois par titre.
- **Reprendre** une série abandonnée rouvre son dernier visionnage, coches et notes de saison gardées. Un
  film abandonné se marque plus tard « Vu en entier » (nouveau visionnage terminé).
- Les coches d'un visionnage terminé ou abandonné ne se changent plus : on revoit ou on reprend.
- Un visionnage se corrige (dates, note, avis, raison) ou se retire.

### États

Un titre a un **état** affiché, calculé à partir de ses visionnages :

| État | Quand |
| --- | --- |
| Suggéré | proposé par Claude, ni accepté ni refusé, sans visionnage |
| À voir | aucun visionnage, pas écarté (un titre suggéré accepté y passe) |
| Pas pour moi | aucun visionnage, écarté exprès (raison facultative) |
| En cours | un visionnage de série est en cours et il reste au moins un épisode non coché |
| À jour | un visionnage de série est en cours, tous les épisodes connus sont cochés, la série est en production |
| Vu | le dernier visionnage est terminé |
| Abandonné | le dernier visionnage est abandonné : l'utilisateur a arrêté de regarder (raison facultative) |

Quand Claude ajoute les épisodes d'une nouvelle saison, une série « À jour » repasse « En cours ».
« Pas pour moi » ne vaut que pour un titre jamais commencé ; il se retire (le titre revient à « À
voir »), et commencer un visionnage d'un titre écarté le retire aussi.

### Suggestions

- Une suggestion est un **titre de la bibliothèque à l'état « Suggéré »**, avec la **raison** donnée par
  Claude et la date de la suggestion (pas de table à part).
- **Accepter** le passe à « À voir » ; **refuser** le passe à « Pas pour moi » avec une raison facultative.
  Claude lit les « Pas pour moi » et ne repropose pas ces titres.
- Claude ne suggère jamais un titre déjà présent dans la bibliothèque : il cherche avant de créer et
  demande en cas de doute (doublon possible). LifeOS ne relie jamais deux titres par le nom tout seul.

### Écrans (menu : domaine « Loisirs », entrée « Films et séries »)

- **Bibliothèque** : en tête, les séries en cours avec leur épisode suivant et une coche ; onglets par
  état (Tous, Suggérés avec leur nombre, En cours, À voir, Vus, Abandonnés, Pas pour moi ; « Tous » ne montre
  ni les suggérés ni les « Pas pour moi »), recherche texte sans accents ni majuscules (titre, genres),
  filtres par type, séries annulées et genre ; grille d'affiches ou liste ; bouton d'ajout. Chaque titre,
  en grille comme en liste, a une coche « Vu » allumée quand le dernier visionnage est terminé. La cocher
  termine un film (visionnage du jour) ou la série en cours, et donne à une autre série un visionnage terminé
  du jour avec tous ses épisodes cochés ; « Annuler » dans le message la défait. La décocher retire ce dernier
  visionnage, après confirmation s'il porte une note, un avis ou des épisodes cochés au fil du temps.
- **Suggérés** : une carte par suggestion (affiche, titre, année, type, genres, raison de Claude) avec
  « Accepter » et « Pas pour moi ».
- **Fiche titre** : affiche, état et actions selon l'état (épisode suivant vu, Vu, Terminer, Abandonner, Reprendre, Revoir,
  Pas pour moi) ; pour une série, son statut de production, les saisons repliables avec leurs épisodes cochables, l'avancement
  par saison et sa note ; les visionnages datés avec note et avis ; les notes. Modifications en popups,
  plein écran sur téléphone.

Pas de bilan en V1.

### Assistant (outils MCP)

- Rechercher, créer et modifier des titres, des saisons et des épisodes (ajout d'une saison entière en
  une fois) ; affiche par URL ; cocher et décocher des épisodes ; régler le statut de production ; créer, terminer, abandonner et corriger
  des visionnages ; noter une saison ; écarter et rétablir. Les suppressions de titres restent à
  l'interface.
- **Suggérer** : Claude lit la bibliothèque, les notes (par visionnage et par saison), les avis et les
  « Pas pour moi », puis crée des titres à l'état « Suggéré » avec leur raison. Il peut aussi ajouter
  directement à « À voir » un titre que l'utilisateur lui demande.
- **Import d'une liste** : l'utilisateur colle une liste ou une capture (Letterboxd, SensCritique,
  TV Time…), Claude crée les titres par les outils. L'API n'importe aucun fichier et n'appelle aucune base
  de films.

## Conséquences

- Nouveau module Films et séries (`Screen` dans le code : schéma `screen`, contrat publié, isolation par foyer testée,
  test d'architecture). Nouveau volume d'affiches `lifeos_screen_images`, à ajouter aux sauvegardes.
- Contrat de lecture publié pour le futur semainier : séries en cours avec leur épisode suivant, films
  « À voir » avec leur durée, visionnages terminés et épisodes vus par jour et par profil.
- Le menu « Loisirs » gagne une deuxième entrée, après « Lecture ».
