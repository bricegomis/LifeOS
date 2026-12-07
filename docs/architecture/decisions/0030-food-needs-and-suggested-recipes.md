# ADR 0030 — Alimentation : besoins de chacun, cuisine du foyer et recettes suggérées par Claude

Statut : accepté, 2026-12-06. Maquette validée le 2026-12-06 sur le canevas des maquettes (« Besoins et recettes
suggérées — ordinateur » et « — smartphone »). Lot 1 (page Besoins, essais, outils) et lot 2 (recettes suggérées)
livrés le 2026-12-06. Étend l'[ADR 0010](0010-simplified-food-module.md) (module Alimentation),
l'[ADR 0011](0011-conversational-assistant-mcp.md) (outils de l'assistant) et suit l'[ADR 0016](0016-angular-material-ui-kit.md)
(UI kit). Reprend la forme des suggestions des Films et séries ([ADR 0025](0025-films-and-series-module.md)) et des
Jeux de société ([ADR 0029](0029-board-games-module.md)).

## Contexte

L'utilisateur veut que Claude crée et, plus tard, planifie des recettes qui suivent ses besoins : autant que possible
sans gluten, pauvre en lactose et surtout en caséine A1 du lait de vache, pauvre en FODMAP, avec une **réintroduction
progressive** des FODMAP et des légumineuses, qu'il digère mal aujourd'hui (les lentilles corail semblent passer ; pour
les FODMAP, « difficile de savoir »). Aujourd'hui ces besoins ne sont écrits nulle part dans LifeOS : Claude n'a que le
niveau FODMAP et les notes digestives de quelques aliments.

Le matériel de cuisine compte aussi et peut changer un choix de recette : un congélateur (cuisiner en lot), un four à
gaz qui chauffe par le bas, pas de micro-ondes.

Enfin, l'utilisateur ne veut pas que Claude écrive directement ses idées de recettes dans la bibliothèque : il veut une
liste de **recettes suggérées** qu'il accepte, modifie ou écarte dans l'appli.

L'[ADR 0009](0009-modular-monolith-and-planning-core.md) prévoyait que les contraintes alimentaires soient publiées par
la Santé ; l'utilisateur les veut dans l'Alimentation, qui les publie donc elle-même au futur semainier.

## Décision

### Périmètre de la V1

- Une page **« Besoins »** dans l'Alimentation : les besoins de **chaque profil** du foyer et la **cuisine du foyer**
  (matériel et habitudes).
- Pour un besoin à réintroduire, un **palier actuel** et un **journal d'essais**.
- Des **recettes suggérées** par Claude, à accepter, modifier ou écarter.
- Claude lit tout cela avant de suggérer, de créer ou, plus tard, de planifier une recette.
- Pas de contrôle automatique d'une recette contre les besoins en V1 : c'est Claude qui raisonne et l'explique dans la
  raison de sa suggestion. Rien sur l'accueil « Aujourd'hui ».

### Besoins d'un profil

Un profil du foyer (Moi, Mia, Léo ; un profil ajouté plus tard apparaît de lui-même) a des **règles** et des **notes**.
Ces besoins appartiennent au module Alimentation, partagé par le foyer (filtré par foyer) : ce ne sont pas des données
de santé privées, et le futur agent de planification les lit.

**Règle** :

- **Sujet** en texte libre, obligatoire : « Gluten », « Caséine A1 (lait de vache) », « Lactose », « FODMAP »,
  « Fructanes (ail, oignon) », « Légumineuses »…
- **Niveau**, un parmi :

| Niveau | Sens pour Claude |
| --- | --- |
| Éviter | ne pas en mettre, sauf si l'utilisateur le demande |
| Limiter | en petite quantité ; la précision dit combien ou quoi préférer |
| Réintroduire | en remettre peu à peu, au palier actuel (ci-dessous) |

- **Précision** facultative en texte libre (« préférer chèvre et brebis », « pas plus d'un repas sur deux »).
- Les règles sont rangées par niveau, dans l'ordre du tableau, puis par sujet ; un sujet n'existe qu'une fois par
  profil. Elles se créent, se modifient et se suppriment dans une popup ; aucun aliment n'est relié à une règle (pas de
  rapprochement par le nom).

**Réintroduction** (règle au niveau Réintroduire) :

- Un **palier actuel** en texte libre : la portion et le rythme à tenir (« lentilles corail, 40 g crues par repas,
  2 fois par semaine »). Changer de palier ajoute au journal une ligne « Palier changé » avec l'ancien et le nouveau.
