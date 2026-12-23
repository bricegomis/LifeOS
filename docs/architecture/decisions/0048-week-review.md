# ADR 0048 — Bilan de la semaine

Statut : accepté, maquette validée et code livré le 2026-12-23. Étend l'[ADR 0035](0035-meal-planner.md) (semainier).

## Contexte

L'utilisateur veut voir sa semaine sur une seule page (sport, sommeil, repas, tâches), avec un commentaire de Claude, avant de
préparer la suivante. Une tâche planifiée de Claude, le dimanche matin, propose déjà les repas et les séances.

## Décision

- Un onglet **Bilan** dans le Semainier (`/planning/review`), une semaine du lundi au dimanche, les semaines passées relisibles.
- Les chiffres sont **calculés à la lecture** et comparés à la semaine d'avant, sans note ni jugement : sport (séances faites par
  sport, séances prévues faites), sommeil et récupération de Garmin, repas prévus et notés « Pas pris », todos et routines faits.
  Le Planning lit les contrats publiés du Sport, de la Santé et des Tâches. Un usage coupé n'a pas de carte (ADR 0044).
- **Le mot de Claude** : texte libre écrit par l'outil `set_week_review_comment`, après lecture de `get_week_review`. L'API
  n'appelle aucun fournisseur d'IA. La tâche planifiée du dimanche l'écrit avant ses propositions ; il couvre alors la semaine
  jusqu'au samedi.
- **Mon ressenti** : un champ libre par semaine, que Claude lit.
- Commentaire et ressenti sont **privés au compte** (le sommeil en fait partie) : table `planning.week_reviews`, un par foyer,
  compte et lundi.
- **Pas de budget** tant que la banque n'est pas importée automatiquement.
