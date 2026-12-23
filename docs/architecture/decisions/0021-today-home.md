# ADR 0021 — Accueil « Aujourd'hui » : ce qu'il reste à cocher dans la journée

Statut : accepté, 2026-11-26 ; page refaite en cartes le 2026-12-23 (maquette « version A » validée par l'utilisateur, qui
trouvait la page fouillie), avec un seul onglet pour la journée sur téléphone. Premier point de « En attendant le semainier » dans la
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

La page **Aujourd'hui** (`/today`, l'accueil) est la même sur téléphone et sur ordinateur. Chaque sorte de chose a **sa carte,
toujours à la même place** ; une ligne ne porte qu'un détail utile, et ni étiquette de module ni point de couleur.

En haut : la date en titre, un anneau d'avancement avec « Encore n choses à faire », et la nuit (« 7 h 12 »), qui ouvre la page
Sommeil. Un avertissement n'apparaît que si Garmin attend un code ou ne répond plus.

### Les cartes, dans l'ordre du téléphone

1. **Prochain repas** (voir plus bas).
2. **À rattraper** : les séances du semainier restées à valider (« Course de mardi, c'est fait ? », Non / Oui,
   [ADR 0036](0036-sport-in-planner.md)), puis les todos et routines du foyer dont l'échéance est passée. Absente s'il n'y a rien.
3. **À faire** : les todos et routines du foyer du jour, dans l'ordre de la journée. Le détail est l'heure ou le moment, sinon
   l'avancement de la checklist, la durée ou le projet. Les todos sans échéance et ceux des jours suivants restent sur la page Tâches.
4. **Bouger** : les séances prévues aujourd'hui, les routines sportives prévues, puis un anneau par défi actif.
5. **Compléments** : une pastille par complément actif (hors pause de cure). « À prendre » réunit ceux du moment, ceux d'avant et
   ceux « au choix » ; « Ce midi » et « Ce soir » attendent leur heure dans leur groupe.
6. **Ma semaine** : les objectifs de la semaine, une barre chacun.
7. **Fait aujourd'hui (n)**, replié.

Sur ordinateur, deux colonnes : À rattraper, À faire, Compléments et Fait à gauche ; repas, Bouger et Ma semaine à droite.
Une carte vide n'est pas affichée ; « À faire » dit « Plus rien à faire ici » une fois tout coché. Les titres À faire, Bouger,
Compléments et Ma semaine ouvrent la page du module. Les pas, le stress, le détail de la nuit et l'heure de la synchro Garmin
ne sont plus sur l'accueil : ils restent dans Santé et Sport.

### Prochain repas (demande de l'utilisateur, 2026-12-23)

- Les repas du semainier ([ADR 0035](0035-meal-planner.md)) ne sont pas dans la liste à cocher : un repas prévu compte comme pris.
- La carte montre le repas du moment, sinon le **prochain**, demain compris, pour savoir quoi préparer : son premier élément en
  grand, le reste en dessous. « **Les autres repas** » déplie ceux du jour et du lendemain.
- Toucher un repas ouvre sa **fenêtre de modification** sur place, pas le Semainier. « **Pas pris** » y note un repas du jour ou
  passé qui a été sauté ; « Finalement pris » l'annule.

### Cocher depuis l'accueil

- Todo, routine du foyer : une case. Le message qui suit propose « Annuler ». « ⋯ » (ou un appui long) reporte un todo ou saute
  une routine cette fois.
- Complément : toucher la pastille le coche ou le décoche. « **Tout cocher** » coche un groupe, avec un seul « Annuler ». Une
  pastille cochée reste à sa place jusqu'à la prochaine ouverture, pour que rien ne bouge sous le doigt.
- Séance prévue : « Faite ». Routine sportive : un bouton **Démarrer** (ou **Continuer** si un passage est en cours) ouvre le mode
  guidé, toucher son nom ouvre sa page. Elle est faite quand un passage est terminé.
- Défi : « +n » refait la dernière série du jour ; toucher l'anneau propose une autre quantité ou retire la dernière série. L'anneau
  reste affiché une fois l'objectif atteint.

Une coche appelle le même endpoint que la page du module ; l'accueil n'a ni table ni endpoint
à lui.

### Fait aujourd'hui

Ce qui est fait aujourd'hui va dans « Fait aujourd'hui (n) ». On peut l'ouvrir et toucher un élément pour le remettre à faire :
rouvrir le todo, retirer le passage du jour de la routine du foyer, décocher le complément, retirer la dernière série du défi,
annuler « Faite » d'une séance. Une routine sportive finie et les séances de la montre, prévues ou non, y sont aussi, et ouvrent
leur page : c'est là qu'elles se modifient.

## Conséquences

- La santé est privée au compte : l'accueil lit les compléments du compte connecté, comme la
  page Santé ; rien n'est exposé à un autre membre du foyer.
- Le futur widget iPhone « à faire aujourd'hui » (étape 6) affichera la même liste.
- « Maintenant » ([ADR 0024](0024-iphone-web-app.md)), qui répétait presque tout, disparaît ; `/now` mène à `/today` pour les
  notifications déjà envoyées.