- Un **journal d'essais** : date, **aliment testé** (un aliment de la bibliothèque, choisi dans une liste filtrable),
  plat ou précision en texte libre (« dhal », « soupe »), portion facultative (texte : « 40 g crues »), **verdict** parmi
  Bien passé, Gêne légère, Mal passé, et une note facultative. Il faut l'aliment ou le plat : un essai sans aliment
  (un plat mélangé, un aliment absent de la bibliothèque) reste possible. Un essai se modifie et se supprime.
- L'aliment est un vrai lien (clé étrangère du foyer), jamais déduit du texte. Un aliment archivé garde ses essais ;
  un aliment relié à un essai ne se supprime pas, il s'archive.
- La règle affiche le palier, le dernier essai et le bilan des essais du palier actuel (« 3 essais : 2 bien passés,
  1 gêne légère ») : tous les essais tant que le premier palier dure (un essai noté après coup peut précéder la
  règle), puis ceux du jour du dernier changement de palier et après.
- Quand la réintroduction est finie, l'utilisateur passe la règle à Limiter ou la supprime ;
  le journal est gardé tant que la règle existe.
- La **fiche d'un aliment** gagne une section **« Essais de réintroduction »** : le bilan par profil (« Moi : 3 essais,
  2 bien passés, 1 gêne légère ») et la liste des essais avec cet aliment, tous profils et toutes règles confondus
  (date, plat, portion, verdict, note, règle, profil). Rien ne s'y saisit : les essais se notent dans Besoins.
- Claude propose le palier suivant dans la conversation, d'après les essais, et ne le change qu'avec l'accord de
  l'utilisateur. Le journal des symptômes de la Santé reste à part : Claude peut le lire dans la conversation, la page
  Besoins ne le lit pas.

**Notes du profil** : un texte libre (goûts, aliments pas aimés, contexte).

### Cuisine du foyer

- **Matériel** : une liste de lignes avec un **nom** (« Four à gaz », « Micro-ondes », « Congélateur »), un état
  **J'ai** ou **Je n'ai pas**, et une **précision** facultative (« chauffe par le bas »). Noter ce qu'on n'a pas compte
  autant que ce qu'on a. Liste vide au départ ; Claude peut la remplir.
- **Habitudes** : un texte libre (« je cuisine en lot le dimanche », « 30 minutes au plus en semaine »).

### Recettes suggérées

- Une recette a un **état** : **Dans la bibliothèque** (toutes les recettes existantes), **Suggérée** ou **Écartée**.
  L'archivage reste à part et ne vaut que pour une recette de la bibliothèque.
- Une suggestion est une recette complète (ingrédients, rendement, étapes, durée, catégories, image facultative) avec la
  **raison** de Claude, sa date et, en option, les **profils pour qui** elle est pensée. Sa nutrition et son coût se
  calculent comme pour toute recette.
- **Uniquement des aliments de la bibliothèque** (aliments actifs du foyer). Claude ne crée pas d'aliment pour une
  suggestion ; s'il manque un ingrédient important, il le dit dans la discussion, et l'utilisateur crée l'aliment s'il
  le veut.
- **Accepter** range la recette dans la bibliothèque ; elle garde la mention « Proposée par Claude le … ».
- **Modifier** : une suggestion se modifie comme toute recette (ingrédients, quantités, étapes) avant d'être acceptée.
- **Écarter** la range dans « Écartées » avec une **raison** facultative (« trop long », « pas aimé le fenouil ») ;
  Claude lit les recettes écartées et leurs raisons et ne repropose pas la même idée. Une recette écartée peut être
  acceptée quand même ou supprimée.
- Une suggestion ou une recette écartée ne reçoit pas d'avis, n'apparaît pas dans la recherche rapide (Ctrl K) ni dans
  le contrat de lecture : elle n'existe que dans la page Recettes. Archiver un aliment n'en change pas les suggestions,
  comme pour les recettes.

### Écrans (menu « Alimentation » : Recettes, Aliments, **Besoins**, Produits, Magasins, Tickets)

