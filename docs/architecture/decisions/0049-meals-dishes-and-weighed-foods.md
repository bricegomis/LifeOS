# ADR 0049 — Repas : des plats et des aliments pesés, sans portions

Statut : accepté, 2026-12-23. Maquette validée le même jour (canevas « Maquette repas sans portions ») et livré en code le même
jour. Modifie l'[ADR 0035](0035-meal-planner.md) (contenu d'un repas), l'[ADR 0047](0047-planned-meal-prices.md) (quantité mangée),
l'[ADR 0010](0010-simplified-food-module.md) et l'[ADR 0030](0030-food-needs-and-suggested-recipes.md) (rendement des recettes),
l'[ADR 0037](0037-planner-calendar-feed.md) et l'[ADR 0038](0038-planner-outlook-sync.md) (texte des repas).

## Contexte

« 1 portion de carottes et panais » ne dit pas combien en mettre dans la casserole. L'utilisateur veut des grammes, des
millilitres et des pièces partout, pouvoir doubler les pancakes du matin, et des repas assez précis pour que l'appli finisse par
connaître tous les prix. Mais un repas éclaté en ingrédients est pénible à lire : dans la semaine comme dans Outlook, il préfère
« lasagnes » à la liste de ce qu'il y a dedans.

## Décision

### Deux sortes de lignes

Un repas liste :

- des **aliments**, chacun avec sa quantité en g, ml ou pièce ;
- des **plats**, qui gardent toujours leur nom ;
- et, comme avant, un **texte libre** ou **« À choisir »**.

Il n'y a plus de portions nulle part. Une quantité est le **total pour tous les présents**, en poids cru sauf aliment noté cuit.
Claude calcule ce total avec le coefficient de portion des profils.

### Le plat

Un plat a un nom et **ses propres ingrédients**, pour le plat entier. Il naît d'une recette, dont il copie les ingrédients, ou
sans recette (un nom et des aliments). Ensuite :

- le changer (ingrédients, quantités, « ÷ 2 », « × 2 ») ne touche jamais la recette, et changer la recette ne touche jamais un
  plat prévu ;
- un ingrédient est un aliment actif de la bibliothèque ; un ingrédient déjà présent reste, même archivé ;
- **un plat peut servir à plusieurs repas**. C'est alors un seul plat : le changer depuis un repas le change pour tous ;
- chaque repas dit la **part** qu'il en mange (un quart, la moitié, les trois quarts, tout ; Claude peut donner une autre part).
  Une part peut rester à préciser ;
- l'appli dit ce qu'il en reste à prévoir, que tout est réparti, ou que les repas prévus dépassent le plat. C'est une
  information : rien n'est bloqué ni ajusté ;
- un repas plus tardif du même plat s'affiche « déjà prêt (cuisiné samedi soir) », sans rien cocher ;
- un plat que plus aucun repas ne mange est supprimé.

Un plat n'est ni un stock ni un reste compté en cuisine : il ne dit que ce qui est prévu.

### La recette

Une recette est un **modèle pour un plat**. Son nombre de portions disparaît ; ses étapes, sa photo et ses avis restent. Sa
nutrition et son coût sont ceux du plat entier.

### Ce qui s'affiche

- Semainier, accueil, listes, Outlook et adresse .ics : **les noms seulement**, avec le nombre pour un aliment à la pièce
  (« Clémentine × 3 »).
- Outlook et .ics : la description dit la part (« Lasagnes (la moitié du plat) ») ; elle ne donne plus les ingrédients ni la
  préparation. La fenêtre du repas et la recette servent à cuisiner.
- Fenêtre du repas : un plat replié montre sa part et son prix ; ouvert, il montre tout ce qu'il faut cuisiner.

### Prix

L'ordre de l'ADR 0047 reste : calculé, estimé par Claude, sans prix. Le prix d'un plat est celui de ses ingrédients, ramené à la
part mangée ; deux repas du même plat ne le comptent donc pas deux fois. Sans part, ou s'il manque un prix, il n'est pas calculé.

### Claude

`propose_meals` et `update_planned_meal` prennent des éléments `dish` : une recette (`recipeId`), un plat déjà prévu (`dishId`) ou
un nom et des ingrédients, avec la part (`share`). `dishRef` relie plusieurs repas d'une même proposition au même plat. Refuser
un des deux repas laisse le plat à l'autre.

## Reprise des repas existants

Chaque recette prévue devient un plat, avec les ingrédients gardés au moment où elle a été prévue et la part que ses portions
représentaient (2 portions d'une recette pour 4 : la moitié). Plus de portions que la recette n'en faisait donne un plat agrandi,
mangé en entier. Sans portions notées, la part reste à préciser. Deux repas qui mangeaient la même recette restent deux plats :
rien ne dit que c'était le même. Le nombre de portions des recettes est perdu.

Un plat dont les ingrédients ne connaissent pas encore leur aliment (repas prévus avant l'ADR 0047) est chiffré sur sa recette
actuelle tant que personne ne le change.

## Conséquences

- Table `food.meal_dishes` ; `food.meal_elements` pointe vers un plat au lieu d'une recette et porte `Share`. Le plat appartient à
  l'Alimentation ; le Semainier dit seulement quels repas le mangent encore.
- La colonne `Servings` des recettes est supprimée, avec les valeurs « par portion » de l'API et des outils de Claude.

## Hors périmètre

Aucune conversion entre g, ml et pièce, aucun stock, aucune liste de courses, aucun ajustement automatique selon les présents.
