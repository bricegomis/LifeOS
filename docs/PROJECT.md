# LifeOS — État actuel

Mis à jour le 2026-11-29 (module Films et séries : bibliothèque suivie épisode par épisode, visionnages et notes de saison, suggestions de Claude ; module Lecture : bibliothèque de livres, lectures notées, citations, séries ; accueil « Aujourd'hui » unifié, web app installable ; module Budget : budget mensuel, import OFX, règles de classement, évolution ; contrats de lecture Tâches, Alimentation et Santé pour le futur semainier ; import Garmin : séances avec heures, VO2max, sommeil et récupération, service garmin-sync, page Aujourd'hui). Ce document dit ce qui existe réellement dans le code.
Il est mis à jour à chaque livraison. Pour la cible, voir la
[vision](00-vision.md), l'[ADR 0009](architecture/decisions/0009-modular-monolith-and-planning-core.md)
et la [roadmap](01-roadmap.md).

## Où en est-on

Étape 1, « Alimentation saine », livrée le 2026-11-12
([ADR 0010](architecture/decisions/0010-simplified-food-module.md)). Étape 1 bis,
assistant Claude, livrée en code ([ADR 0011](architecture/decisions/0011-conversational-assistant-mcp.md)) ;
la connexion Google par l'API (sans Supabase), l'endpoint MCP et les outils de tout le
module Alimentation sont livrés, ainsi que le classement des aliments
([ADR 0012](architecture/decisions/0012-food-classification.md)). Pour connecter Claude : [assistant-claude.md](assistant-claude.md).
Étape 2, « Sport », livrée en code le 2026-11-13 ([ADR 0013](architecture/decisions/0013-sport-module.md)) :
séances réalisées, objectifs de la semaine, défis du jour et outils de l'assistant ; routines
quotidiennes et bibliothèque d'exercices ajoutées le 2026-11-16
([ADR 0014](architecture/decisions/0014-sport-daily-routines.md)), puis passages de routine
et une page par élément le même jour (ressenti par exercice retiré le 2026-11-27) ([ADR 0015](architecture/decisions/0015-sport-pages-and-routine-sessions.md)) ;
import Garmin livré le 2026-11-23 ([ADR 0019](architecture/decisions/0019-garmin-import.md)) ;
reste l'usage réel pendant quelques semaines.
Étape 3, « Tâches », commencée le 2026-11-22 ([ADR 0017](architecture/decisions/0017-tasks-module.md)) :
maquette validée ; todos, routines du foyer, projets, outils de l'assistant et contrat de lecture
pour le semainier livrés en code ; reste l'usage réel.
Étape 5, « Santé », avancée avant le semainier ([ADR 0018](architecture/decisions/0018-health-module.md)) :
maquette validée le 2026-11-22 ; compléments, symptômes, analyses, mesures, documents, rendez-vous et
outils de l'assistant livrés ; reste l'usage réel.
Étape 7, « Budget », avancée avant le semainier ([ADR 0020](architecture/decisions/0020-budget-module.md)) :
maquette validée et module livré en code le 2026-11-23 ; lignes et règles reprises de l'Excel
par Claude ; reste l'usage réel.
Étape 8, « Lecture » ([ADR 0022](architecture/decisions/0022-reading-module.md)) : cadrage, maquette validée et
module livré en code le 2026-11-28 (bibliothèque, lectures, citations, séries, outils de l'assistant, contrat de
lecture) ; reste l'usage réel. Étape 9, « Films et séries » ([ADR 0025](architecture/decisions/0025-films-and-series-module.md)) : cadrage, maquette
validée et module livré en code le 2026-11-29 (titres, saisons et épisodes, visionnages, suggestions, outils de l'assistant,
contrat de lecture) ; reste l'usage réel.

## Ce qui existe

