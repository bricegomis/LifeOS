# LifeOS — Modèle de l'alimentation

Modèle de l'étape 1, fixé par
[ADR 0010](architecture/decisions/0010-simplified-food-module.md), complété par le classement des aliments
([ADR 0012](architecture/decisions/0012-food-classification.md)), et implémenté dans le
module Alimentation (schéma PostgreSQL `food`). Ce que contient l'application est
résumé dans [PROJECT.md](PROJECT.md).

Le foyer isole toutes les données métier. L'API authentifie (Google, [ADR 0011](architecture/decisions/0011-conversational-assistant-mcp.md)) ;
l'API et PostgreSQL stockent les données.

| Terme | Définition | Exemple |
| --- | --- | --- |
| Aliment | Référence culinaire générique, classée, nutrition et digestion manuelles, sans marque, magasin ni conditionnement. | Emmental râpé ; haricots rouges en conserve égouttés. |
| Recette | Préparation de bibliothèque : ingrédients pour un plat entier, instructions, durée, catégories et image facultatives. | Légumes vapeur ; dhal avec riz. |
| Ingrédient | Ligne de recette : aliment + quantité + unité. Pas un catalogue. | 100 g d'emmental. |
| Avis | Note entière facultative 0..10 et/ou commentaire, par aliment ou recette, et par profil du foyer. | Avis de Léa sur la carotte. |
| Magasin | Lieu d'achat du foyer. | Biocoop Nantes Sud. |
| Produit | Référence commerciale liée à un aliment, avec une contenance obligatoire (masse, volume ou nombre de pièces) ; marque et code-barres facultatifs. | Sachet d'emmental de 400 g d'une marque donnée. |
| Prix observé | Prix d'un produit dans un magasin à une date, saisi à la main, sur une base explicite. Jamais un prix actuel garanti. | 5,95 € le sachet de 400 g, soit 14,875 €/kg. |
| Ticket | Photo d'un ticket de caisse, conservée telle quelle, à traiter ou traitée. | Photo du 11 avril 2026, Biocoop. |
| Besoin | Règle d'un profil du foyer ([ADR 0030](architecture/decisions/0030-food-needs-and-suggested-recipes.md)) : sujet libre, niveau Éviter, Limiter ou Réintroduire, précision facultative. | Gluten : éviter ; Caséine A1 : limiter, préférer chèvre et brebis. |
| Essai | Ligne du journal d'une réintroduction : date, aliment de la bibliothèque (vrai lien) ou plat, portion, verdict Bien passé / Gêne légère / Mal passé, note. | 40 g de lentilles corail en dhal, bien passé. |
| Cuisine du foyer | Matériel que le foyer a ou n'a pas, avec une précision, et habitudes en texte libre. | Four à gaz qui chauffe par le bas ; pas de micro-ondes. |
| Coût de recette | Fourchette minimum–maximum calculée à la lecture, tous magasins confondus. Jamais stockée. | Dhal : de 4,40 € à 7,20 €. |

Un aliment a zéro à plusieurs produits ; chaque produit appartient à un aliment.
Les recettes choisissent des aliments, jamais des marques. Contenance d'un produit,
quantité d'une recette et base nutritionnelle sont trois notions distinctes.
Rien n'est rapproché par nom.

## Classement

Chaque aliment a une **famille** (ce qu'il est, obligatoire) : Légume, Fruit, Céréale
et féculent, Légumineuse, Viande, Poisson et fruits de mer, Œuf, Produit laitier,
Matière grasse, Fruit à coque et graine, Herbe et épice, Condiment et sauce, Produit
sucré, Plat préparé, Dessert, Boisson ou Autre. Facultatifs : ses **rôles** dans l'assiette (Protéine,
Féculent, Légume, Matière grasse, Assaisonnement, Sucré ; plusieurs possibles), sa
**conservation** (Frais, Surgelé, Conserve, Épicerie), ses **mois de saison** et des
**étiquettes** libres du foyer.

