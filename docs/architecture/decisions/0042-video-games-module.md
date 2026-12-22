# ADR 0042 — Jeux vidéo : la bibliothèque du foyer, notée par chacun

Statut : accepté, 2026-12-21. Cadrage mené avec l'utilisateur ; maquette validée le 2026-12-21 (canevas des maquettes, « Jeux vidéo — maquette » : bibliothèque et fiche, ordinateur et smartphone). Livré en code le 2026-12-21 en trois lots (API et écrans, IGDB, outils de Claude).
Étape 11 de la [roadmap](../../01-roadmap.md). Applique la norme de l'[ADR 0041](0041-library-norm.md), l'[ADR 0009](0009-modular-monolith-and-planning-core.md)
(module à part, contrat publié), l'[ADR 0011](0011-conversational-assistant-mcp.md) (outils de l'assistant) et l'[ADR 0016](0016-angular-material-ui-kit.md)
(UI kit). Reprend la forme des jeux de société ([ADR 0029](0029-board-games-module.md)) pour les notes par profil.

## Contexte

Le domaine « Loisirs » a les livres, les films et séries et les jeux de société. L'utilisateur veut une **bibliothèque de jeux
vidéo** avec les mêmes principes : savoir ce qu'on a, ce qu'on voudrait, où on en est, ce que chacun (lui, Mia et Léo) en
pense, et laisser Claude recommander à partir de ce qui a plu, sans surcharger l'interface : Claude va chercher lui-même
les informations utiles à partir du titre.

## Décision

### Périmètre de la V1

- Une bibliothèque de jeux **partagée par le foyer**, un état par jeu, **une note actuelle par profil** (toi, Mia, Léo).
- **Plateformes**, **multijoueur**, **temps de jeu** et **avancement** saisis à la main.
- Une liste **« Suggérés »** remplie par Claude, à accepter ou refuser dans l'appli.
- Les informations publiques et la jaquette **récupérées par l'API sur IGDB**.
- Pas de sessions de jeu, de succès ou trophées, d'import Steam, PlayStation ou Xbox, de prix, de wishlist avec alertes, de
  prêt, ni de page sur l'accueil « Aujourd'hui ». Chacun demandera son cadrage.

### Jeu

- **Titre** (obligatoire), **jaquette** facultative (stockée comme les boîtes de jeux de société, envoyée, trouvée par Claude
  ou prise sur IGDB), **année**, **développeur** et **éditeur** en texte libre, **description** facultative.
- **Plateformes** (plusieurs) : liste fixe — PC, Switch, PS5, PS4, Xbox Series, Xbox One, mobile, autre — qui dit où le foyer
  possède ou veut le jeu ; filtre et pastilles. Une plateforme absente de la liste s'ajoute par PR.
- **Genres** : étiquettes libres du foyer (plateforme, aventure, RPG, course…), plusieurs par jeu, reprises d'IGDB.
- **Multijoueur** : nombre de joueurs min et max, et **modes** (solo, coop local, coop en ligne, versus local, versus en
  ligne), plusieurs possibles. **Âge** : PEGI 3, 7, 12, 16 ou 18.
- **Temps de jeu** en heures (une valeur totale, mise à jour à la main) et **avancement** de 0 à 100 %, avec la date
  de dernière partie ; pas de sessions. **Terminé le** : une ou plusieurs dates (refaire le jeu en ajoute une).
- **Notes** libres. Pas de champ « ce qui m'a plu » : le commentaire de chaque profil (voir Notes) est ce que Claude lit.
- **Extension (DLC)** : hors V1 ; un DLC se note dans les notes ou devient un jeu à part.

### États

| État | Sens |
| --- | --- |
| Suggéré | proposé par Claude avec sa raison, ni accepté ni refusé |
| Envie | on aimerait l'avoir ; « Très envie » facultatif le met en tête |
| À jouer | dans la bibliothèque, pas commencé |
| En cours | commencé |
| Terminé | fini ; le rejouer ajoute une date « Terminé le » |
| Abandonné | laissé en route ; raison facultative |
| Pas envie | écarté exprès, raison facultative ; Claude ne le propose plus et en tient compte |

Choisis à la main, rien ne les calcule. Passages proposés : Envie → À jouer (« Je l'ai ») ; À jouer → En cours ; En cours → Terminé ou
Abandonné ; Terminé ou Abandonné → En cours (« Rejouer ») ; Suggéré → Envie (« Accepter ») ou Pas envie ; Pas envie → Envie.
Un jeu en cours ou terminé ne passe ni en Envie ni en Pas envie. Un jeu ajouté à la main choisit parmi Envie, À jouer et Pas envie.
Passer à « En cours » règle l'avancement à 0 % s'il est vide, ou quand on rejoue un jeu terminé ; passer à « Terminé » le règle à 100 % et ajoute la date du jour.

### Notes du foyer (norme 0041 §3)

Une note 0 à 10 et un commentaire facultatifs par jeu et par profil, quel que soit l'état sauf suggéré ; moyenne du foyer ;
« Aimé de tous » (chaque profil 7 ou plus).

### Données publiques : IGDB

- Un jeu garde son **identifiant IGDB**, la **note des joueurs** et la **note de la presse** d'IGDB (sur 100, arrondie à l'entier,
  avec le nombre de votes quand il est connu), et la date de la réponse. Ce n'est pas une note du foyer ; la pastille dit
  « IGDB » et renvoie à la page du jeu.
