# ADR 0022 — Lecture : une bibliothèque de livres lus, à lire ou écartés

Statut : accepté, 2026-11-28. Étape 8 de la [roadmap](../../01-roadmap.md). Maquette validée le 2026-11-28 (canevas des
maquettes, « Lecture — ordinateur » et « Lecture — smartphone ») ; livré en code le même jour. Étendu le 2026-12-08
(demande de l'utilisateur) : la page devient « Livres et BD », les séries y sont un onglet (plus de page Séries à part) et
une série a sa jaquette. Aligné le 2026-12-22 sur la norme des bibliothèques
([ADR 0041](0041-library-norm.md)) : Claude suggère des livres, à accepter ou à écarter.
Applique l'[ADR 0009](0009-modular-monolith-and-planning-core.md) (module à part, contrat publié),
l'[ADR 0011](0011-conversational-assistant-mcp.md) (outils de l'assistant, l'API n'appelle aucun
service externe) et l'[ADR 0016](0016-angular-material-ui-kit.md) (UI kit).

## Contexte

L'utilisateur veut savoir ce qu'il a lu, ce qu'il veut lire et ce qu'il a écarté, et que Claude
puisse lui conseiller la prochaine lecture. Pour une première version, il ne veut ni minutes, ni
pages, ni séances de lecture : seulement une liste de livres bien tenue.

## Décision

### Périmètre de la V1

- Une **bibliothèque de livres**, avec un état par livre.
- Pas de séances de lecture, de minutes, de pages lues ni d'avancement en pourcentage.
- Pas d'objectif en V1. L'objectif « temps de lecture par jour » (série et jokers, comme les
  défis du Sport) est prévu pour une V2, avec les séances ; il demandera son propre cadrage.
- Un profil sur chaque donnée ; seul l'utilisateur principal est affiché (comme le Sport). Les
  données sont filtrées par foyer.

### Livre

- **Titre** (obligatoire), **auteurs** (texte libre, un ou plusieurs), **couverture** facultative
  (image stockée comme celles des aliments, trouvée par Claude ou envoyée à la main).
- **Format** : papier, liseuse, audio ou BD / manga.
- **Genres** : étiquettes libres du foyer, plusieurs par livre.
- **Série** facultative et **numéro de tome** (décimal permis : 1, 2, 2.5).
- **Notes** libres et **citations** (texte, emplacement facultatif en texte libre : « p. 42 »,
  « chap. 3 »).

### État et lectures

Un livre a un **état** affiché, calculé à partir de ses lectures :

| État | Quand |
| --- | --- |
| Suggéré | proposé par Claude avec sa raison, aucune lecture, pas encore de réponse |
| À lire | aucune lecture, et le livre n'est ni suggéré ni écarté |
| Pas envie | aucune lecture, écarté exprès (raison facultative) |
| En cours | une lecture est commencée et pas terminée |
| Lu | la dernière lecture est terminée |
| Arrêté | la dernière lecture est arrêtée (raison facultative) |

Une **lecture** a une date de début et une date de fin facultatives pour une lecture passée (on peut ajouter un livre
lu il y a longtemps sans dates, ou avec l'année seule saisie comme 1er janvier ; une lecture en cours a toujours son
jour de début), une issue (en cours, lu, arrêté), une **note** facultative de 0 à 10 et un **avis** facultatif. 0 est une note, pas
« non noté ». Relire un livre lu ajoute une nouvelle lecture ; la fiche montre toutes les
lectures datées et la dernière note. Une seule lecture en cours à la fois par livre.

« Pas envie » ne vaut que pour un livre jamais commencé ; il se retire (le livre revient à « À lire ») et commencer une
lecture d'un livre écarté le retire aussi. Une lecture se corrige (dates, note, avis, raison) ou se retire ; un livre et
une série se suppriment (les livres d'une série supprimée restent, sans série).

Une **suggestion** est un livre à l'état « Suggéré », avec sa raison (obligatoire) et son jour. L'accepter le range dans
« À lire » en gardant la raison sur la fiche ; « Pas envie » la refuse ; commencer le livre y répond aussi. Claude peut
suggérer un livre déjà « À lire », jamais un livre lu, commencé ou écarté. Un tome suggéré ne compte pas dans sa série : il y reste
manquant.

### Série

Une série a un nom, un nombre de tomes facultatif, une **jaquette** facultative (envoyée ou trouvée
par Claude, rangée avec les couvertures des livres) et ses livres. Sans jaquette, la série montre la
couverture de son premier tome qui en a une. Sa page montre la jaquette puis les tomes dans
l'ordre avec leur état ; quand le nombre de tomes est connu, les numéros entiers sans livre
apparaissent comme **manquants**.

### Écrans (menu : domaine « Loisirs », entrée « Livres et BD »)

- **Bibliothèque « Livres et BD »** : onglets Tous, Séries, En cours, À lire, Suggérés, Lus, Arrêtés, Pas envie
  (l'onglet est gardé dans l'adresse, `?tab=series`) ; recherche texte sans accents ni majuscules
  (titre, auteur, série ; nom pour les séries), filtres par format, « Aimé » (7 ou plus) et genre, tri par titre, note ou dernière lecture pour les livres ; grille
  de couvertures ou liste ; bouton d'ajout d'un livre, ou d'une série sur l'onglet Séries.
- **Onglet Suggérés** : une carte par suggestion, avec sa raison, « Accepter » et « Pas envie » ; seule la recherche y filtre. « Tous »
  laisse les suggestions et les « Pas envie » de côté. Le nombre de suggestions s'affiche dans « À traiter » ([ADR 0034](0034-notifications.md)).
- **Onglet Séries** : les séries du foyer avec leur jaquette, les tomes lus sur le total et les
  manquants ; il remplace l'ancienne page Séries (`/reading/series` y renvoie).
- **Fiche livre** : couverture, état et actions (Accepter, Commencer, Terminé, Arrêter, Relire, Pas envie),
  lectures datées avec note et avis, citations, notes ; modifications en popups.
- **Page par série** : jaquette, tomes dans l'ordre, lus, à lire et manquants ; la popup de
  modification change le nom, le nombre de tomes et la jaquette.

Pas de bilan en V1. L'accueil « Aujourd'hui » ne change pas : il n'y a rien à cocher chaque jour.

### Assistant (outils MCP)

- Rechercher, créer et modifier livres, séries, lectures et citations ; changer l'état ;
  couverture d'un livre ou jaquette d'une série par URL. Les suppressions de livres et de séries restent à l'interface.
- **Conseil** : Claude lit la bibliothèque, les notes, les avis et les « pas envie », puis
  range ses idées dans « Suggérés » (`suggest_book`) ; il les accepte ou les écarte quand l'utilisateur le lui dit.
- **Import d'une liste** : l'utilisateur colle une liste ou une capture (Goodreads, Babelio…),
  Claude crée les livres par les outils. L'API n'importe aucun fichier et n'appelle aucune base
  de livres.
- Claude ne relie jamais un livre à un autre par le nom tout seul : avant de créer, il cherche
  et demande en cas de doute (doublon possible).

## Conséquences

- Nouveau module Lecture (tables et schéma propres, contrat publié, isolation par foyer testée,
  test d'architecture). Nouveau volume d'images `lifeos_book_images`, à ajouter aux sauvegardes.
- Contrat de lecture publié : livres en cours, lectures terminées par jour et par profil, nombre de suggestions en attente.
- Films et séries (étape 9) rejoindra le domaine « Loisirs » du menu.
- La V2 (séances, minutes, objectif de temps par jour, bilan) demandera son propre cadrage.