Le tofu est une légumineuse de rôle Protéine ; les lentilles ont les rôles Protéine
et Féculent. Une soupe de légumes est un plat préparé de rôle Légume, pas un légume. Aucun mois coché : l'aliment n'est pas saisonnier. « De saison »,
« Toute l'année » ou « Hors saison » se calcule à la lecture pour le mois en cours ;
rien n'est masqué. Un surgelé est un aliment distinct (pas de stock). Le classement
n'entre pas dans « À compléter ».

## Nutrition manuelle

Base nutritionnelle, calories, protéines, glucides, lipides, fibres, FODMAP
(bas, modéré, élevé) et NOVA (1 à 4) peuvent être vides. L'aliment reste
**À compléter** tant qu'un de ces huit champs manque. Zéro est une valeur valide.
Les notes digestives et l'image sont facultatives et n'entrent pas dans la complétion.
Aucune recommandation médicale.

Une recette donne la nutrition du plat entier : somme des `quantité de l'ingrédient × valeur de l'aliment`.
Une valeur inconnue reste inconnue et rend le total incomplet.

## Avis

Un avis par profil et par aliment ou recette, modifiable et supprimable. Zéro est
une vraie note, distincte de « non noté ». L'avis d'une recette est indépendant des
avis de ses aliments ; aucune moyenne ni score n'est calculé.

## Tickets

Un ticket est une photo déposée depuis l'application. Il porte sa date de dépôt, un
magasin et une date d'achat facultatifs, et un état : à traiter ou traité. Le
déposer ne crée ni produit, ni prix ; rien n'est lu automatiquement. Les prix sont
saisis à la main sur ordinateur, en regardant la photo.

## Prix et coût de recette

Un produit n'existe que complet : sa contenance est obligatoire, donc tout prix
relevé se ramène à un prix au kilo, au litre ou à la pièce. Un prix observé fige
cette base au moment du relevé. Aucune densité, masse de pièce ou poids égoutté
n'est inventé.

Coût d'une recette : pour chaque ingrédient, le dernier prix relevé de chaque couple
produit/magasin de l'aliment, sur une base comparable avec l'unité de l'ingrédient.
Le moins cher donne le minimum, le plus cher le maximum ; la recette additionne les
minimums d'un côté, les maximums de l'autre. Un ingrédient sans prix comparable
reste inconnu et rend les deux totaux incomplets. La fourchette ne reflète que les
produits enregistrés : n'enregistrer que des produits bio donne un minimum bio.
Le calcul est informatif : il ne choisit jamais un produit pour la recette.

Prix de référence ([ADR 0047](architecture/decisions/0047-planned-meal-prices.md)) : un aliment a au plus un produit habituel, dans un
magasin où ce produit a un prix. Il sert aux repas planifiés ; sans lui, c'est le dernier prix noté dans l'unité voulue.

## Besoins

Chaque profil du foyer a des règles (un sujet une fois par profil) et des notes ; le foyer a son matériel et ses
habitudes ([ADR 0030](architecture/decisions/0030-food-needs-and-suggested-recipes.md)). Ce ne sont pas des données de
santé privées : le foyer les partage et le contrat de lecture de l'Alimentation les publie au futur semainier. Une règle
à réintroduire a un palier actuel (portion et rythme, en texte) ; changer de palier écrit l'ancien et le nouveau dans
son journal, à côté des essais. Le bilan du palier compte tous les essais tant que le premier palier dure, puis ceux du
jour du dernier changement et après. Un essai relié à un aliment apparaît sur la fiche de l'aliment ; l'aliment est
choisi, jamais déduit du texte, et un aliment relié à un essai s'archive, il ne se supprime pas. Rien ne vérifie une
recette contre les besoins : Claude les lit et raisonne.

Une recette est **dans la bibliothèque** (toutes celles qu'on crée), **suggérée** par Claude ou **écartée**. Une
suggestion est une recette complète faite des seuls aliments actifs du foyer, avec la raison de Claude, sa date et les
profils pour qui elle est pensée ; elle se modifie comme toute recette, puis s'accepte (elle rejoint la bibliothèque et
garde la mention de Claude) ou s'écarte avec une raison facultative, que Claude relit pour ne pas reproposer la même
idée. Seule une recette de la bibliothèque reçoit des avis, s'archive et sort dans le contrat de lecture ; une
suggestion ou une recette écartée se supprime.

