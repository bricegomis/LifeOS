# LifeOS — Roadmap

Fixée le 2026-11-11. Architecture et règles :
[ADR 0009](architecture/decisions/0009-modular-monolith-and-planning-core.md).
Vision : [00-vision.md](00-vision.md).

## Vue d'ensemble

| # | Étape | Résultat |
| --- | --- | --- |
| 1 | Alimentation saine | Un module Alimentation simple, testé et conforme à l'ADR 0009 (livré) |
| 1 bis | Assistant Claude | LifeOS se remplit et se consulte en discutant avec Claude (MCP) (livré) |
| 2 | Sport | Séances réalisées, récurrence et bilan, utilisables seuls (livré) |
| 3 | Tâches | Routines, todos et projets, utilisables seuls (livré) |
| 4 | Semainier | Repas et séances de sport proposés par Claude et validés par l'utilisateur, visibles dans Outlook (livré) ; tâches, santé, loisirs et bilan énergétique quand l'usage le demande |
| 5 | Santé | Dossier de santé privé (livré) ; relié au semainier quand l'usage le demande |
| 6 | iPhone natif | Hors ligne et notifications par la web app (livrés) ; widget « à faire aujourd'hui » et retrait du Swift mort |
| 7 | Budget | Budget mensuel, alimenté par les relevés et les compléments (livré) |
| 8 | Lecture | Livres lus, en cours, à lire ou écartés ; temps de lecture plus tard (livré) |
| 9 | Films et séries | Ce qui est vu, à voir ou écarté, épisode par épisode ; suggestions par l'assistant (livré) |
| 10 | Jeux de société | La ludothèque du foyer et les envies, notées par chacun ; suggestions par l'assistant (livré) |
| 11 | Jeux vidéo | Les jeux à jouer, en cours, terminés ou voulus, notés par chacun ; suggestions par l'assistant (livré) |
| 12 | Notes | Pages Markdown privées, reliées entre elles, notées en quelques secondes au téléphone (livré) |

## Règles communes à toutes les étapes

- **Cadrage d'abord.** Chaque étape commence par une séance de questions avec
  l'utilisateur pour fixer ce qu'il veut réellement. Le résultat est écrit dans une
  ADR ou un document de modèle avant tout code.
- **Maquette avant le code.** Les écrans de l'étape sont d'abord livrés en maquette
  cliquable, avec des données d'exemple. Le backend et l'interface réelle ne
  commencent qu'une fois la maquette validée par l'utilisateur.
- **Un module par étape**, construit selon l'ADR 0009 : tables et schéma propres,
  contrat publié, isolation par foyer testée, test d'architecture vert.
- **Web d'abord.** Le code Swift n'est pas touché avant l'étape 6.
- **Hors périmètre** tout du long : stock, liste de courses, appel d'un fournisseur d'IA
  par l'API. Une source de données publique n'est appelée par l'API que si un ADR le décide
  (notes du public des films et séries, [ADR 0027](architecture/decisions/0027-public-ratings-from-rating-sites.md)) ;
  sinon l'assistant conversationnel cherche nutrition et images, sous le contrôle de
  l'utilisateur ([ADR 0011](architecture/decisions/0011-conversational-assistant-mcp.md)).
- **Outils de l'assistant.** À partir de l'étape 2, chaque module livre aussi ses
  outils MCP (lecture et écriture), selon l'ADR 0011.

## Branches et livraison

- Le travail arrive par petites PR sur `main`, jamais par un envoi direct. La CI
  (tests backend, contrôles Angular, garmin-sync) tourne sur chaque PR.
- Chaque fusion dans `main` publie les images et vaut déploiement. Tant que le projet est en
  test (décision du 2026-11-28, une perte de données est acceptable), une PR est fusionnée dès
  que sa CI est verte, migrations comprises, sans attendre d'accord ni de sauvegarde. Quand
  l'appli contiendra des données critiques, la fusion redemandera l'accord de l'utilisateur,
  qui sauvegardera la base et les volumes avant une migration.
- Pas de version d'intégration pour l'instant : un seul utilisateur, peu de données. Une
  seconde pile, avec sa propre base, sera remise en place quand l'appli contiendra des
  données critiques.
