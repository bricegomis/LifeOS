# ADR 0041 — Bibliothèque de XXX : la norme commune des bibliothèques du foyer

Statut : accepté, 2026-12-21 (la maquette des jeux vidéo, première bibliothèque bâtie dessus, est validée). Cadrage mené avec l'utilisateur (« même UI/UX et mêmes normes de dev, c'est le
fonctionnement d'une bibliothèque de XXX »). Audit de l'existant fait le même jour (voir « Écarts relevés »).
Généralise les [ADR 0022](0022-reading-module.md) (livres), [ADR 0025](0025-films-and-series-module.md) (films et séries) et
[ADR 0029](0029-board-games-module.md) (jeux de société) ; s'appuie sur l'[ADR 0016](0016-angular-material-ui-kit.md) (UI kit),
l'[ADR 0027](0027-public-ratings-from-rating-sites.md) (notes du public) et l'[ADR 0031](0031-api-route-convention.md) (routes).
La première bibliothèque bâtie sur cette norme est celle des jeux vidéo ([ADR 0042](0042-video-games-module.md)).

## Contexte

Trois bibliothèques existent (livres, films et séries, jeux de société) et une quatrième arrive (jeux vidéo). Elles se
ressemblent parce que chacune a copié la précédente, pas parce qu'une règle les relie : les états, les suggestions et les notes
sont modélisés trois fois de façon différente. L'utilisateur veut qu'une bibliothèque se comporte partout de la même
manière, et qu'une nouvelle bibliothèque n'ait à décider que ce qui lui est propre.

## Décision

**Une bibliothèque est un catalogue d'éléments de loisir du foyer** (livre, film, jeu…), rempli avec l'aide de Claude, que
chacun peut noter, avec des états, des suggestions de Claude à accepter ou refuser, et une fiche par élément. Toute
nouvelle bibliothèque suit les règles ci-dessous ; un écart est écrit et justifié dans son propre ADR, sinon il est un défaut.

### 1. États

- Un élément a **un état**, la même famille d'états partout, avec les mots de chaque domaine :

| Famille | Sens | Livres | Films et séries | Jeux de société | Jeux vidéo |
| --- | --- | --- | --- | --- | --- |
| Suggéré | proposé par Claude, avec sa raison | Suggéré | Suggéré | Suggéré | Suggéré |
| Envie | on le voudrait | À lire | À voir | Envie | Envie |
| En possession ou à faire | dans la bibliothèque, pas commencé | À lire | À voir | À la maison | À jouer |
| En cours | commencé | En cours | En cours | — | En cours |
| Fini | terminé ; refaire ajoute une ligne datée | Lu | Vu / À jour | — | Terminé |
| Arrêté | laissé en route | Arrêté | Abandonné | Plus à la maison | Abandonné |
| Écarté | « Pas envie » exprès, raison facultative, Claude ne le propose plus | Pas envie | Pas pour moi | Pas envie | Pas envie |

- Les domaines gardent leurs mots et n'ont pas à avoir toutes les familles ; ils n'en inventent pas d'autre sans ADR.
- L'état est une donnée du domaine avec ses passages vérifiés dans le domaine (l'assistant suit les mêmes règles que l'écran).
- « Écarté » ne se déduit jamais et se défait toujours (retour à « Envie » ou au premier état sensé).

### 2. Suggestions de Claude

- Une suggestion est **un élément à l'état « Suggéré »** avec sa **raison** et sa date, jamais une table à part.
- **Accepter** passe à « Envie » ; **refuser** passe à « Écarté » avec une raison facultative.
- Claude **cherche avant de créer**, ne suggère jamais un élément déjà présent ni écarté, et lit les notes et les
  commentaires de chaque profil. LifeOS ne relie jamais deux éléments par le nom.

### 3. Notes

