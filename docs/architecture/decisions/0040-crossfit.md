# ADR 0040 — CrossFit : bibliothèque de mouvements, glossaire et séances WOD

Statut : accepté, 2026-12-20 (cadrage mené avec l'utilisateur ; maquette du lot 1 validée le même jour). Lot 1 livré en code le 2026-12-20 ; lot 2 (maquette validée le 2026-12-20) livré en code le même jour.
Étend l'[ADR 0028](0028-exercises-by-muscle.md) (fiche d'exercice, photos, lien vidéo, exercices communs) et
l'[ADR 0036](0036-sport-in-planner.md) (séances faites, notes, charges, résultats).

## Contexte

L'utilisateur s'entraîne au CrossFit. Il veut apprendre les termes et acronymes (T2B, DU, WOD, AMRAP…), voir et travailler
chaque mouvement avec photos, description et vidéo, puis noter pour chaque séance les mouvements faits pendant le WOD,
idéalement à partir d'une photo du tableau de sa salle.

Les 876 exercices communs de l'ADR 0028 couvrent la musculation mais pas les mouvements propres au CrossFit (thruster,
kipping, double-under, wall ball, muscle-up, snatch et clean complexes…). Il n'existe pas de base ouverte complète de ces
mouvements, et l'API n'appelle jamais d'IA ni de source externe sans ADR.

## Décisions (cadrage)

1. **Source** : Claude rédige les fiches (nom français et anglais, acronymes, consignes, erreurs fréquentes, mises à
   l'échelle, muscles) et ajoute photos et vidéo par URL libres de droits ou en simple lien, avec les outils MCP existants
   (`create_exercise`, `add_exercise_photo_from_url`, `update_exercise`). Les droits des médias restent à vérifier mouvement
   par mouvement ; un lien vidéo n'est jamais copié.
2. **Fiche** : les mouvements CrossFit sont des exercices de l'ADR 0028 (mêmes champs) avec un type « CrossFit », jusqu'à 8
   **acronymes / alias** de 30 caractères cherchés comme le nom (`aliases`), un **standard Rx** et une **mise à l'échelle** en
   texte (500 caractères) ; matériel ajouté : anneaux, corde à sauter, box, rameur, vélo d'assaut, corde à grimper, sac de sable.
3. **Glossaire** : un onglet « Glossaire CrossFit » de la page Exercices, texte fixe changé par PR (acronymes des mouvements et des formats : WOD, AMRAP, EMOM, For Time,
   Tabata, Rx, scaled, time cap, RM…), cherchable, chaque entrée renvoyant à la fiche du mouvement quand il existe.
4. **Séance WOD** (lot 2, livré : tables `sport_session_wods` et `sport_session_wod_movements`, `PUT` et `DELETE /api/sport/sessions/{id}/wod`, outils `set_sport_session_wod` et `clear_sport_session_wod` ; le score ne prend que les champs de son format ; comparé au dernier WOD du même nom, sans tenir compte de la casse, seulement si même format et même Rx ou scaled) : une séance de sport de type CrossFit porte un **format** (AMRAP, EMOM, For Time, Tabata, Force,
   autre), un time cap, une liste ordonnée de **mouvements** (exercice de la bibliothèque, répétitions, charge, Rx ou
   scaled) et un **score** (temps, tours + répétitions, charge maximale). Elle est liée aux séances de sport existantes
   (planifiée, validée par Garmin).
5. **Photo du tableau** : l'API ne lit pas l'image. L'utilisateur l'envoie à Claude dans la conversation ; Claude lit le
   tableau et crée la séance WOD par un outil MCP ; la photo est gardée en pièce jointe de la séance (volume de photos de
   séance existant, aucun nouveau stockage prévu).

## Lots

1. **Bibliothèque** : alias/acronymes sur les exercices, étiquette CrossFit, page Glossaire ; Claude remplit ~150 mouvements
   (propositions de l'ADR 0028 à accepter). Maquette d'abord.
2. **Séances WOD** : format, mouvements, score, outils MCP, photo du tableau. Maquette d'abord.

## Hors périmètre

OCR ou IA dans l'API, import automatique depuis un site CrossFit, classement/leaderboard, programmation par l'app.