- Un module commencé mais pas terminé reste hors de la navigation tant qu'il n'est pas
  prêt pour `main`.

## Enchaînement des étapes

Les étapes 1 à 3 portent sur des domaines indépendants. Elles s'enchaînent sans
attente et peuvent se chevaucher. Deux contraintes seulement :

- le **socle commun** de l'étape 1 passe en premier : noyau Foyer, gabarit de
  module, test d'architecture. Sport et Tâches s'appuient dessus ;
- les migrations de base partagent un seul historique : deux modules menés en même
  temps fusionnent leurs migrations l'une après l'autre, jamais en même temps.

L'étape 4 (semainier) lit les contrats publiés par les modules Alimentation, Sport,
Tâches et Santé ; ils sont livrés.

## Points ouverts

- Accès à Docker sur le poste de développement, nécessaire pour lancer en local les
  tests d'intégration et une base PostgreSQL.

## Maintenant

Les étapes 1 à 5 et 7 à 12 sont livrées, semainier compris (ADR 0035 à 0038), et servent au quotidien ; l'étape 6
l'est en partie par la web app. Restent :

- **Passe UX/UI continue** : revue de l'appli écran par écran (ordinateur et iPhone), problèmes classés par
  priorité, traités par petites PR.
- **Tâches et événements dans le semainier** (étape 4) :
  [ADR 0050](architecture/decisions/0050-tasks-and-events-in-planner.md) acceptée le 2026-12-31. Lot 1 (tâches) livré le même jour ;
  restent les événements, leur répétition, puis les propositions de Claude et les rendez-vous de santé.
- **ADR à écrire** : marqueurs calculés et âge biologique (TyG, TG/HDL, PhenoAge…), voir l'étape 5.
- **iPhone** (étape 6) : widget « à faire aujourd'hui » à la place du widget « prochain événement ». Demande
  macOS et Xcode.
- **Vidéo d'exercice envoyée** ([ADR 0028](architecture/decisions/0028-exercises-by-muscle.md), lot 4).

## Étape 1 — Alimentation saine

**But.** Partir d'une base de code propre et d'un modèle alimentaire simple, sur
lesquels les autres modules s'aligneront.

**Décisions prises.** Cadrage fait le 2026-11-11 :
[ADR 0010](architecture/decisions/0010-simplified-food-module.md) et
[02-core-model.md](02-core-model.md).

- Aliments (avec fibres), recettes, avis par profil, magasins, produits et prix
  sont gardés. Le ticket devient une simple photo conservée.
- Import JSON, OCR, lignes de ticket, achats, groupes du foyer et session de
  cuisine sont supprimés.
- L'interface met en avant recettes et aliments (ordinateur et smartphone) ; la
  saisie des produits et des prix se fait sur ordinateur.
- Tout le code existant est réorganisé en modules (Foyer et Alimentation), pas
  seulement ce qu'on touche. Les tests sont renforcés.
- La base est remise à zéro : une migration destructive est permise.

**Déroulé.**

1. **Cadrage fonctionnel.** Fait.
2. **Maquette cliquable** des écrans, validée
   par l'utilisateur.
3. **Suppression.** Retirer le code, les tables et les écrans abandonnés, ainsi
   que le code mort. Fait.
4. **Tests.** Couvrir ce qui reste avant de le déplacer : isolation par foyer,
   règles du domaine, parcours d'API. Fait.
5. **Mise en module.** Noyau Foyer (résolution du foyer en un seul endroit) et
   module Alimentation, en commençant par une seule tranche (les recettes) relue
   avec l'utilisateur avant de généraliser. Frontend : dossier par module, routes
   chargées à la demande, gros composants découpés. Test d'architecture ajouté. Fait.
6. **Refonte du modèle** et de l'interface selon la maquette : fibres, images de
   recettes, ticket photo, produits toujours complets, migration destructive. Fait.
7. **Coût de recette**, en fourchette minimum–maximum. Fait.
8. **Contrat de lecture** pour le semainier : recettes avec ingrédients, nutrition, coût
   et saison. Fait.

**Terminé quand.**

