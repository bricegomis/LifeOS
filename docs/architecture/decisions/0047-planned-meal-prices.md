# ADR 0047 — Prix des repas prévus : calculé avec les prix notés, sinon estimé par Claude

Statut : accepté, 2026-12-23. Maquette validée le même jour (canevas « Maquette prix des repas LifeOS ») et livré en code le même
jour. Complète l'[ADR 0035](0035-meal-planner.md) (repas planifiés, jusque-là sans quantité), l'[ADR 0010](0010-simplified-food-module.md)
(prix et coût des recettes) et l'[ADR 0020](0020-budget-module.md) (enveloppe des courses). Modifié par l'[ADR 0049](0049-meals-dishes-and-weighed-foods.md) : une recette prévue est un plat, dont le repas mange
une part ; les portions disparaissent.

## Contexte

L'utilisateur veut savoir ce que coûtent les repas de la semaine. L'appli connaît une partie des prix, et ceux-ci dépendent de ce
qu'il achète vraiment : une boîte de sardines bio de Biocoop n'a pas le prix d'un premier prix. Son but est que l'appli finisse
par avoir **tous** les prix et des repas précis en aliments et en quantités. En attendant, un repas mêle des aliments chiffrables
et du texte libre : il faut un mélange, sans faire passer une estimation pour un calcul.

## Décision

### Quantité mangée

Un élément de repas prend une **quantité facultative**, ce qui est mangé à ce repas par tous les présents :

- d'un aliment, en g, ml ou pièce ;
- d'un plat, en part du plat entier (ADR 0049) ;
- un texte libre ou « À choisir » n'en a pas.

Claude la remplit quand il propose, avec le coefficient de portion des profils ; l'utilisateur la corrige dans la fenêtre du repas.

### Prix d'un élément

Dans cet ordre :

1. **Calculé** : quantité × prix de référence de l'aliment, ou, pour un plat, de chacun de ses ingrédients ramenés à la
   part mangée. Un plat dont un ingrédient n'a pas de prix n'est pas calculé : une somme partielle passerait pour le
   prix. Les aliments sans prix sont nommés, pour que l'utilisateur les complète.
2. **Estimé par Claude** : un montant en euros et ce qu'il compte (« environ 80 g cru »), donnés par Claude dans la conversation.
   Il laisse la place au calcul dès que celui-ci devient possible, et disparaît quand l'utilisateur change l'élément.
3. **Sans prix**.

Le prix compte **ce qui est mangé**, pas le paquet entier. Masse, volume et pièces ne sont jamais convertis entre eux : un aliment
mesuré en grammes et vendu à la pièce reste sans prix calculé.

### Prix de référence d'un aliment

- Sur la fiche d'un aliment, « Mon prix de référence » désigne **un produit dans un magasin** où il a un prix : ce que
  l'utilisateur achète d'habitude. Un seul par aliment ; c'est son dernier prix noté qui compte.
- Sans choix, ou si ce prix n'est pas dans la bonne unité, LifeOS prend le **dernier prix noté** de l'aliment dans cette unité.
- La marque part quand le produit est archivé, change d'aliment ou perd son dernier prix dans ce magasin.
- Claude ne la pose que si l'utilisateur dit ce qu'il achète d'habitude.

La fourchette du coût d'une recette (ADR 0010) ne change pas : elle montre l'écart possible, le repas montre un prix.

### Rien n'est stocké de calculé

Le prix se calcule à la lecture, aux prix **d'aujourd'hui** : corriger un prix corrige toutes les semaines, passées comprises.
Seules la quantité et l'estimation de Claude sont gardées. L'ingrédient recopié d'une recette garde l'identifiant de son aliment ;
les repas planifiés avant cet ADR ne l'ont pas et prennent la recette telle qu'elle est aujourd'hui.

### Où il s'affiche

- **Semainier** : le prix de chaque repas, le total du jour et celui de la semaine avec sa part calculée, sa part estimée et le
  nombre de repas sans prix complet. « environ » dès qu'une estimation ou un élément sans prix entre dans le total. Un repas
  proposé compte dans ce qui est affiché.
- **Fenêtre d'un repas** : le prix de chaque élément, d'où il vient, et le total, mis à jour pendant la saisie. « Préciser
  l'aliment et la quantité » change un texte libre en aliment choisi par l'utilisateur, jamais rapproché par le nom.
- **Budget** : une enveloppe peut afficher, si l'utilisateur coche la case, le prix des repas acceptés de la semaine en cours et
  de la suivante. C'est une information : le prévu de l'enveloppe reste le montant saisi, car les courses comptent aussi l'hygiène
  et les produits ménagers. Rien n'est reconnu au nom « Courses ».

### Frontières

L'Alimentation calcule (`MealCostCalculator`, `ReferencePrice`) et publie le prix par `MealContentContract` ; le Planning le montre
avec ses repas ; le Budget lit les totaux par `PlanningReadContract`. L'API n'appelle aucune IA : l'estimation arrive par les outils
de Claude (`propose_meals`, `update_planned_meal`).

## Hors périmètre

- Prix du panier (paquets entiers à acheter), stock et liste de courses.
- Prix d'un repas au restaurant : « Rien à prévoir » reste sans prix.
- Historique du prix d'un repas passé tel qu'il était ce jour-là.
