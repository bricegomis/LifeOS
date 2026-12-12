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

Contenu : les fiches de l'utilisateur rendues génériques (2026-12-09), puis revues une à une le 2026-12-12 (`reviewedOn`).

- **Plages** : celles des comptes rendus de laboratoires français pour un adulte (homme pour les marqueurs qui dépendent du
  sexe) ; bandes femme seulement là où une recommandation donne un seuil par sexe (hémoglobine et ferritine de l'OMS, ALAT de
  l'ACG). Pour une femme, les autres marqueurs sexués n'ont pas de plage du catalogue : la plage du compte rendu place la
  valeur. Pas de bande enfant : la santé suit le profil du compte, un adulte.
- **Cibles** : celles de la formation Centenaire, gardées comme cibles par défaut (ADR 0033, partie 4) ; quand une
  recommandation dit autre chose, la fiche cite la recommandation avec ses chiffres, sans remplacer la cible. Exception :
  « Cholestérol non-HDL », cible ESC/EAS du risque cardiovasculaire modéré (< 1,30 g/L) ; le catalogue n'a pas de niveau de
  risque, une cible plus basse se règle en cible personnelle.
- **Fréquences** : une fois pour ce qui ne change pas (Lp(a), sérologies, anticorps), tous les 3 ans pour la glycémie et
  l'HbA1c (HAS, ADA : dépistage d'un adulte à résultat normal), sinon une fois par an, choix du projet faute de
  recommandation pour un adulte sans maladie.
- **Dépistage recommandé** : bilan lipidique (homme dès 40 ans, femme dès 50, ESC 2021), Lp(a) une fois (EAS 2022),
  glycémie dès 45 ans (HAS, en cas de facteur de risque, que le catalogue ne peut pas savoir). Les hépatites B et C ne sont
  pas « à faire » pour tous : la HAS les propose selon les facteurs de risque. Le PSA n'est pas recommandé (HAS).
- **Sources** : chaque lien a été ouvert et son titre vérifié (PubMed, HAS, OMS, KDIGO) ; un chiffre cité dans une note
  vient du résumé ou du texte de la source. La recommandation HAS de 2017 sur les dyslipidémies, abrogée en 2018, n'est plus
  citée.

## Cibles qui s'écartent des recommandations

Gardées telles quelles par décision de l'utilisateur (2026-12-12) ; chaque fiche cite la recommandation à côté de la cible.
Les revoir ici, puis dans `markers.json`, si une meilleure source les remplace.

| Marqueur | Cible du catalogue (formation Centenaire) | Ce que disent les recommandations |
| --- | --- | --- |
| Cholestérol LDL | 1,00 – 2,00 g/L | ESC/EAS 2019 : < 1,16 g/L à risque faible, < 1,00 modéré, < 0,70 élevé, < 0,55 très élevé ; la borne haute dépasse l'objectif du risque faible |
| Cholestérol total | 1,60 – 2,80 g/L | ESC/EAS 2019 : pas d'objectif sur le total, la décision repose sur le LDL et le risque global |
| Vitamine D | 70 – 100 ng/mL | Endocrine Society 2024 : pas de dosage de routine, aucune valeur optimale établie ; 100 ng/mL est le seuil de surdosage de beaucoup de laboratoires |
| Vitamine B12 | 900 – 1000 pg/mL | BSH 2014 : carence probable sous 200 pg/mL, aucune cible haute ; au-dessus des plages des laboratoires (197 – 771) |
| Testostérone totale | 7 – 9 ng/mL | Travison 2017 : 2,64 – 9,16 ng/mL chez l'homme jeune en bonne santé, médiane 5,3 |

Une cible plus basse ou plus haute pour soi se règle en cible personnelle, avec sa raison, sans toucher au catalogue.

