# ADR 0039 — Statut des jours dans le semainier (télétravail, bureau, déplacement, congé)

Statut : accepté, 2026-12-20 ; livré en code le 2026-12-20. Cadrage mené avec l'utilisateur le 2026-12-20 ; maquette validée
le même jour (canevas « LifeOS — Maquettes », planches « Statut des jours — semainier (ordinateur) » et « — (téléphone) »).
Complète l'[ADR 0035](0035-meal-planner.md) (repas planifiés, règles du semainier) et l'[ADR 0036](0036-sport-in-planner.md)
(séances prévues).

## Contexte

Les jours de télétravail étaient écrits en texte libre dans les « règles du semainier ». Ces règles sont globales : il fallait
les nettoyer à la main chaque semaine, Claude devait les interpréter, et les séances « Vélo taf » du jeudi restaient prévues
un jour où l'utilisateur ne va pas au bureau.

## Décision

- **Un statut par jour et par profil** : `office` (au bureau), `remote` (télétravail), `travel` (en déplacement) ou `off`
  (congé), avec une note facultative (200 caractères). Table `planning.workdays` du module Planning : foyer, profil du foyer
  (clé composée), jour, statut, note ; un seul statut par profil et par jour (le remplacer garde la ligne). Aucun jour noté =
  rien à dire. Pas de récurrence : Claude ou l'utilisateur posent les jours.
- **Page Semainier** : seul le statut du profil principal est montré et modifié. Sur ordinateur, une pastille sous la date
  (icône et libellé, la note au survol) ou « + Statut » ; sur téléphone, une icône sous le jour de la bande et la pastille
  (ou « Statut du jour ») au-dessus du jour. Une fenêtre choisit le statut, la note, et « Retirer le statut ». La colonne d'un
  jour hors du bureau (télétravail, déplacement, congé) est légèrement teintée.
- **Rien n'est déduit ni supprimé par l'application.** LifeOS ne reconnaît pas un « Vélo taf » (ce n'est qu'une note de
  séance, et l'appariement par nom est exclu) et ne signale aucun conflit. Claude, lors de son passage quotidien, lit les
  statuts et propose de retirer ou déplacer ce qui ne colle plus ; l'utilisateur décide. Le lieu d'un repas n'est pas changé.
- **API** (ADR 0031) : `GET /api/planning/workdays?from&to[&profileId]` (62 jours au plus), `PUT /api/planning/workdays`
  (jour, statut, note, profil facultatif, principal par défaut ; crée ou remplace), `DELETE /api/planning/workdays/{id}`.
  `PlannedMealDto` et `PlannedSessionDto` portent `workday`, le statut de leur jour (profil principal pour un repas, profil de
  la séance pour une séance).
- **Outils de Claude** : `get_workdays`, `set_workday`, `clear_workday` ; `get_planned_meals` et `get_planned_sessions`
  donnent `workday` ; les descriptions de `propose_meals` et `propose_sport_sessions` disent de lire `get_workdays` (un jour de
  télétravail, le midi est à la maison ; pas de vélo pour aller au travail un jour de télétravail, de déplacement ou de congé).
- Les règles du semainier restent telles quelles ; l'utilisateur peut y retirer les jours de télétravail écrits à la main.
- Ni Outlook (ADR 0038), ni l'adresse .ics (ADR 0037), ni l'accueil ne montrent le statut.

## Conséquences

- Une source sûre et datée remplace une phrase à interpréter ; Claude n'a plus à nettoyer les règles.
- Un statut par profil en base, mais l'interface ne montre que le profil principal ; les autres profils passent par Claude.
- Si un jour l'application doit signaler les conflits elle-même, il faudra un repère explicite sur les séances (par exemple
  « trajet domicile-travail »), pas une lecture de leur note.
