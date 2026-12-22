# ADR 0028 — Sport : exercices par muscle, catalogue libre et conseils façon kiné

Statut : accepté, 2026-12-02 ; lots 1 (fiche et silhouette), 2 (catalogue) et 3 (propositions) livrés le 2026-12-02, lot 4 à venir.
Amendé le 2026-12-05 (décision de l'utilisateur) : les exercices du catalogue sont des **exercices communs** utilisés tels
quels par les routines, plus des copies dans le foyer. Maquette validée le 2026-12-02
(artefact « Exercices par muscle », v2). Étend l'[ADR 0014](0014-sport-daily-routines.md) et
l'[ADR 0015](0015-sport-pages-and-routine-sessions.md) sans changer les routines, les passages ni la
progression. Les écrans suivent le kit Angular Material ([ADR 0016](0016-angular-material-ui-kit.md)).

## Contexte

Besoin exprimé le 2026-11-30 : une fiche d'exercice beaucoup plus complète (muscles travaillés,
photos réalistes, vidéo), choisir un muscle sur une silhouette comme dans GoWOD et voir les
exercices qui lui correspondent. Ensuite, que l'assistant propose des mobilités après les séances
de sport, ou des exercices adaptés à une douleur, comme le ferait un kiné : isométrie, excentrique,
d'abord à la maison (élastiques, quelques haltères), et les machines de salle quand elles valent
vraiment un abonnement.

Aujourd'hui un exercice n'a qu'un nom, une photo, une consigne, une mesure, une charge et « par
côté ». Rien ne dit quel muscle il travaille.

Recherche du 2026-12-01 :