## Repas planifiés

[ADR 0035](architecture/decisions/0035-meal-planner.md). Le module Planning (schéma `planning`) porte les repas planifiés
(`meals`), les propositions de Claude (`proposals`) et les règles du semainier (`planner_rules`, texte libre) ; l'Alimentation
porte le contenu d'un repas (`food.meal_contents`, `food.meal_elements`) et le publie au Planning par son contrat
`MealContentContract`. Un repas proposé est une ligne de `meals` rattachée à sa proposition, avec sa décision.

Les tâches montrées dans la semaine ([ADR 0050](architecture/decisions/0050-tasks-and-events-in-planner.md)) restent dans le module Tâches : le Planning les lit par
`TaskReadContract` et n'en garde aucune copie. Un todo n'a qu'une date ; le déplacer la change. `IsPrivate`, sur un todo ou une
routine, n'écrit que « Occupé » dans les calendriers.

Statut des jours ([ADR 0039](architecture/decisions/0039-planner-workdays.md)) : `workdays`, un statut par profil du foyer et
par jour (`office`, `remote`, `travel`, `off`) avec une note facultative ; lu par Claude avant de proposer, montré pour le
profil principal sur la page Semainier ; l'application n'en déduit rien et ne retire aucune séance ni aucun repas.

Bilan de la semaine ([ADR 0048](architecture/decisions/0048-week-review.md)) : `week_reviews`, un par foyer, compte et lundi : le
ressenti de l’utilisateur et le commentaire de Claude. Les chiffres ne sont pas stockés.

Un repas planifié a une date, un moment (petit-déjeuner, midi, soir ; au plus un repas par date et par moment), une
heure de début et une durée (par défaut 8 h, 12 h 30 ou 18 h 30 et 1 h ; entre 6 h et 21 h, par pas de 15 minutes ;
l'heure décide du moment, et déplacer un repas sur un moment pris échange les deux repas), un
lieu (Maison, Travail, À emporter), les profils présents, une note, et un à plusieurs **éléments**, ou l'état « Rien à
prévoir ». Un repas du plan compte comme pris ; l'utilisateur peut le noter « pas pris » dans sa fenêtre, à partir de son jour (le déplacer à un autre jour l'oublie). Un élément a un rôle facultatif (rôles des aliments) et un contenu : un **plat** ou un aliment, par un
vrai lien du foyer ; un texte libre ; ou « À choisir » avec une indication. La marque « Déjà prêt » dit qu'il n'y a qu'à réchauffer ou sortir (batch, restes).
Un aliment porte la **quantité mangée** (g, ml, pièce) par tous les présents, que Claude calcule avec leur coefficient de portion.
Un **plat** ([ADR 0049](architecture/decisions/0049-meals-dishes-and-weighed-foods.md)) a un nom et ses ingrédients pour le plat entier, copiés
d'une recette de la bibliothèque (jamais suggérée ni écartée) ou composés d'aliments ; plusieurs repas peuvent manger le même plat,
chacun une **part** (au-dessus de 0, jusqu'à 1, ou à préciser). Changer un plat le change pour tous ses repas, jamais la recette ; un
plat que plus aucun repas ne mange disparaît. Le prix de l'élément est alors calculé à la lecture ; à défaut, il vient d'une **estimation** de
Claude (montant et précision), sinon il est inconnu ([ADR 0047](architecture/decisions/0047-planned-meal-prices.md)). Modifier une recette ne réécrit jamais un repas planifié ; un aliment ou une recette archivés gardent leurs
plats et repas. Une proposition de Claude se décide repas par repas : accepté (il remplace le repas prévu), refusé avec une
raison facultative (le repas prévu reste) ou en attente ; un repas proposé dont le jour est passé expire. Ni stock, ni
liste de courses.
