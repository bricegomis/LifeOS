# ADR 0027 — Notes du public des films et séries, récupérées par l'API

Statut : accepté, 2026-11-30 (décision de l'utilisateur). Étend l'[ADR 0025](0025-films-and-series-module.md) et
précise l'[ADR 0011](0011-conversational-assistant-mcp.md) § 4.

## Contexte

L'utilisateur veut voir sur chaque film et chaque série la note du public, récupérée automatiquement à l'ajout à partir
du titre, avec la base la plus fournie pour les titres français, et une deuxième source si la première ne répond pas.

Jusqu'ici, l'ADR 0011 disait « l'enrichissement est fait par l'assistant, jamais par l'API ». L'utilisateur précise le
sens de la règle : ce qui est interdit à l'API, c'est d'appeler un **fournisseur d'IA** (ADR 0009). Appeler une API de
données publiques (notes, affiches, et plus tard par exemple Open Food Facts) est permis, chaque fois par un ADR qui dit
quelle source, pour quoi faire et ce qui se passe quand elle ne répond pas.

## Sources

- **AlloCiné** et **SensCritique** : les plus fournis en français, mais sans API publique (il faudrait lire leurs pages,
  ce qui casse souvent et va contre leurs conditions). Écartés.
- **TMDB** (themoviedb.org), en premier : API officielle et gratuite avec une clé, titres et recherche en français, séries
  françaises bien couvertes. Donne son identifiant, la note de ses utilisateurs sur 10 avec le nombre de votes,
  l'identifiant IMDb et une affiche.
- **OMDb** (omdbapi.com), en second : gratuit jusqu'à 1 000 requêtes par jour. Donne la note **IMDb** (sur 10, avec les
  votes), **Rotten Tomatoes** (pourcentage de critiques positives, souvent absent pour les séries) et **Metacritic** (sur
  100). Il cherche mal avec un titre français : il est interrogé avec l'identifiant IMDb donné par TMDB, sinon avec le titre
  original et l'année.

## Décision

- Un titre garde son **identifiant TMDB**, son **identifiant IMDb**, les notes TMDB et IMDb (sur 10, une décimale, avec
  les votes), Rotten Tomatoes et Metacritic (sur 100), et la date à laquelle les sites ont répondu. Ce ne sont pas les notes
  de l'utilisateur : ses visionnages et ses saisons gardent les siennes.
- **À l'ajout** d'un titre (application ou assistant), l'API cherche sur TMDB en français avec le titre, l'année et le type
  (film ou série) ; parmi les résultats, celui dont le titre (ou le titre original) est exactement le même, sinon le
  premier ; sans résultat avec l'année, un résultat à un an près. Puis elle demande les notes à OMDb.
- **Si un site ne répond pas** (panne, clé refusée, limite atteinte), l'autre répond quand même, les notes déjà connues de
  ce site restent, et le titre est redemandé à la relance suivante. Un échec ne bloque jamais l'ajout.
- **Affiche** : si le titre n'en a pas, celle de TMDB est téléchargée et rangée comme une affiche envoyée (volume
  `lifeos_screen_images`). Une affiche déjà là n'est jamais remplacée.
- **Résumé** (extension du 2026-12-12, demande de l'utilisateur) : la même réponse de TMDB en français donne le synopsis,
  gardé comme résumé du titre et affiché sur sa page (« Résumé », mention « Synopsis TMDB »). Il est rafraîchi à chaque
  réponse de TMDB et oublié avec la correspondance. Un résumé écrit par l'utilisateur (fenêtre « Modifier ») ou par
  l'assistant (`create_screen_title`, `update_screen_title`) n'est jamais remplacé par TMDB ; vidé, celui de TMDB est
  redemandé aussitôt. Sans synopsis français sur TMDB, pas de résumé (aucune traduction, aucun repli sur l'anglais). Les titres déjà
  là sont redemandés par la relance horaire pour recevoir le leur.
- **Changer le titre ou l'année** d'une fiche oublie la correspondance : le titre est cherché à nouveau.
- **Correction** : si TMDB a trouvé un autre film ou une autre série, l'utilisateur colle l'adresse de la bonne page
  TMDB (ou son numéro) dans la fenêtre « Notes du public » de la fiche ; l'assistant peut faire de même
  (`refresh_screen_title_ratings`). La même fenêtre redemande les notes tout de suite. L'assistant peut aussi redemander 50 titres
  en un appel (`refresh_screen_titles_batch`, une ligne de résultat par titre ; sautés s'ils ont été vérifiés depuis moins de
  24 h, sauf `force`, ou s'ils ont déjà un résumé avec `onlyMissingSummary`).
- **Relance** : toutes les heures, l'API redemande les titres jamais trouvés à cause d'une panne et rafraîchit ceux vus il
  y a plus de 30 jours, 30 titres à la fois.
- **Clés** : `PublicRatings__TmdbApiKey` (clé v3 ou jeton de lecture v4) et `PublicRatings__OmdbApiKey`, facultatives.
  Un site sans clé n'est jamais appelé ; sans aucune clé, rien n'est cherché et le bouton répond que les notes ne sont pas
  configurées. TMDB demande d'être cité : la fiche affiche « TMDB » sur sa note, avec un lien vers sa page.
- **Affichage** : sur la fiche du titre, une pastille par site qui a une note (TMDB et IMDb avec un lien vers leur page).
  Rien sur la grille de la bibliothèque en V1.

## Conséquences

- L'API appelle deux sites externes (`api.themoviedb.org`, `www.omdbapi.com`) et télécharge les affiches depuis
  `image.tmdb.org`. Le serveur doit pouvoir les joindre.
- Le rapprochement par le titre se fait dans l'API pour ces sites seulement ; il reste interdit entre les données de LifeOS
  (aliments, produits, recettes).
- La règle « l'API n'appelle aucun fournisseur d'IA » (ADR 0009) ne change pas.
