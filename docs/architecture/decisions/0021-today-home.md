# ADR 0021 — Accueil « Aujourd'hui » : ce qu'il reste à cocher dans la journée

Statut : accepté, 2026-11-26 ; rangement par moment de la journée depuis le 2026-11-28
([ADR 0023](0023-navigation-and-day.md)). Premier point de « En attendant le semainier » dans la
[roadmap](../../01-roadmap.md). Maquette validée le 2026-11-26 (canevas des maquettes,
« Aujourd'hui — ordinateur » et « Aujourd'hui — smartphone ») ; livré en code le même jour.
Applique l'[ADR 0009](0009-modular-monolith-and-planning-core.md) (l'accueil lit les modules
par leurs endpoints publiés, sans importer leur code) et l'[ADR 0016](0016-angular-material-ui-kit.md) (UI kit).

## Contexte

Sur téléphone, l'usage quotidien passe par plusieurs pages : les tâches du jour, les routines
sportives, les défis, les compléments. L'utilisateur veut un seul écran, ouvert au lancement,
avec tout ce qu'il y a à cocher dans la journée, qui servira aussi au futur widget « à faire
aujourd'hui » de l'app iPhone.

## Décision

La page **Aujourd'hui** (`/today`, l'accueil) montre d'abord **ce qu'il reste à faire**, puis
la nuit et l'énergie.

### À faire, par moment de la journée (ADR 0023)

1. **En retard** : todos ouverts dont l'échéance est passée et routines du foyer dont
   l'échéance ouverte est passée.
2. **Matin**, **Midi**, **Dans la journée**, **Soir** : todos du jour (dans la journée), routines
   du foyer et routines sportives prévues aujourd'hui (dans leur moment, s'il y en a un, sinon
   dans la journée), défis du jour actifs (dans la journée), compléments actifs du jour (hors
   pause de cure) dans leur moment (« au choix » va dans la journée).

Chaque ligne porte le point de couleur de son module. Les todos sans échéance et ceux des jours
suivants restent sur la page Tâches.

### Prochain repas (demande de l'utilisateur, 2026-12-23)

- Les repas du semainier ([ADR 0035](0035-meal-planner.md)) ne sont pas dans la liste à cocher : un repas prévu compte comme pris.
- En haut de la page, une carte montre le repas du moment, sinon le **prochain**, demain compris, pour savoir quoi préparer,
  puis celui d'après (« Ensuite »). Les autres repas du jour sont repliés dessous.
- Toucher un repas ouvre sa **fenêtre de modification** sur place, pas le Semainier. « **Pas pris** » y note un repas du jour ou
  passé qui a été sauté ; « Finalement pris » l'annule.

### Cocher depuis l'accueil

- Todo, routine du foyer, complément : une case. Le message qui suit propose « Annuler ».
- Routine sportive : un bouton **Démarrer** (ou **Continuer** si un passage est en cours) ouvre
  la page de la routine ; les séries se cochent là-bas, comme avant. Elle est faite quand un
  passage est terminé.
- Défi : un bouton **+ Série** ouvre une petite fenêtre avec les valeurs proposées par la page
  Sport et un champ libre. Le défi est fait quand l'objectif du jour est atteint.

Une coche appelle le même endpoint que la page du module ; l'accueil n'a ni table ni endpoint
à lui.

### Fait aujourd'hui

Ce qui est coché aujourd'hui quitte la liste et va dans **« Fait aujourd'hui (n) »**, replié.
On peut l'ouvrir et décocher : rouvrir le todo, retirer le passage du jour de la routine du
foyer, décocher le complément, retirer la dernière série du défi. Une routine sportive faite
se défait sur sa page (supprimer un passage efface ses coches).

En haut : la date, « n à faire, m faits » et une barre d'avancement de la journée.

### Le reste de la page

La nuit tient en une ligne sous le titre (sommeil, Body Battery, HRV), qui ouvre la page Sommeil.
Sur ordinateur, « À faire » à gauche et à droite le détail de la nuit, les séances du jour, les
objectifs de la semaine, les pas et le stress ([ADR 0019](0019-garmin-import.md)) ; sur téléphone,
ces blocs (sans le détail de la nuit) suivent la liste.

## Conséquences

- La santé est privée au compte : l'accueil lit les compléments du compte connecté, comme la
  page Santé ; rien n'est exposé à un autre membre du foyer.
- Le futur widget iPhone « à faire aujourd'hui » (étape 6) affichera la même liste.
- Quand le semainier arrivera, cette page deviendra son accueil et placera ces éléments dans la journée.