- le modèle alimentaire tient en une page et ne contient plus de notion en double ;
- chaque action à règles (tickets, prix) est un cas d'usage testé sans base, et
  aucun code Alimentation ne touche les tables d'un autre module ;
- le test d'architecture et tous les contrôles backend et frontend passent ;
- les points de l'audit de novembre encore pertinents sont traités ou fermés.

## Étape 1 bis — Assistant Claude (MCP)

**But.** Remplir LifeOS, vide après l'étape 1, et le consulter en discutant avec
Claude (claude.ai web et iPhone, Claude Code) plutôt qu'en saisissant chaque fiche.

**Décisions prises.** Cadrage fait le 2026-11-12 :
[ADR 0011](architecture/decisions/0011-conversational-assistant-mcp.md).

- Serveur MCP dans l'API ; les outils appellent les cas d'usage existants.
- Écriture directe pour les bibliothèques, propositions pour le futur semainier.
- L'assistant agit avec tous les droits du compte, santé de son profil comprise.
- Supabase est retiré : connexion Google gérée par l'API, qui devient serveur OAuth.
- Comptes et foyers remis à zéro. Pas de maquette : trois écrans simples.

**Déroulé.**

1. **Comptes et connexion.** Table `users`, connexion Google par l'API, liste des
   adresses autorisées, serveur OAuth (client `lifeos-web`), page de connexion
   Angular, retrait de Supabase, migration destructive des comptes. Fait.
2. **Endpoint MCP.** `/mcp`, découverte OAuth, clients Claude Code et claude.ai,
   écran de consentement, accès accordés révocables dans les Réglages. Un premier
   outil en lecture pour valider la connexion depuis claude.ai et Claude Code. Fait.
3. **Outils Alimentation.** Recherche et création d'aliments, recettes, magasins,
   produits, prix et avis ; image par URL ; nutrition et coût des recettes. Fait.
4. **Outils Tickets.** Tickets en attente, photo, saisie des prix, ticket traité. Fait.

**Terminé quand.** Depuis une discussion sur iPhone, l'utilisateur crée un aliment
complet avec son image, une recette, et traite un ticket photographié dans
l'application ; un autre foyer ne voit rien de tout cela (testé).

## Étape 2 — Sport

**But.** Un sport utilisable seul, sans semainier.

**Décisions prises.** Cadrage fait le 2026-11-13 :
[ADR 0013](architecture/decisions/0013-sport-module.md).

- Séances réalisées à une date, depuis une séance type ou un sport (liste fixe) :
  durée, calories saisies, distance, ressenti, fréquence cardiaque, notes. La
  musculation et le crossfit sont notés en texte libre.
- Objectifs de la semaine (par séance type, par sport, en nombre de séances ou en
  volume) au lieu de séances attendues datées.
- Défis du jour (100 pompes, 20 min de mobilité) remplis par séries cumulées, avec
  série de jours, jokers, calendrier, totaux et paliers.
- Un profil sur chaque donnée ; seul l'utilisateur principal est affiché.
- Import Garmin : [ADR 0019](architecture/decisions/0019-garmin-import.md), cadré le
  2026-11-23 (séances avec heures, VO2max, sommeil et récupération).

**Déroulé.**

1. **Cadrage fonctionnel.** Fait.
2. **Maquette cliquable** : accueil Sport, saisie de séance, historique,
   progression, réglages. Validée le 2026-11-13.
3. **Séances réalisées** et liste fixe des sports (migration des séances types). Fait.
4. **Objectifs de la semaine** et bilan. Fait.
5. **Défis du jour** et gamification. Fait.
6. **Outils de l'assistant** pour tout le module. Fait.
7. **Progression** : graphiques par semaine et par défi. Fait.
8. **Routines quotidiennes** et bibliothèque d'exercices (image, consigne, tenue ou
   répétitions, charge), une série par routine et la progression par exercice.
   Cadrage et maquette du 2026-11-16 : [ADR 0014](architecture/decisions/0014-sport-daily-routines.md). Fait.
9. **Import Garmin** : séances, VO2max, sommeil et récupération synchronisés depuis
   Garmin Connect. Cadrage et maquette du 2026-11-23 : [ADR 0019](architecture/decisions/0019-garmin-import.md). Fait.