- **À l'ajout** (appli ou assistant), l'API cherche par le titre : nom exact, sinon le premier résultat. Elle remplit les
  champs **vides** (année, développeur, éditeur, genres, plateformes, joueurs et modes, description ; le PEGI reste saisi à la main, IGDB n'en donne pas de stable) sans jamais
  remplacer une valeur saisie, et prend la jaquette s'il n'y en a pas. Un échec n'empêche pas l'ajout.
- **Correction** par l'adresse de la bonne page IGDB (son identifiant n'y figure pas : l'API cherche par le « slug » de l'adresse) ou par le numéro IGDB dans la fenêtre « IGDB » de la fiche ; l'assistant peut
  faire de même. **Relance** toutes les heures des jeux jamais trouvés, **rafraîchissement** tous les 30 jours, 30 à la fois.
- **Clés** : `PublicRatings__IgdbClientId` et `PublicRatings__IgdbClientSecret` (identifiants Twitch, jeton obtenu par l'API et
  gardé en mémoire), facultatifs : sans eux rien n'est cherché et la fenêtre le dit. Hôtes ajoutés : `api.igdb.com`,
  `id.twitch.tv`, `images.igdb.com`.

### Suggestions (norme 0041 §2)

Un jeu à l'état « Suggéré » avec sa raison et sa date. Accepter → Envie ; Pas envie écarte avec une raison facultative. Claude
lit la bibliothèque, les notes et commentaires de chaque profil, les plateformes du foyer et les « Pas envie » ; il cherche
avant de créer et ne suggère que des jeux jouables sur une plateforme du foyer.

### Écrans (menu : domaine « Loisirs », entrée « Jeux vidéo », après « Jeux de société »)

- **Bibliothèque** : onglets Tous (par défaut), À jouer, En cours, Envies, Suggérés (avec leur nombre), Terminés, Abandonnés, Pas envie ;
  recherche texte (titre, développeur, genres) ; filtres plateforme, genre, mode (« coop »), PEGI, « Aimé de tous » ; tri par titre,
  moyenne du foyer, note d'un profil, note IGDB, temps de jeu ; **grille de jaquettes** (titre, plateformes, moyenne, avancement)
  et **tableau** comparant les notes (une colonne par profil, moyenne, IGDB ; sur téléphone, pastilles sous le titre).
- **Suggérés** : une carte par suggestion (jaquette, titre, plateformes, PEGI, raison) avec « Accepter » et « Pas envie ».
- **Fiche jeu** : jaquette, état et actions selon l'état, infos (plateformes, genres, joueurs et modes, PEGI, année, développeur,
  éditeur), pastille IGDB, **temps de jeu et avancement** (modifiables en une popup), dates « Terminé le », description,
  **notes du foyer**, notes libres. Modifications en popups, plein écran sur téléphone.
- Astuce de l'assistant (ADR 0032) : « Ajoute mes jeux Switch », « Que me conseilles-tu après Zelda ? ».

### Assistant (outils MCP, noms de la norme 0041 §7)

`search_video_games`, `get_video_game`, `create_video_game`, `update_video_game`, `set_video_game_state`, `rate_video_game`,
`set_video_game_image_from_url`, `refresh_video_game_igdb` (avec adresse IGDB facultative), `list_video_game_genres`,
`suggest_video_game`, `accept_video_game_suggestion`. Suppressions à l'interface. Claude **ajoute** à partir de noms ou d'une
photo d'étagère, **suggère** à partir des notes de chacun, et **conseille à quoi jouer** dans la conversation
(« Léo et moi, 1 h, coop ») sans rien écrire.

## Conséquences

- Nouveau module `VideoGames` (schéma `videogames`, route `/api/video-games/games`, préfixe ajouté à `RouteConventionTests`,
  contrat publié `VideoGamesReadContract`, isolation par foyer testée, test d'architecture et de volume).
- Nouveau volume d'images `lifeos_video_game_images` (`VideoGames__StoragePath`), à ajouter aux sauvegardes. Il arrive en **deux PR** :
  d'abord le seul `docker-compose.yaml`, redéployé par l'utilisateur dans Portainer, puis le code.
- Variables `PublicRatings__IgdbClientId` et `PublicRatings__IgdbClientSecret` à ajouter au compose et aux secrets de la VPS.
- L'API appelle deux sites de plus (IGDB, Twitch pour le jeton) ; le rapprochement par le nom se fait pour ces sites seulement.
- Le menu « Loisirs » gagne une quatrième entrée ; `docs/PROJECT.md`, `docs/02-core-model.md` et `assistant-claude.md` suivent à la livraison.