- **Besoins** : onglets par profil (Moi, Mia, Léo) et **Cuisine du foyer**.
  - Onglet d'un profil : règles groupées par niveau (pastille de couleur, sujet, précision) ; les règles à
    réintroduire en carte, avec le palier actuel, le dernier essai, le bilan, « Noter un essai » et « Changer de
    palier », et le journal complet en dépliant (l'aliment de chaque essai ouvre sa fiche) ; puis les notes. Bouton « Ajouter une règle ». Un profil sans règle
    l'indique, avec le même bouton.
  - Onglet Cuisine du foyer : le matériel (J'ai, puis Je n'ai pas) et les habitudes ; bouton « Ajouter du matériel ».
  - Modifications en popups, plein écran sur téléphone.
- **Recettes** : onglets **Recettes** (par défaut), **Suggérées** (avec leur nombre en pastille) et **Écartées**.
  - Suggérées : une carte par suggestion (image ou initiale, nom, durée, portions, calories et protéines par portion,
    « pour » les profils, raison de Claude) avec « Accepter », « Voir et modifier » et « Écarter ».
  - Écartées : nom, date, raison ; « Accepter quand même » et « Supprimer ».
  - La fiche d'une suggestion est la fiche recette habituelle, avec un bandeau « Suggérée par Claude » (raison,
    « Accepter », « Écarter ») et sans avis.

### Assistant (outils MCP)

- **Lire les besoins** : `get_food_needs` rend la cuisine du foyer (matériel, habitudes) et, par profil, les règles,
  les paliers, le bilan du palier, le journal et les notes.
- **Écrire les besoins** : `save_food_need` (ajouter ou modifier une règle), `delete_food_need`,
  `change_reintroduction_step`, `log_reintroduction_trial` (noter ou remplacer un essai : « j'ai mangé 40 g de
  lentilles corail, ça a bien passé », relié à l'aliment de la bibliothèque que l'utilisateur nomme, cherché avec
  `search_foods`, jamais créé pour l'occasion), `remove_reintroduction_entry`, `set_food_needs_notes`,
  `set_kitchen_habits`, `save_kitchen_equipment`, `delete_kitchen_equipment`. Montrer d'abord ce qui va changer.
- `get_food` rend aussi les essais de réintroduction de l'aliment.
- **Suggérer une recette** : comme la création d'une recette, avec la raison et les profils ; refusée si un ingrédient
  n'est pas un aliment actif du foyer. La raison dit en une ou deux phrases comment la recette suit les besoins et le
  matériel (« sans gluten ni lait de vache ; 40 g de lentilles corail par portion, ton palier ; se congèle »).
- **Lister** les recettes par état ; **accepter** ou **écarter** une suggestion quand l'utilisateur le demande.
- Outils : `suggest_recipe` (nom, rendement, durée, catégories, étapes, ingrédients, raison, profils facultatifs),
  `search_recipes` avec `state` (`library`, `suggested`, `rejected` ; raison et raison d'écart comprises),
  `accept_recipe_suggestion`, `reject_recipe_suggestion` ; une suggestion se modifie avec les outils habituels des
  recettes. Routes : `GET /api/food/recipes?state=`, `GET /api/food/recipes/suggested/count`, `POST /api/food/recipes/{id}/accept`,
  `POST /api/food/recipes/{id}/reject`, `DELETE /api/food/recipes/{id}/suggestion` (suggestion ou recette écartée seulement).
- L'API ne porte pas de consignes pour Claude en dehors des descriptions de ses outils : celles de `get_food_needs`,
  de `create_recipe` et de l'outil de suggestion disent de lire les besoins avant de suggérer, de créer ou de planifier
  une recette, de n'utiliser que les aliments de la bibliothèque dans une suggestion, et de signaler un ingrédient
  manquant dans la discussion. `create_recipe` reste pour une recette que l'utilisateur dicte ou demande d'ajouter telle
  quelle.

## Conséquences

- Nouvelles tables du module Alimentation (schéma `food`, filtrées par foyer, profils et aliments du foyer vérifiés par
  clés composites) : `need_rules`, `need_entries` (essais, aliment facultatif, et changements de palier),
  `needs_notes` (notes de profil et habitudes du foyer), `kitchen_equipment` ; routes `/api/food/needs/*`. La recette gagne un état, la raison, la date, les profils et la raison
  d'écart. Migration additive : les recettes existantes passent « Dans la bibliothèque ». Pas de nouveau volume.
- Le contrat de lecture de l'Alimentation publie les besoins et la cuisine du foyer pour le futur semainier, et ne
  publie que les recettes de la bibliothèque.
- L'[ADR 0009](0009-modular-monolith-and-planning-core.md) (§ 8) ne fait plus publier les contraintes alimentaires par
  la Santé.
- Livraison en deux lots après validation de la maquette : (1) page Besoins et ses outils, puis remplissage avec
  l'utilisateur par Claude ; (2) recettes suggérées et leurs outils.