10. **Exercices par muscle** : fiche façon kiné (muscles, type, contraction, matériel, indications, précautions,
   variantes, photos, vidéo), silhouette par muscle, catalogue libre de 876 exercices, propositions de Claude.
   Cadrage et maquette du 2026-12-02 : [ADR 0028](architecture/decisions/0028-exercises-by-muscle.md). Lots 1 (fiche
   et silhouette), 2 (catalogue) et 3 (propositions de Claude) faits ; le catalogue est devenu des exercices
   communs utilisés tels quels par les routines (2026-12-05) ; vidéo envoyée à venir.

**Terminé quand.** L'utilisateur enregistre ses séances pendant plusieurs semaines
sans friction, tient ses défis du jour et lit son bilan hebdomadaire. Le module
publie son contrat de lecture (séances réalisées, calories par jour et par profil,
avancement des objectifs et des défis).

**Suite (2026-12-22).** Paliers et motivation sans se blesser ([ADR 0045](architecture/decisions/0045-sport-standing.md)) :
page « Où j'en suis », puis défis à la semaine avec niveaux et pause, livrés.

## Étape 3 — Tâches

**But.** Sortir de la tête ce qu'il y a à faire, récurrent ou ponctuel.

**Décisions prises.** Cadrage fait le 2026-11-22 :
[ADR 0017](architecture/decisions/0017-tasks-module.md).

- Todos ponctuels : échéance, durée estimée, priorité, image facultative (initiale
  sinon), checklist, étiquettes, projet. En retard tant qu'ils ne sont ni faits, ni
  reportés, ni abandonnés.
- Routines du foyer à date fixe ou à délai après la dernière fois, avec historique
  des passages et série.
- Projets : simple regroupement de todos avec avancement.
- Étiquettes libres du foyer. Pas de boîte de réception ; une saisie rapide depuis l'accueil
  crée un todo (ADR 0023, 2026-11-28).
- Un profil sur chaque tâche ; seul l'utilisateur principal est proposé.
- Écran principal « Aujourd'hui » : en retard, aujourd'hui, 7 prochains jours ;
  page « Toutes les tâches » avec recherche texte et filtres.

**Déroulé.**

1. **Cadrage fonctionnel.** Fait.
2. **Maquette cliquable** : Aujourd'hui, toutes les tâches avec recherche,
   todo, routines, projets (ordinateur et smartphone). Validée le 2026-11-22.
3. **Todos**, étiquettes et checklist. Fait.
4. **Routines** : récurrence, passages, série. Fait.
5. **Projets**, et le projet d'un todo. Fait.
6. **Outils de l'assistant** pour tout le module. Fait.
7. **Contrat de lecture** pour le semainier : todos ouverts, échéances des routines,
   tâches faites par jour et par profil. Fait.

**Terminé quand.** Routines et todos sont suivis dans LifeOS au quotidien. Le
module publie son contrat de lecture (tâches à placer, durée, échéance, état).

## Étape 4 — Semainier, propositions et agent

**But.** Le cœur du produit : un calendrier qui arrive rempli, que l'utilisateur
valide et qui s'ajuste aux imprévus.

**Décisions prises.** Cadrage fait du 2026-12-08 au 2026-12-12 :
[ADR 0035](architecture/decisions/0035-meal-planner.md), acceptée le 2026-12-12 ; le sport par
l'[ADR 0036](architecture/decisions/0036-sport-in-planner.md) (2026-12-13), le calendrier par
l'[ADR 0037](architecture/decisions/0037-planner-calendar-feed.md) (adresse .ics, 2026-12-14) et
l'[ADR 0038](architecture/decisions/0038-planner-outlook-sync.md) (calendrier Outlook.com, 2026-12-15).

- Le Semainier est un domaine du menu. La V1 ne contient que les repas, proposés par Claude sur un nombre de jours
  libre, acceptés, modifiés ou refusés par l'utilisateur.
- Un repas planifié : date, moment (petit-déjeuner, midi, soir), heure de début et durée, lieu, profils présents, et des éléments (plat ou
  aliment pesé, ADR 0049, texte libre, « À choisir », marque « Déjà prêt »), ou « Rien à prévoir ».
  Pas de portions : Claude adapte les quantités avec le coefficient de portion des profils.
