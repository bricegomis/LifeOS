# Catalogue commun des marqueurs (ADR 0033)

`markers.json` est le catalogue des marqueurs de santé communs à tous les comptes, livré avec l'API et lu une fois au
démarrage par `MarkerCatalogData` (l'API refuse de démarrer si `MarkerCatalogRules.Problems` y trouve une erreur). Il ne
contient aucune donnée personnelle. Il se modifie par une PR, jamais depuis l'application.

Une entrée :

- `key` : identifiant stable (`a-z`, chiffres, tirets), jamais renommé : l'identifiant du marqueur d'un compte en dérive ;
- `name`, `aliases` (autres noms d'un compte rendu), `unit` (unité de référence), `panels` (bilans) ;
- `units` : autres unités acceptées ; `factor` tel que valeur × facteur = valeur dans l'unité de référence (facteur exact :
  masse molaire ou puissance de dix), ou `formula` `ifcc_to_ngsp` (HbA1c, mmol/mol vers %). Une unité absente est refusée ;
- `description`, `whenLow`, `whenHigh` : textes informatifs ;
- `ranges` : plages du labo et cibles par `sex` (`homme`, `femme`, `tous`) et tranche d'âge (`ageFrom` inclus, `ageTo`
  exclu, en années) ; la bande la plus précise l'emporte ;
- `frequencyMonths` (0 = une fois) et `screening` (à qui un marqueur jamais mesuré est proposé « à faire ») ;
- `sources` (`title`, `url` https, `kind` : recommandation, etude, revue, formation, laboratoire ; `supports` : plage, cible,
  frequence, depistage, texte ; `note`) et `reviewedOn` (dernière revue de la fiche).

Premier contenu (2026-12-09) : les fiches de l'utilisateur rendues génériques. Plages des comptes rendus de laboratoires
français pour un adulte ; cibles de la formation Centenaire ; pour les marqueurs qui dépendent du sexe, plages et cibles
données pour un homme seulement. `reviewedOn` reste vide jusqu'à la passe de sourcing, qui ajoutera les bandes femme et
enfant, les sources officielles et les fréquences recommandées.

« Cholestérol non-HDL » fait exception : plage d'un compte rendu Bioliance et cible ESC/EAS du risque cardiovasculaire
modéré (< 1,30 g/L) ; le catalogue n'a pas de niveau de risque, une cible plus basse se règle en cible personnelle.