- [free-exercise-db](https://github.com/yuhonas/free-exercise-db) : 876 exercices en anglais, deux
  photos réelles chacun (départ, arrivée), muscles principaux et secondaires (17 groupes), matériel,
  niveau, catégorie, consignes ; dépôt déclaré domaine public (Unlicense), origine des photos non
  documentée. Riche en musculation (67 exercices sur machine, 81 à la poulie, 20 à l'élastique),
  pauvre en rééducation (4 isométriques, ni Nordic ni Copenhague).
- [body-muscles](https://github.com/vulovix/body-muscles) (Apache 2.0) : tracés SVG face et dos
  d'environ 45 régions, gauche et droite séparées.
- Aucune base libre de vidéos utilisable ; les bases avec animations (ExerciseDB…) sont commerciales.

## Décision

### Muscles et zones

Une liste fixe de **36 muscles**, rangés dans **16 zones** :

| Zone | Muscles |
|---|---|
| Cou | sterno-cléido-mastoïdien, nuque, trapèze supérieur |
| Épaules | deltoïde antérieur, latéral, postérieur |
| Pectoraux | pectoral haut, pectoral bas, dentelé antérieur |
| Haut du dos | trapèze moyen et rhomboïdes, trapèze inférieur, grand dorsal haut, milieu, bas |
| Lombaires | érecteurs du rachis, carré des lombes |
| Abdominaux | grand droit haut, grand droit bas |
| Obliques | obliques |
| Biceps | biceps |
| Triceps | triceps long chef, vaste latéral |
| Avant-bras | avant-bras, fléchisseurs et extenseurs du poignet |
| Hanches | fléchisseurs de hanche |
| Fessiers | grand fessier, moyen fessier |
| Quadriceps | quadriceps |
| Ischios | ischios internes, biceps fémoral |
| Adducteurs | adducteurs |
| Mollets | gastrocnémien interne et externe, soléaire, jambier antérieur |

- Un exercice porte des **muscles principaux** (au moins un) et des **muscles secondaires**, jamais
  les mêmes. Les muscles profonds non dessinés sont rattachés au muscle visible le plus proche :
  coiffe des rotateurs → deltoïde postérieur, psoas → fléchisseurs de hanche, piriforme → fessiers,
  tibial postérieur → mollets ; la fiche peut les nommer en texte.
- Un muscle n'a **pas de côté** : le côté douloureux est noté dans le journal Santé
  ([ADR 0018](0018-health-module.md)).
- La silhouette reprend les tracés de body-muscles (Apache 2.0, attribution dans le code), aux
  couleurs du thème ; gauche et droite d'un même muscle s'allument ensemble.

### Fiche d'exercice

En plus de l'existant (nom, consigne, mesure, charge habituelle, par côté) :

- **type** : renforcement, gainage, mobilité, étirement, cardio ;
- **contraction** : concentrique et excentrique, isométrique, excentrique, étirement statique,
  mobilité active, contrôle moteur ;
- **niveau** : débutant, intermédiaire, avancé ;
- **où** : maison, salle, ou les deux ;
- **matériel**, plusieurs parmi une liste fixe : poids du corps, tapis, élastique, haltère,
  kettlebell, banc, chaise, marche, barre, poulie, machine, barre de traction, rouleau de massage,
  swiss ball, médecine-ball ;
- **indications** et **précautions**, une par ligne ; la consigne s'affiche en étapes, une par ligne ;
- **variantes** : un exercice plus facile et un plus difficile, pris dans la bibliothèque du foyer ;
- **pour un exercice de salle**, l'équivalent à la maison en texte ;
- **photos** : 1 à 6, ordonnées, avec une légende facultative ; la première sert de vignette (la
  photo actuelle devient la première) ;
- **vidéo** : un lien (YouTube lu dans la fiche, un autre lien s'ouvre à part) ou un fichier envoyé
  (MP4 ou MOV, 50 Mo au plus, nouveau volume `lifeos_sport_videos`).

Type, contraction, niveau, matériel et muscles restent facultatifs pour les exercices déjà créés ;
un exercice sans muscle principal apparaît seulement dans « Tous les exercices ».

### Page Exercices

- Onglets : **Favoris** (les exercices, du foyer ou communs, que le foyer a marqués d'une étoile sur la
  liste ou la fiche ; table à part, un exercice commun ne changeant pas), **Exercices** (une seule liste : les exercices du foyer et les exercices communs,
  ceux du foyer et ceux qu'il utilise d'abord, filtre « Les miens ») **Propositions** (de Claude) et **Glossaire CrossFit**.
- **Silhouette face et dos** : toucher un muscle le choisit, toucher la puce d'une zone choisit tous
  ses muscles ; plusieurs choix se cumulent. La liste montre d'abord « Travaillent surtout » (un
  muscle choisi est principal), puis « Travaillent aussi » (secondaire).
- **Ma semaine** colore la silhouette selon les séries faites les **7 derniers jours** par le profil
  principal, routines et exercices faits seuls confondus : une série compte 1 pour un muscle
  principal, ½ pour un secondaire. Les zones sans aucune série sont listées.
- Filtres : recherche, maison ou salle, type, contraction, matériel, niveau.
- Une page par exercice, du foyer ou commun (un panneau à droite sur ordinateur) : photos, type et étiquettes, Faire,
  Au chrono, Ajouter à une routine, indications, précautions, muscles sur une petite silhouette
  (toucher un muscle ouvre ses exercices), consigne, variantes, vidéo, routines qui l'utilisent.
- **Ajouter à une routine** : la routine, les séries, la valeur et la charge, valable dès
  aujourd'hui ([ADR 0014](0014-sport-daily-routines.md)).
- La fenêtre de modification choisit les muscles sur la silhouette : un appui principal, deux
  secondaire, trois retiré.

### Exercices communs

- Les 876 exercices de free-exercise-db (commit figé), **traduits une fois en français** (nom et consigne
  en étapes courtes) et classés selon les 36 muscles, sont livrés avec l'API (`Api/Sports/Catalog/exercises.json`)
  avec leurs photos réduites à 400 px (24 Mo). L'API ne va jamais les chercher dehors.
- Au démarrage, après les migrations, l'API les tient à jour comme **exercices communs** : des lignes de la table
  des exercices **sans foyer**, avec un identifiant stable tiré de l'identifiant du catalogue (le même dans
  toutes les bases), le nom, la consigne, la fiche et les photos (légendées « Départ » et « Arrivée », servies
  depuis les fichiers livrés). Une entrée ajoutée au fichier est ajoutée, une entrée changée est mise à jour
  (jamais sa mesure), une entrée retirée est archivée.
- Un nouveau foyer les a donc tous dès le départ, et ajoute **ses propres exercices**. Routines, passages,
  exercices faits seuls, variantes et propositions désignent indifféremment un exercice du foyer ou commun :
  **un exercice n'est décrit qu'une fois**, rien n'est copié.
- Un exercice commun est **en lecture seule** pour les foyers : ni modification, ni photo, ni archivage.
  Pour l'adapter, on crée son propre exercice. Sa mesure est la tenue pour une contraction isométrique ou
  un étirement statique, les répétitions sinon.
- La liste d'un foyer (`GET /api/sport/exercises`) donne ses exercices et les communs qu'il utilise (routines,
  historique, propositions) ; avec `all=true`, tous les communs en plus.
- Claude **complète les exercices du foyer** avec ce qui manque (isométrie, excentrique,
  rééducation : Spanish squat, Copenhague, Nordic…), avec un lien vidéo à défaut de photo.
- Droits des photos : origine non documentée, risque jugé faible pour un usage privé du foyer
  (décision du 2026-12-02).

### Propositions de Claude

- Claude propose une routine nouvelle (nom, jours, moment, pour un profil) ou un ajout à une routine
  existante, avec la raison générale, un avertissement facultatif et une raison par exercice ; chaque
  exercice est un exercice du foyer ou commun. L'onglet Propositions les liste ; une proposition
  disparaît avec sa routine. **Accepter** crée la routine ou ajoute les exercices absents
  (valable dès aujourd'hui), en une seule transaction ; **Refuser** l'efface.
  Rien ne change sans accord.
- Sources possibles : les séances de sport (Garmin compris) et, **seulement à la demande de
  l'utilisateur**, le journal de symptômes de Santé, que Claude lit avec les droits du compte ;
  l'agent de planification n'y a jamais accès ([ADR 0009](0009-modular-monolith-and-planning-core.md)).
- Une proposition liée à une douleur rappelle de voir un kiné si la douleur dure, réveille la nuit
  ou fait perdre de la force. Ce n'est pas un avis médical.
- « Une salle vaut-elle le coup ? » reste un **simple avis de Claude dans la conversation** : rien
  n'est gardé dans l'appli.

### Assistant

Les outils MCP suivent : créer et modifier un exercice avec tous ses champs, ajouter et retirer des
photos par URL (exercices du foyer), chercher parmi tous les exercices par nom, muscle, lieu, type et
matériel ou favoris seuls (`search_exercises`) et lire une fiche (`get_exercise`), mettre un exercice en favori
ou l'en retirer (`set_exercise_favorite`), lire les séries de la semaine par muscle,
créer une proposition.

## Livraison

1. **Fiche et silhouette** : champs de la fiche, photos multiples, lien vidéo, variantes, page
   Exercices avec silhouette, filtres et « Ma semaine », page par exercice, outils MCP.
2. **Catalogue** : traduction et classement des 876 exercices, photos livrées avec l'API ; devenus
   exercices communs le 2026-12-05 (une seule liste, plus de copie).
3. **Propositions** de Claude.
4. **Vidéo envoyée** : d'abord une PR qui ne touche que `docker-compose.yaml` (volume
   `lifeos_sport_videos`), « Pull and redeploy », puis le code.

## Hors périmètre

- Côté gauche ou droit d'un muscle, diagnostic, suivi d'une blessure (relève de Santé).
- Progression automatique des cibles ([ADR 0014](0014-sport-daily-routines.md)).
- Recherche d'exercices sur Internet par l'API, synchronisation avec free-exercise-db après
  l'import figé.
- Liste « salle » gardée dans l'appli.

## Conséquences

- Les exercices gagnent des colonnes et une table de photos ; l'unique photo actuelle devient la
  première de la galerie, sans perte.
- Le module Sport a pour la première fois des données communes à tous les foyers : les exercices communs,
  sans foyer. Les clés composites (exercice, foyer) des routines, coches, variantes et propositions deviennent
  de simples clés vers l'exercice ; l'application vérifie qu'il est du foyer ou commun. Une ancienne copie d'un
  exercice du catalogue reste un exercice du foyer.
- La silhouette ajoute environ 15 Ko de tracés au frontend.