- Règles du semainier en texte libre, lues et écrites par Claude, non vérifiées par l'appli.
- Google Agenda lu par Claude, jamais par l'API.
- Stock, courses et batch restent dans la conversation ; les préparations deviennent des todos créés avec l'accord
  de l'utilisateur.
- Chaque repas proposé est accepté, modifié ou refusé à part.
- Ordinateur : calendrier de la semaine de 6 h à 21 h, un repas se glisse pour changer d'heure, de jour ou de durée.
- Téléphone : l'onglet Semainier vient juste après « Aujourd'hui », l'Alimentation passe dans « Plus » ; le prochain repas est en haut de
  l'accueil, lisible hors ligne ; un repas prévu compte comme pris, sauf « Pas pris ».

**Déroulé.**

1. **Cadrage fonctionnel.** Fait (ADR 0035).
2. **Maquette cliquable** : page semaine sur ordinateur, vue téléphone, popup d'un repas, bandeau de proposition,
   repas sur l'accueil « Aujourd'hui ». Validée le 2026-12-13.
3. **Repas planifiés, propositions et règles**, en trois lots : l'API (module Planning, contenu des repas dans
   l'Alimentation, outils de l'assistant), la page Semainier, puis l'accueil, le hors-ligne et la
   barre d'onglets. Livré le 2026-12-13.
4. **Sport dans le semainier** ([ADR 0036](architecture/decisions/0036-sport-in-planner.md)) : séances prévues
   validées par Garmin, par une routine ou à la main, routines placées par Claude. Livré le 2026-12-13.
5. **Calendrier** : adresse .ics secrète du foyer ([ADR 0037](architecture/decisions/0037-planner-calendar-feed.md)),
   livrée le 2026-12-14 ; calendrier « LifeOS » d'un compte Outlook.com écrit chaque minute
   ([ADR 0038](architecture/decisions/0038-planner-outlook-sync.md)), livré le 2026-12-15 ; statut des jours (télétravail,
   bureau, déplacement, congé) lu par Claude ([ADR 0039](architecture/decisions/0039-planner-workdays.md)), livré le 2026-12-20.
6. **Tâches** ([ADR 0050](architecture/decisions/0050-tasks-and-events-in-planner.md), lot 1) : todos et routines du foyer dans la semaine, à leur heure ou dans la journée. Livré le 2026-12-31.
7. **Reste** : événements (ADR 0050, lots 2 à 4), santé, loisirs et bilan énergétique, chacun quand l'usage le demande.

**Terminé quand.** La semaine est prête sans saisie manuelle, l'utilisateur la
valide en quelques minutes, et une séance manquée produit une proposition
d'ajustement des repas.

## Étape 5 — Santé

**But.** Tenir le dossier de santé au même endroit et en tenir compte dans le planning.

**Décisions prises.** Cadrage fait le 2026-11-22 :
[ADR 0018](architecture/decisions/0018-health-module.md), étape avancée avant le semainier.

- Compléments : dose par jour, moment, conditionnement, prix, magasin et liens
  d'achat, à l'année ou en cure ; une coche par complément et par jour ; coût par mois calculé.
- Symptômes physiques et mentaux : saisie à tout moment (intensité 1 à 10) et bilan du
  jour facultatif ; un journal, les corrélations viendront du semainier.
- Analyses : marqueurs avec unité, plage du labo, cible personnelle, fréquence et
  bilans ; valeurs par analyse, tendance, marqueurs à refaire. Mesures corporelles.
- Documents (ordonnances, comptes rendus, résultats, bilans) et rendez-vous, avec un
  lien de prise de rendez-vous (Doctolib…) ; les rendez-vous sont remplis par Claude
  depuis les emails ou l'agenda, LifeOS ne se connecte pas à Doctolib.
- Données privées par profil ; fichiers chiffrés sur le disque ; l'assistant lit les
  documents et propose les valeurs, l'API ne lit rien elle-même.

**Déroulé.**

1. **Cadrage fonctionnel.** Fait.
2. **Maquette cliquable** des quatre parties (ordinateur et smartphone). Validée le
   2026-11-22.