| Domaine | Fonctionnalités |
| --- | --- |
| Compte | Connexion Google gérée par l'API, réservée aux adresses autorisées ; l'API émet ses propres jetons (accès 1 h, rafraîchissement par rotation) |
| Assistant Claude | Endpoint MCP `/mcp` pour claude.ai et Claude Code, avec consentement à la première connexion ; outils pour lire et remplir les modules Alimentation, Sport, Tâches, Santé, Budget, Lecture et Films et séries (la santé du seul compte connecté ; Claude lit les documents, l'API jamais) (aliments avec image par URL et classement, recettes avec nutrition et coût, magasins, produits, prix, avis, tickets) ; accès révocables dans Réglages |
| Foyer | Foyer créé à la première connexion, membres, profils avec coefficient de portion ; page Paramètres (profils, notifications, versions de l'interface et de l'API) |
| Aliments | Fiches génériques avec photo, famille obligatoire, rôles dans l'assiette, conservation, mois de saison et étiquettes du foyer (classement modifiable sur ordinateur, lu sur téléphone) ; nutrition manuelle (base 100 g / 100 ml / 1 pièce, calories, protéines, glucides, lipides, fibres, FODMAP, NOVA), état « À compléter », prix relevés en lecture seule, archivage ; liste filtrable par famille, rôle, conservation, saison du mois et étiquette |
| Recettes | Photo, ingrédients sur aliments en g, ml ou pièce (chaque ingrédient ouvre la fiche de l'aliment et affiche sa saison du mois, avec un message pour les ingrédients hors saison ; choix d'un ingrédient dans une liste filtrable, de saison d'abord), rendement, étapes, durée, catégories, nutrition par portion marquée partielle si une valeur manque ; coût minimum–maximum tous magasins confondus, calculé à la lecture, avec le détail du produit, du magasin et du prix retenus |
| Avis | Note 0..10 et commentaire, par aliment ou recette, par profil |
| Produits et prix | Produit toujours complet (aliment, nom, contenance) ; prix payé par conditionnement, par magasin et par date, ramené au kilo, au litre ou à la pièce ; tableau avec une colonne par magasin |
| Magasins | Création, modification, suppression (refusée tant que des prix ou tickets y sont rattachés) |
| Tickets | Photo conservée, allégée dans l'appli avant l'envoi (JPEG, 2560 px au plus ; 1600 px pour les photos d'aliments et de recettes), magasin et date d'achat facultatifs, état à traiter ou traité ; sur ordinateur, saisie des prix à côté de la photo ; aucune lecture automatique |
| Sport | Séances types (sport d'une liste fixe, durée, distance, calories proposées) ; séances réalisées par profil avec heure de début et de fin (durée active, calories saisies ou mesurées par la montre, inconnues = total partiel, distance, effort perçu 1 à 10, sensation en 5 niveaux, fréquence cardiaque, notes) ; séances importées de Garmin (toutes les activités, type Garmin rangé dans un sport, HIIT = crossfit ; dénivelé, vitesse, zones de FC, Training Effect ; valeurs Garmin mises à jour à chaque synchro, notes, séance type et sport changé gardés ; suppression suivie ; une séance manuelle du même sport aux horaires qui se chevauchent fusionne) ; VO2max par jour et par sport, courbe mois par mois ; page Garmin (état de la connexion, code de double authentification saisi dans l'appli, synchro à la demande, jeton d'import) ; objectifs de la semaine (par séance type, par sport, nombre de séances ou volume, les objectifs globaux pouvant exclure des sports comme la marche) ; défis du jour en répétitions ou minutes, remplis par séries, avec série de jours, jokers, calendrier, totaux et paliers ; exercices du foyer (photo choisie dès la création, consigne, tenue en secondes ou répétitions, charge habituelle facultative, vide = poids du corps, « par côté » pour un exercice fait à gauche puis à droite) ; routines quotidiennes par profil (jours de la semaine, moment facultatif, exercices ordonnés avec leur cible) faites en passages, plusieurs par jour, une coche par série par un bouton compteur ou en mode guidé (une série à la fois en circuit, chrono avec bips pour les exercices tenus, « Fait » pour les répétitions, côté gauche puis côté droit pour un exercice par côté, avec 5 s pour changer de côté au chrono), commentaire facultatif par passage, série et jokers par routine (jour fait dès un passage terminé), calendrier avec le nombre de passages, progression par exercice avec les dernières coches ; une routine ne s'arrête plus, elle se supprime (passages, série et calendrier effacés, exercices faits gardés dans leur progression) ; un exercice se fait aussi seul, hors routine (« Faire » sur la liste des exercices, au chrono pour un exercice tenu), et compte dans sa progression ; une page par élément (Exercices, Routines, Défis, Objectifs modifiables, Séances types) avec une fenêtre de modification, plein écran sur téléphone ; pages Aujourd'hui, Séances (filtre par sport, une page par séance), Progression et VO2max. Seul le profil principal est affiché |
| Tâches | Todos du profil principal : titre, photo facultative (sinon l'initiale du titre), échéance facultative, durée estimée, priorité (haute, normale, basse), étiquettes libres du foyer, notes, checklist de sous-tâches et projet facultatif ; un todo ouvert dont l'échéance est passée est en retard jusqu'à ce qu'il soit fait, reporté ou abandonné ; fait, rouvert, abandonné. Routines du foyer (mêmes champs, sans checklist, plus un moment facultatif : matin, midi ou soir) à date fixe (tous les N jours, certains jours de la semaine, un jour du mois) ou à délai après le dernier passage ; une seule échéance ouverte à la fois, passages faits (jour, note) ou sautés, série et meilleure série, pause et arrêt. Page Aujourd'hui (todos et routines : en retard, aujourd'hui, 7 prochains jours, « Sans échéance » replié, filtre par étiquette), page Toutes les tâches (recherche texte sans accents ni majuscules, filtres par type, état et étiquette), page Routines, page Projets (sous-projets à profondeur libre, par exemple Terrain › Chalet › Plafond ; avancement : todos faits sur todos non abandonnés, sous-projets compris ; terminer un projet laisse ses todos et ses sous-projets ouverts), une page par todo, par routine et par projet |
| Santé | Privée au compte (un autre membre du foyer ne la voit pas) ; fichiers chiffrés sur le serveur. Compléments : dose par jour et unité, moment, conditionnement (contenu, prix, magasin), liens d'achat, à l'année ou en cure répétée après une pause ; une coche par jour, série, 14 derniers jours ; coût par mois calculé (cures lissées) et total. Symptômes : liste personnelle (physique ou mental, proposée au départ), saisie à tout moment (intensité 1 à 10, jour, heure, note) et bilan du jour où « rien à signaler » compte ; journal et 14 derniers jours. Analyses : marqueurs avec unité, plage du labo, cible personnelle, fréquence, bilans et explications (à quoi il sert, si trop bas, si trop haut ; saisies à la main ou par Claude) ; analyses datées avec une valeur par marqueur ; position (labo, cible ; « dans la norme du labo, sans cible » quand aucune cible n'est fixée), tendance, marqueurs à faire ou refaire, nombre de marqueurs hors de la cible et sans cible ; page Marqueurs avec recherche et filtres par position de la dernière valeur (dans ta cible, hors de ta cible, dans ou hors de la norme du labo, sans cible), par suivi (à faire ou refaire, en retard, jamais mesuré, à jour) et par bilan, chaque filtre affichant son nombre. Mesures corporelles (poids, tour de taille, fréquence cardiaque au repos proposés) avec une cible personnelle facultative, position de chaque valeur et évolution ; la fréquence cardiaque au repos reprend chaque jour celle de la Garmin (liaison réglable dans la mesure ; une valeur notée à la main le même jour l'emporte). Documents (ordonnance, compte rendu, résultat, bilan, autre) avec date, médecin ou labo, notes et fichiers chiffrés (photos prises ou choisies, PDF, texte TXT/CSV/TSV/JSON, Word, Excel, OpenDocument, ZIP ; au moins un fichier, document créé avec ses fichiers en une fois, barre de progression avec le pourcentage envoyé et fenêtre figée pendant l’envoi) ; recherche et filtre par type ; un résultat se relie aux analyses saisies (à la main ou par Claude, l'API ne lit jamais les fichiers). Rendez-vous (jour, heure, médecin, motif, lieu, lien Doctolib ou autre pour reprendre rendez-vous, compte rendu relié) à venir et passés ; LifeOS ne se connecte à aucun site de réservation. Page Aujourd'hui avec les compléments du jour par moment, le bilan du jour, les marqueurs à refaire et les prochains rendez-vous. Sommeil et récupération importés de Garmin (nuit et phases, score, FC au repos, HRV et sa plage habituelle, Body Battery, stress, pas, respiration, réponses brutes de Garmin gardées) sur 4 semaines, 3 mois ou 1 an ; seule partie de la santé que l'agent de planification pourra lire |
| Budget | Privé au compte. Lignes prévues rangées par poste : fixe (montant attendu), enveloppe (plafond remis à zéro chaque mois), extra (non planifié, suivi seul), hors budget (virements entre ses comptes, avances) ou revenu ; montant par mois, par an ou tous les N mois, un changement valant à partir d'un mois choisi ; repère « à diminuer » ; une ligne peut prendre comme prévu le coût par mois des compléments, lu dans le contrat de la Santé ; arrêt à partir d'un mois. Opérations importées d'un relevé OFX (format BoursoBank, OFX 1 accepté aussi) : une opération déjà importée n'est jamais recréée (identifiant bancaire), la date d'achat est lue dans le libellé des paiements par carte, le solde du relevé est gardé ; saisie à la main ; étalement d'un achat sur 1 à 36 mois. Règles « libellé contient … » (sans majuscules ni accents, dépenses, revenus ou les deux), dans un ordre modifiable, appliquées à l'import et aux opérations non classées ; rangement à la main avec création de règle, ou par Claude. Pages Mois (revenus, dépenses, reste, extras en réel et en prévu, enveloppes, postes et lignes avec écart, non classées), Opérations (import, filtres toutes, non classées, étalées, recherche), Lignes prévues, une page par ligne (12 mois, opérations, règles), Règles, Évolution (dépenses par poste et par mois, extras, lignes à diminuer) |
| Lecture | Menu « Loisirs ». Bibliothèque du profil principal : titre, auteurs, couverture (envoyée ou trouvée par Claude), format (papier, liseuse, audio, BD / manga), genres libres du foyer, série et tome (décimal permis), remarques, citations avec emplacement facultatif. État calculé par la dernière lecture : à lire, en cours, lu, arrêté (raison facultative) ou pas envie (livre jamais commencé, écarté exprès) ; une lecture en cours à la fois ; relire ou reprendre ajoute une lecture datée ; une lecture passée peut être sans dates ; note 0 à 10 et avis par lecture terminée. Page Lecture (onglets par état, « Tous » sans « Pas envie », recherche sans accents ni majuscules sur titre, auteurs, série et genres, filtres par format et genre, grille de couvertures ou liste), une page par livre (actions selon l'état, note sur 10 de la dernière lecture terminée sous l'état, changée d'un clic sur dix étoiles (re-cliquer l'étoile retire la note ; 0 se choisit dans la fenêtre de la lecture), lectures, citations, remarques), page Séries et une page par série (tomes dans l'ordre, lus, à lire et manquants quand le nombre de tomes est connu). Claude ajoute les livres (import d'une liste collée, un livre à la fois), les range et conseille la suite ; l'API n'appelle aucune base de livres. Pas de séances, minutes ni pages |
| Films et séries | Menu « Loisirs ». Bibliothèque du profil principal : film ou série, titre, année, affiche (envoyée ou trouvée par Claude), genres libres du foyer, remarques ; durée d'un film ; statut de production d'une série (en production, terminée, annulée : arrêtée sans vraie fin). Séries en saisons et épisodes (titre et date de diffusion facultatifs ; « Ajouter une saison » de N épisodes, Claude remplit titres et dates), suivies épisode par épisode : une coche datée par épisode, « Vu jusqu'ici » qui coche aussi ceux d'avant, épisode suivant. État calculé par les visionnages : suggéré, à voir, en cours, à jour (série en production dont tous les épisodes connus sont vus), vu, abandonné (l'utilisateur a arrêté, raison facultative) ou pas pour moi ; un visionnage en cours à la fois, daté, avec note 0 à 10 et avis à la fin, et une note facultative par saison ; revoir une série repart de zéro en gardant l'historique, reprendre une série abandonnée garde ses coches ; au dernier épisode d'une série terminée ou annulée, LifeOS propose de clore le visionnage. Page Films et séries (séries en cours en tête avec « Vu » pour l'épisode suivant, onglets par état dont « Suggérés » avec la raison de Claude, « Accepter » ou « Pas pour moi », recherche sans accents ni majuscules, filtres films, séries, séries annulées et genres, grille d'affiches ou liste, chaque titre avec une coche « Vu » qui le marque vu aujourd'hui ou retire ce visionnage), une page par titre (actions selon l'état, note sur 10 du dernier visionnage vu sous l'état, changée d'un clic sur dix étoiles (re-cliquer l'étoile retire la note ; 0 se choisit dans la fenêtre du visionnage), saisons repliables avec leurs épisodes à cocher et leur note, visionnages, remarques). Notes du public ([ADR 0027](architecture/decisions/0027-public-ratings-from-rating-sites.md)) : à l'ajout, l'API cherche le titre sur TMDB (en français, avec l'année et le type), puis demande à OMDb les notes IMDb, Rotten Tomatoes et Metacritic ; l'affiche TMDB est prise si le titre n'en a pas ; un site qui ne répond pas n'empêche pas l'autre ; relance toutes les heures des titres manqués et rafraîchissement tous les 30 jours ; sur la fiche, une pastille par site et la fenêtre « Notes du public » pour redemander ou corriger le titre trouvé (adresse de la bonne page TMDB) ; sans clé TMDB ni OMDb, rien n'est cherché. Claude ajoute les titres et les épisodes, importe une liste collée et range ses suggestions dans « Suggérés » |
| Accueil | Page Aujourd'hui, ouverte au lancement ([ADR 0021](architecture/decisions/0021-today-home.md), [ADR 0023](architecture/decisions/0023-navigation-and-day.md)). Saisie rapide ([ADR 0023](architecture/decisions/0023-navigation-and-day.md)) : barre « Noter… » en bas sur téléphone, bouton en haut sur ordinateur ; un todo (titre ; aujourd'hui, demain, ce week-end ou sans date) ou un symptôme (type et intensité, maintenant), « Détails… » ouvre la fenêtre complète. Puis : la nuit en une ligne, puis ce qu'il reste à cocher rangé par moment (en retard, matin, midi, dans la journée, soir : todos, routines du foyer et routines sportives dans leur moment facultatif, défis avec « +n » et « ⋯ », compléments dans leur moment), le reste replié dans « Fait aujourd'hui » d'où l'on peut décocher ; puis le détail de la nuit (ordinateur), l'énergie, les séances du jour, l'avancement des objectifs de la semaine, les pas, et un bandeau quand Garmin attend un code |
| Import Garmin | Service `garmin-sync` (conteneur à part, bibliothèque non officielle python-garminconnect à version figée) qui lit Garmin Connect à 7 h, 13 h, 19 h et 23 h ou à la demande et écrit par les endpoints d'import avec un jeton d'import ; l'API n'appelle jamais Garmin ; historique complet au premier lancement (sommeil remonté par tranches de 60 jours à chaque synchro) |

Navigation ([ADR 0023](architecture/decisions/0023-navigation-and-day.md)) : sur ordinateur, un menu à gauche avec Aujourd'hui (lien direct) puis un groupe par domaine
(Alimentation, Sport, Tâches, Santé, Budget, Loisirs) qui s'ouvre sur ses pages, Paramètres et compte en bas ; seul le groupe de la page
courante est ouvert. Sur téléphone, une barre d'onglets en bas (Maintenant, Tâches, Sport, Alimentation, Plus) ; le téléphone s'ouvre sur
« Maintenant » ([ADR 0024](architecture/decisions/0024-iphone-web-app.md)) : le moment présent en grandes tuiles (routine à démarrer,
défi avec « +n », prises du moment, nuit), puis ce qui est en retard et ce qui reste à partir de maintenant, et un lien vers
toute la journée ; « Plus » ouvre une
feuille avec Santé, Budget, Lecture, Films et séries, Paramètres et la déconnexion ; les pages d'un domaine sont des puces sous la barre du haut, qui
donne le titre de la page et, sur une page détail, une flèche de retour. Chaque onglet rouvre la page qui y était laissée.
Sur ordinateur, un todo, une routine du foyer ou un complément s'ouvre dans un panneau à droite de sa liste (« Page
complète », Échap pour fermer) ; Ctrl K (ou la loupe, aussi sur téléphone) ouvre une palette pour aller à une page, trouver
un todo, une routine, une recette, un aliment, un livre, un film ou une série, ou un complément, ou créer un todo. Seul le
contenu de la page défile. Tout ce qui se coche (accueil, pages du jour de Tâches, Sport et Santé, listes de
todos, routines et compléments) a la même ligne : case, point de couleur du module ou photo, détails, action ; sur téléphone, glisser la ligne vers la
gauche la coche et un appui long reporte un todo ou saute une routine du foyer ; sur ordinateur, ↑ ↓ et Espace ; un défi se remplit
par « +n » (dernière série du jour) ou « ⋯ ». Une coche s'affiche aussitôt, les chargements montrent des emplacements gris, une fine barre en haut de l'écran signale toute requête à l'API de plus de 300 ms, et l'interface tutoie. Tous les écrans (Alimentation, Sport, Tâches, Santé, Paramètres, connexion) utilisent
Angular Material 3 avec le thème LifeOS et les icônes Material Symbols
([ADR 0016](architecture/decisions/0016-angular-material-ui-kit.md)) : chaque liste commence
par une zone de recherche et de filtres, chaque création ou modification s'ouvre dans une
fenêtre, plein écran sur téléphone. L'interface passe en mode sombre quand le système
(ordinateur ou iPhone) l'est.

Modèle : [02-core-model.md](02-core-model.md). Code découpé en modules (ADR 0009) :
Foyer, Alimentation, Sport, Tâches et Santé, chacun avec son schéma PostgreSQL, et le module de synthèse Budget (schéma `budget`), qui ne lit les autres que par leurs contrats publiés ; tests d'architecture
côté backend et Angular.

## Ce qui n'existe pas

Semainier (retiré, [ADR 0008](architecture/decisions/0008-remove-week-planner.md)),
import Strava ou Apple Santé, import manuel de fichiers FIT, courbes détaillées d'une séance (GPS, tours), propositions, agent IA, agenda externe, hors ligne
au-delà de l'accueil. Stock et liste de courses sont hors périmètre ; l'API n'appelle une source externe que si un ADR le décide (notes du public des films et séries, ADR 0027).

## Écarts connus avec la cible

- iPhone : le widget « prochain événement » est vide et son code Swift reste à
  retirer ; voir [ios-v1.md](ios-v1.md). Traité à l'étape 6.
- Routes de l'API : préfixes inégaux (`/api/foods` et `/api/sport-templates` à côté de
  `/api/sport/...`, `/api/health/...`). Harmonisées à l'étape 6, avec la recompilation de
  l'app iPhone qui embarque son propre front.

## Technique

Angular 22 (`src/frontend-angular`), aussi empaqueté pour iPhone avec Capacitor 7.
Le site s'installe sur l'écran d'accueil comme une web app (manifeste, icônes, plein
écran) ; installé, ou dans l'app iPhone, il rouvre sur la dernière page visitée si elle
date de moins de 12 h, sinon sur « Aujourd'hui ». Hors ligne ([ADR 0024](architecture/decisions/0024-iphone-web-app.md)) : la web app
s'ouvre sans réseau (service worker), l'accueil montre la dernière copie de la journée gardée sur l'appareil avec un bandeau
« Hors ligne », et ses coches (todo, routine du foyer, complément) attendent le réseau puis partent avec leur jour ; la
déconnexion efface ces copies. Une nouvelle version est prise à l'ouverture ou au retour sur l'app (rechargement
automatique, ou « Recharger » si l'app est en cours d'usage). L'app Capacitor n'a pas de service worker. Notifications (même ADR) : Paramètres ›
Notifications règle les heures du matin, du midi et du soir (sans heure, pas de rappel), quatre rappels (compléments du
moment, routines sportives, tâches du jour le matin, bilan du soir) et abonne l'appareil en Web Push (iPhone : iOS 16.4 et la
web app ajoutée à l'écran d'accueil) ; l'API envoie chaque rappel une fois par jour, seulement s'il reste quelque chose,
en lisant les contrats de Tâches, Sport et Santé. Sans clés VAPID sur le serveur, les notifications sont indisponibles.
API ASP.NET Core / EF Core / PostgreSQL (`src/backend`). L'API connecte avec Google
et émet ses propres jetons ([ADR 0011](architecture/decisions/0011-conversational-assistant-mcp.md),
[guide](google-oauth.md)). Schéma d'ensemble : [architecture/overview.md](architecture/overview.md).

Une fusion dans `main` publie les images Docker, que le serveur récupère seul :
c'est un déploiement. Les migrations s'appliquent au démarrage de l'API ;
l'utilisateur sauvegarde PostgreSQL et les volumes de fichiers avant (dont `lifeos_garmin_tokens`).
Chaque dossier de fichiers de l'API est un volume Docker nommé (`docker-compose.yaml`) ; l'image ne
déclare aucun volume anonyme et, dans un container, l'API refuse de démarrer tant qu'un de ces dossiers
n'est pas monté (`StorageVolumes`, vérifié par les tests d'architecture). Les clés ASP.NET Data Protection
(cookie de session) en font partie : volume `lifeos_dataprotection_keys`, chiffrées avec une clé dérivée de
`AUTH_ENCRYPTION_KEY`, elles survivent aux mises à jour.