- Bibliothèque **du foyer** : une note **0 à 10** et un commentaire facultatifs **par profil du foyer** (0 est une note,
  pas « non noté »), moyenne du foyer, « Aimé de tous » (chaque profil a mis 7 ou plus). Un profil ajouté plus tard apparaît
  de lui-même. Un élément refait garde ses lignes datées quand le domaine le décide (films, livres) ; le commentaire par
  profil est le premier signal que Claude lit pour recommander.
- Bibliothèque **du compte seul** (ex. livres) : une note par lecture. Choix à écrire dans l'ADR du domaine.
- Une **note du public** (TMDB/OMDb, BoardGameGeek, IGDB…) est une pastille séparée, citant sa source, jamais mélangée à la
  note du foyer.

### 4. Données publiques

Une source n'est appelée que si un ADR la décide. Même contrat que l'ADR 0027 : clé facultative (sans clé, rien n'est
cherché et l'écran le dit), recherche **à l'ajout** et au changement de titre, correspondance par nom exact sinon premier
résultat, **jamais de remplacement d'une valeur saisie**, un échec réseau n'empêche pas l'ajout, **relance horaire**
des éléments jamais trouvés, **rafraîchissement tous les 30 jours**, correction par l'adresse de la bonne page, pastille
qui renvoie à la source.

### 5. Écrans

- **Page de bibliothèque** : en-tête avec bouton d'ajout (`lo-list-page`), **onglets par état** avec compteurs, « Tous » d'abord et
  à l'arrivée (tout sauf les suggestions et les écartés ; l'onglet est gardé dans l'adresse, `?tab=`), « Suggérés » portant les
  cartes de suggestion avec « Accepter » et « Pas envie », **recherche** sans accents ni majuscules (titre,
  auteurs ou studios, genres), **puces de filtre** propres au domaine, un **tri**
  (par état puis titre d'abord), repliés derrière « Filtres et tri » sur téléphone, la note en pastille « ★ 8,5 » sur la vignette, et **deux vues** : grille de vignettes et
  liste ; le **tableau comparant les notes de chaque profil** est la liste des bibliothèques du foyer. Le choix de vue est retenu sur
  l'appareil (`lifeos.<module>.view`). Composants communs : `app-library-tabs`, `app-library-filters`,
  `app-suggestion-card`, `lo-tile-rating`.
- **Listes longues** : la page lit toute la bibliothèque en lignes légères, pour que compteurs, recherche, filtres et tris restent
  immédiats, mais n'affiche que 60 éléments ; les suivants s'ajoutent seuls quand le défilement approche de la fin, ou par
  « Afficher plus (n restants) ». Un changement d'onglet, de recherche, de filtre ou de tri repart des 60 premiers. Une image
  n'est demandée qu'à l'approche de l'écran. Communs : `pager()` de `shared/ui/pager.ts`, `app-show-more`,
  `authenticatedImageUrl()`. Côté API, un élément qui porte plusieurs listes (épisodes, visionnages) se lit avec
  `AsSplitQuery()` : jointes, elles se multiplient.
- **Fiche** : vignette, état et actions selon l'état, infos, pastille de la source publique, **notes du foyer** (une ligne
  par profil, dix étoiles, re-toucher la même étoile retire la note, 0 et le commentaire en popup), description, notes libres.
  Modifications en popups, plein écran sur téléphone, un seul bouton de création par page. Composants communs :
  `app-profile-ratings`, `app-rating-dialog`, `app-source-pill` ; calculs communs dans `shared/ui/library-rules.ts`.
- Menu : domaine « Loisirs ». Une astuce de l'assistant (ADR 0032) par bibliothèque.
- Rien sur l'accueil « Aujourd'hui » sauf décision de l'ADR du domaine.

### 6. Images

Une vignette (couverture, affiche, boîte, jaquette) est un fichier d'un **volume nommé** `lifeos_<domaine>_images`
(`StorageVolumes.cs`, Dockerfile, compose, sauvegardes), envoyée à la main, trouvée par Claude (`set_..._from_url`) ou prise sur
la source publique s'il n'y en a pas. Une seule classe de stockage de 14 lignes par domaine.

### 7. Assistant (outils MCP)

Noms fixes par bibliothèque `X` : `search_Xs`, `get_X`, `create_X`, `update_X` (champ par champ), `set_X_state` ou le verbe
du domaine, `rate_X` (par profil), `suggest_X`, `accept_X_suggestion`, `set_X_image_from_url`, `refresh_X_ratings` ou
`refresh_X_<source>` quand une source existe (`refresh_board_game_bgg`, `refresh_video_game_igdb`), `list_X_genres` ou
`list_X_categories` ; les listes sont **légères et paginées**, les réponses compactes avec les seuls champs
changés. **Les suppressions restent à l'interface.** Chaque bibliothèque a son contrat de lecture publié pour le semainier.

### 8. Code et tests

- **Domaine** : un type par élément avec ses états et ses passages, un fichier de tests de domaine.
- **Application/Api** : `XEndpoints`, `XLibrary`, `XAssistantTools`, `Contracts/XReadContract`, schéma PostgreSQL à part, filtre par
  foyer partout, route `/api/{module}/{ressources}` (ADR 0031).
- **Angular** : dossier du module avec `x.models.ts`, `x-rules.ts` + `x-rules.spec.ts` (filtres, onglets, compteurs, étiquettes),
  `x-api.service.ts`, `x-library-page`, `x-page`, popups en `*-dialog.component.ts`, `x.routes.ts` chargé à la demande.
- **Tests d'intégration** : isolation par foyer, états et passages, notes par profil, suggestion, image, source publique simulée.
- **Conformité** : `LibraryNormTests` (tests d'architecture) vérifie que chaque bibliothèque déclare son volume, son contrat de
  lecture, ses outils MCP aux noms ci-dessus (sans suppression) et une suggestion portée par l'élément, sans exception. `RouteConventionTests` vérifie la route, `ui-kit.spec.ts` l'écran.
- **Socle commun** : recherche `Domain/Common/SearchText`, profils du foyer `Api/Households/HouseholdProfilesReader`, image prise sur
  une source publique `ImageFileEndpoints.TryStoreFromSourceAsync`, stockage `ImageFileStorage`.

### Écarts relevés (audit du 2026-12-21)

- Les états sont modélisés trois fois : champ calculé (livres), drapeaux et suggestion (films), état stocké (jeux de société).
- La suggestion est portée par `SuggestedOn`, `SuggestedFor` (films seulement) et la raison, à des endroits différents.
- Le tableau comparant les notes n'existe que pour les jeux de société.
- Les routes ne suivent pas une seule forme (`/api/games/board-games` à côté de `/api/games/categories`).
- Les fichiers de domaine et de pages sont de tailles très différentes (`ScreenTitle` 884 lignes, découpé depuis par sujet ; `BoardGame` 418, `Book` 352).
- Les notes sont par lecture (livres), par visionnage (films) ou courantes par profil (jeux de société).
Ces écarts sont **historiques et justifiés par leur domaine** tant qu'ils ne gênent pas : l'alignement ne les supprime pas
tous, il met d'abord en commun ce qui est identique.

## Conséquences

- Le socle commun est extrait de ce qui sert **au moins deux fois**, jamais avant.
- **Alignement un module à la fois, en PR séparées**, sans changer le comportement visible sans l'accord de l'utilisateur :
  1. jeux de société (aligné le 2026-12-22), 2. livres (alignés le 2026-12-22, avec les suggestions de Claude), 3. films et séries
  (alignés le 2026-12-22). Chaque PR garde ses tests au vert et met à jour son ADR et `docs/PROJECT.md`.
- Un nouveau module bibliothèque ajoute son préfixe à `RouteConventionTests`, son volume à `StorageVolumes.cs` et suit la
  checklist ci-dessus ; une exception passe par un ADR.
- `CLAUDE.md` et `AGENTS.md` renvoient à cet ADR.