3. **Compléments.** Fait.
4. **Symptômes.** Fait.
5. **Analyses et mesures.** Fait.
6. **Documents et rendez-vous**, fichiers chiffrés. Fait.
7. **Outils de l'assistant** pour tout le module. Fait.

**Contrat de lecture.** Sommeil et récupération par jour et par compte (ADR 0019). Fait.

**Génotype** livré le 2026-11-30 ([ADR 0026](architecture/decisions/0026-health-genotype.md)) ;
catalogue partagé des marqueurs livré le 2026-12-09 ([ADR 0033](architecture/decisions/0033-shared-marker-catalogue.md)).

**ADR à écrire (à cadrer avant tout code).**

- **Marqueurs calculés et âge biologique** : ratios et indices tirés d'autres marqueurs
  (TyG, TG/HDL, neutrophiles / lymphocytes, testostérone libre et biodisponible,
  testostérone / estradiol, LH / FSH, IMC) et âge biologique (PhenoAge, UK Biobank).
  Calculés par l'API à partir de marqueurs reliés explicitement (jamais par leur nom) ou
  par l'assistant ; prudence médicale sur l'affichage.

**Terminé quand.** Compléments, symptômes, analyses et documents sont suivis dans
LifeOS au quotidien. Le lien avec le semainier (rendez-vous, prises, objectif
calorique, symptômes ↔ repas et sport) se fait quand l'usage le demande (étape 4).

## Étape 6 — iPhone natif

**But.** Rendre l'usage quotidien sur téléphone fiable et rapide.

**Livré par la web app**, sans Capacitor ([ADR 0024](architecture/decisions/0024-iphone-web-app.md),
2026-11-29 ; [ADR 0034](architecture/decisions/0034-notifications.md), 2026-12-12) : accueil et repas du jour
hors ligne, coches mises en file, notifications.

**Reste.** Widget « à faire aujourd'hui » à la place du widget « prochain événement », vide aujourd'hui (la Live
Activity de cuisine a été retirée le 2026-12-22). Demande macOS et Xcode ; l'installation réelle reste une
vérification humaine.

## Étape 7 — Budget

**But.** Budgétiser les dépenses du foyer par mois dans LifeOS, à la place du
fichier Excel actuel, avec les dépenses d'alimentation et de compléments calculées
par LifeOS plutôt que saisies.

**Décisions prises.** Cadrage fait le 2026-11-23 :
[ADR 0020](architecture/decisions/0020-budget-module.md), à partir du fichier Excel.

- Budget privé au compte (seul adulte), comme la santé.
- Postes et lignes prévues repris de l'Excel : fixe (loyer, crédit, abonnement),
  enveloppe (alimentation, travaux, sorties ; remise à zéro chaque mois) ou extra
  (non planifié, suivi seul) ; montant par mois, par an ou tous les N mois ; repère
  « à diminuer ».
- Salaire prévu mois par mois et salaire reçu.
- Opérations importées d'un relevé OFX BoursoBank ou saisies à la main ;
  rangées par des règles sur le libellé, le reste par l'utilisateur ou Claude ; un
  achat peut être étalé sur N mois.
- Compléments : prévu = coût mensuel calculé par la Santé ; alimentation : réel par
  carte, prévu tiré du semainier plus tard. Le Budget est un module de synthèse qui
  lit les contrats publiés (ADR 0009).

**Déroulé.**

1. **Cadrage fonctionnel.** Fait.
2. **Maquette cliquable** : mois, opérations et import, lignes prévues, règles,
   évolution (ordinateur et smartphone). Validée le 2026-11-23.
3. **Postes, lignes prévues et revenus.** Fait ; lignes et règles reprises de l'Excel par Claude.
4. **Opérations** : import OFX, saisie, étalement. Fait.
5. **Règles de classement.** Fait.
6. **Mois et évolution.** Fait.
7. **Compléments** calculés depuis la Santé. Fait.
8. **Outils de l'assistant** pour tout le module. Fait.

**Terminé quand.** Le budget du mois se tient dans LifeOS sans l'Excel, avec
l'alimentation et les compléments remplis automatiquement, et le bilan du mois se lit
en un écran.

## Étape 8 — Lecture

**But.** Savoir ce qui est lu, à lire ou écarté, et laisser Claude conseiller la suite.

