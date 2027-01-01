# ADR 0051 — Prêt à partir : sacs à préparer et fiches à imprimer

Statut : accepté et livré en code le 2027-01-01 (maquette
[« Maquette Prêt à partir LifeOS »](https://claude.ai/artifact/VcbvZcGMzztJ76g8vxDTX7) et PDF d'exemple validés le même jour).
Complète l'[ADR 0017](0017-tasks-module.md) (module Tâches).

## Contexte

Les mêmes sacs se préparent chaque semaine : piscine, sport, travail. Une checklist de todo ne convient pas : elle se
termine avec son todo. Il faut des listes qui resservent, à cocher sur l'iPhone ou à garder imprimées et plastifiées
près du sac.

## Décision

### Les sacs

- Un **sac** (`Bag`, tables `tasks.bags` et `tasks.bag_items`) appartient au foyer : nom (40 caractères, il s'imprime), icône et
  couleur choisies dans deux listes fixes, éléments ordonnés, dont certains **en option**. 50 éléments au plus, options comprises.
- **Préparer** : chaque élément se coche d'un geste ; « Réinitialiser » décoche tout. Les coches sont sur le serveur, communes au
  téléphone et à l'ordinateur ; le réseau est nécessaire. Les options ne comptent pas dans « 3 sur 6 dans le sac ».
- Un sac se duplique et s'archive ; il ne se supprime pas.
- Pas d'échéance, de rappel ni de lien avec les todos ou le semainier.
- Trois sacs (piscine, sport, travail) sont créés une fois par la migration dans les foyers existants.

### Les fiches

- `POST /api/tasks/bag-cards` rend un PDF des listes **telles qu'elles sont**. Il n'est **jamais stocké** : pas de volume.
- A4 portrait, dix fiches au format carte bancaire (54 × 85,6 mm) couchées au milieu de la page, traits de découpe en pointillés. Les
  quatre fiches A6 prévues au départ étaient trop grandes à l'usage. Chaque page de rectos est suivie de ses versos, **colonnes
  inversées**, pour une impression recto verso sur le **bord long**, à 100 %.
- Recto : bandeau de couleur, icône, nom, cases à cocher, options encadrées. Verso : couleur, grande icône, nom. Une fiche
  vierge a des lignes à remplir et un verso blanc avec contour.
- Une liste trop longue passe de 6 à 5,25 puis 4,5 mm par ligne ; au-delà, elle continue sur d'autres fiches numérotées (1/2, 2/2).
  Un élément n'est jamais coupé ; les options restent ensemble quand elles tiennent sur une fiche.
- La mise en page (`BagCardLayout`, Application) est calculée à part du dessin (`BagCardsPdf`, Infrastructure), pour être testée.

### « À réimprimer »

À la génération, le sac garde une empreinte de ce qui est imprimé : nom, icône, couleur, éléments, options, ordre. Un sac est
« À imprimer » (jamais généré), « À réimprimer » (empreinte différente) ou « Fiche à jour ». Annuler une modification le remet à
jour ; une coche ne change rien. LifeOS sait que le PDF a été généré, pas qu'il a été imprimé.

### Claude

Dix outils : `list_bags`, `get_bag`, `create_bag`, `update_bag`, `duplicate_bag`, `archive_bag`, `add_bag_item`, `update_bag_item`,
`remove_bag_item`, `reset_bag`. Le PDF se génère dans l'application.

## Choix techniques

- **PDFsharp 6.2.4**, sous licence MIT, version figée : les versions suivantes sont passées sous AGPL. Ne pas la monter sans revoir la licence.
- La police Inter (licence OFL, caractères latins) est embarquée, car le conteneur n'en a aucune. Un emoji n'est pas imprimé ; une lettre
  accentuée absente perd son accent.
- Les icônes sont les Material Symbols pleines de l'application ; les couleurs sont les jetons `--lo-bag-*` du thème. Une icône ou une
  couleur nouvelle s'ajoute dans `Bag`, `BagCardsPdf` (et `BagIconPaths`), `bag-rules.ts`, `icons.ts` et `theme.scss`.
