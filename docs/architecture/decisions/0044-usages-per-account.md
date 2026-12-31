# ADR 0044 — Usages choisis par compte

Statut : accepté, 2026-12-22. Cadrage et maquette cliquable
[« Maquette choix des usages LifeOS »](https://claude.ai/artifact/TbK61h28QtwEJksRsGgo1m) validée le même jour ; livré
le même jour (migration `AccountUsages`). Modifie l'[ADR 0023](0023-navigation-and-day.md) (onglets du téléphone).

## Contexte

LifeOS a dix domaines, tous affichés. Une personne qui n'en utilise qu'une partie doit pouvoir masquer les autres, et
choisir dès sa première connexion.

## Décision

### Les usages

- Dix usages, activables un par un : Semainier, Tâches, Budget, Alimentation, Sport, Santé, Livres et BD,
  Films et séries, Jeux de société, Jeux vidéo. Aujourd'hui, Notifications et Paramètres restent toujours.
- Le Semainier contient des repas, des séances et des tâches ([ADR 0050](0050-tasks-and-events-in-planner.md)) : il est indisponible si l'Alimentation, le Sport **et** les Tâches sont
  désactivés. Sinon, il montre la part de ceux qui sont activés.
- Au moins un usage reste activé.
- Le réglage est **propre à chaque compte**. Les profils du foyer (enfants) ne sont pas concernés.
- On enregistre les usages **désactivés** : un nouveau module est donc activé par défaut.

### Choix à la première connexion

- L'écran « Que veux-tu faire avec LifeOS ? » s'affiche tant que le compte n'a pas choisi, tout coché.
- Les comptes existants le voient une fois, à leur prochaine ouverture.
- Le choix se change ensuite dans Paramètres, nouveau groupe **Usages**.

### Effet d'un usage désactivé

Rien n'est supprimé ; réactiver retrouve tout.

- **Navigation** : menu, onglets, feuille « Plus », puces, palette Ctrl K, saisie rapide, astuces de l'assistant.
  Une adresse directe affiche « Cet usage est désactivé » avec un bouton « Activer ».
- **Journée** : accueil, notifications et résumés, « À traiter », la cloche.
- **Liens entre modules** : le Semainier, le flux .ics et le calendrier Outlook n'affichent plus sa part ; le Budget
  n'affiche plus le coût des compléments si la Santé est désactivée. Le flux et Outlook, partagés par le foyer,
  suivent le compte propriétaire.
- **Claude** : `get_household` donne les usages désactivés, et les outils de proposition et de suggestion d'un usage
  désactivé refusent avec un message qui le dit.
- **Imports** : la synchronisation Garmin continue (elle nourrit le Sport et le sommeil de la Santé). Sport désactivé
  et Santé activée, la page Garmin reste accessible depuis la page Sommeil.

### Onglets du téléphone

« Aujourd'hui », puis les trois premiers usages activés parmi Semainier, Tâches, Sport, Alimentation, Santé, Budget,
puis « Plus » avec le reste. Tout activé, la barre est celle d'aujourd'hui.

### Architecture

Le réglage appartient aux foyers et comptes (`/api/households/...`, ADR 0031), pas aux modules. Aucun module métier ne
le lit : la navigation, les Rappels, le flux de calendrier et le serveur MCP l'appliquent en bordure (ADR 0009).

Les identifiants des usages sont `planning`, `tasks`, `budget`, `food`, `sport`, `health`, `reading`, `screen`,
`games`, `video-games` (`Domain/Households/Usages`). Le compte les enregistre (`households.users` :
`disabled_usages`, `usages_chosen_at`) ; `GET` et `PUT /api/households/usages` les lisent et les changent. L'application
web garde la dernière réponse sur l'appareil, pour le menu sans réseau, et l'efface à la déconnexion.