**Décisions prises.** Cadrage fait le 2026-11-28 :
[ADR 0022](architecture/decisions/0022-reading-module.md).

- V1 simple : une bibliothèque de livres (titre, auteurs, couverture, format, genres, série et
  tome, notes, citations), sans séances, minutes ni pages.
- États À lire, En cours, Lu, Arrêté, Pas envie ; relire ajoute une lecture datée, avec sa note
  sur 10 et son avis.
- Une page par livre et par série (tomes lus, à lire, manquants) ; menu « Loisirs ».
- Claude ajoute et range les livres, importe une liste collée et conseille quoi lire.
- Objectif de temps par jour, séances et bilan : V2, à cadrer plus tard.

**Déroulé.**

1. **Cadrage fonctionnel.** Fait.
2. **Maquette cliquable** : bibliothèque, fiche livre, série (ordinateur et smartphone). Validée le 2026-11-28.
3. **Livres, séries et lectures.** Fait.
4. **Citations et couvertures.** Fait.
5. **Outils de l'assistant** pour tout le module. Fait.
6. **Contrat de lecture** pour le semainier. Fait.

**Terminé quand.** La bibliothèque est remplie (avec l'aide de Claude) et tenue à jour, et
Claude propose la prochaine lecture à partir des notes et des livres écartés.

## Étape 9 — Films et séries

**But.** Garder la trace de ce qui est vu, à voir ou écarté, savoir où l'on en est dans
chaque série, et laisser Claude proposer la prochaine chose à regarder.

**Décisions prises.** Cadrage fait le 2026-11-29 :
[ADR 0025](architecture/decisions/0025-films-and-series-module.md).

- Bibliothèque de films et de séries : titre, année, affiche, genres, notes ; durée pour un film,
  statut de production pour une série (en production, terminée, annulée sans vraie fin).
- Séries suivies épisode par épisode (saisons, épisodes, une coche datée par épisode, « Vu jusqu'ici »).
- États Suggéré, À voir, En cours, À jour, Vu, Abandonné, Pas pour moi ; revoir ajoute un visionnage daté,
  avec sa note sur 10 et son avis, et une note facultative par saison.
- Liste « Suggérés » remplie par Claude avec sa raison : accepter passe à « À voir », refuser à
  « Pas pour moi ».
- Pas de plateforme, rien sur l'accueil ; menu « Loisirs ». Depuis le 2026-12-05, un catalogue pour le foyer et des
  films vus par profil (« À voir enfants »).

**Déroulé.**

1. **Cadrage fonctionnel.** Fait.
2. **Maquette cliquable** : bibliothèque, suggérés, fiche film, fiche série (ordinateur et smartphone). Validée le 2026-11-29.
3. **Titres, saisons, épisodes et visionnages.** Fait.
4. **Suggestions et affiches.** Fait.
5. **Outils de l'assistant** pour tout le module. Fait.
6. **Contrat de lecture** pour le semainier. Fait.
7. **Vu par profil** (révision de l'ADR 0025) : catalogue du foyer, visionnages de films par profil avec note et avis
   de chacun, onglet « À voir enfants », suggestions pour un profil. Maquette validée et livré le 2026-12-05.

**Terminé quand.** La bibliothèque est remplie (avec l'aide de Claude) et tenue à jour au fil des
épisodes, et Claude remplit « Suggérés » à partir des notes et des titres écartés.

## Étape 10 — Jeux de société

**But.** Savoir quels jeux sont à la maison et lesquels on aimerait avoir, ce que chacun en pense (l'utilisateur, Mia
et Léo), choisir un jeu pour la soirée et laisser Claude en proposer.

**Décisions prises.** Cadrage fait le 2026-12-05 :
[ADR 0029](architecture/decisions/0029-board-games-module.md).

- Ludothèque de jeux : nom, boîte, joueurs, durée, âge, auteurs, éditeur, année, catégories, notes ; extensions
  rattachées à leur jeu de base.
- États Suggéré, À la maison, Envie, Plus à la maison, Pas envie.
- Une note sur 10 et un commentaire par profil du foyer ; comparaison, moyenne et « Aimé de tous ».
- Note BoardGameGeek récupérée par l'API ; suggestions de Claude à accepter ou refuser ; menu « Loisirs ».
- Pas de parties jouées en V1.

**Déroulé.**

1. **Cadrage fonctionnel.** Fait.
2. **Maquette cliquable** : ludothèque, suggérés, fiche jeu (ordinateur et smartphone). Validée le 2026-12-05.
3. **Volume d'images** `lifeos_game_images` dans `docker-compose.yaml`, redéployé avant le code. Fait.
4. **Jeux, extensions, états et notes du foyer.** Livré le 2026-12-05.
5. **Note BoardGameGeek et suggestions.** Livré le 2026-12-05.
6. **Outils de l'assistant** pour tout le module. Livré le 2026-12-05.
7. **Contrat de lecture** pour le semainier. Livré le 2026-12-05.

**Terminé quand.** La ludothèque est remplie (avec l'aide de Claude), chacun a noté les jeux qu'il connaît, et Claude
propose des jeux à partir des notes et des jeux écartés.

## Étape 11 — Jeux vidéo

**But.** Savoir quels jeux vidéo sont à jouer, en cours, terminés ou voulus, ce que chacun (l'utilisateur, Mia et Léo) en
pense, et laisser Claude recommander la suite à partir de ce qui a plu.

**Décisions prises.** Cadrage fait le 2026-12-21 :
[ADR 0042](architecture/decisions/0042-video-games-module.md), qui applique la norme des bibliothèques
([ADR 0041](architecture/decisions/0041-library-norm.md)).

- Bibliothèque du foyer : titre, jaquette, plateformes, genres, joueurs et modes, PEGI, temps de jeu, avancement, notes.
- États Suggéré, Envie, À jouer, En cours, Terminé, Abandonné, Pas envie.
- Une note sur 10 et un commentaire par profil ; informations et note publiques sur IGDB ; suggestions de Claude ; menu « Loisirs ».
- Pas de sessions, succès, import Steam ou console en V1.

**Déroulé.**

1. **Cadrage fonctionnel.** Fait.
2. **Maquette cliquable** : bibliothèque, suggérés, fiche jeu (ordinateur et smartphone). Validée le 2026-12-21.
3. **Volume d'images** `lifeos_video_game_images` et variables IGDB dans `docker-compose.yaml`, redéployé avant le code.
4. **Jeux, états, notes du foyer, temps de jeu.**
5. **IGDB et suggestions.**
6. **Outils de l'assistant** et contrat de lecture pour le semainier.
7. **Socle commun et alignement** des trois autres bibliothèques (ADR 0041) : jeux de société (fait), puis livres (fait), puis films et séries (fait),
   une PR chacun, après la livraison de ce module.

**Terminé quand.** La bibliothèque est remplie (avec l'aide de Claude), chacun a noté les jeux qu'il connaît, Claude suggère
à partir des notes et des jeux écartés, et les quatre bibliothèques suivent la même norme.

## Étape 12 — Notes

**But.** Remplacer Notion : noter une idée au téléphone en moins de 10 secondes, la retrouver par la recherche, la relier à
une autre page, avec Claude qui sait lire et écrire les notes.

**Décisions prises.** Cadrage et maquette validés le 2026-12-23 : [ADR 0046](architecture/decisions/0046-notes-module.md).

**Déroulé.**

1. **Pages, arbre, éditeur, saisie rapide, recherche, liens, projets et outils de l'assistant.** Fait le 2026-12-23.
2. **Images et PDF**, dans le volume `lifeos_note_files`. Fait le 2026-12-23.

**Plus tard, sans refaire le modèle.** Transformer une ligne ou une note en todo, partager depuis le menu du téléphone,
importer l'export Notion, historique des versions, modèles de pages, partage dans le foyer.

**Terminé quand.** Les notes prises au quotidien le sont dans LifeOS et non plus dans Notion.

## Après la roadmap

Pistes non planifiées : acceptation automatique des propositions toujours validées,
autres agendas écrits directement (Outlook.com l'est depuis l'ADR 0038, les autres s'abonnent à l'adresse .ics de l'ADR 0037), autres personnes suivies, autres adultes connectés,
nouveaux domaines.
