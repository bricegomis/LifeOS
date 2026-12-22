# Catalogue partagé d'exercices (ADR 0028)

- Source : [free-exercise-db](https://github.com/yuhonas/free-exercise-db), commit
  `f00c92c7dcf1216a928a52c3706c7ce8e2f71ed5`, déclaré domaine public (Unlicense). L'origine des photos n'est pas
  documentée par le dépôt ; risque jugé faible pour un usage privé du foyer (décision du 2026-12-02).
- `exercises.json` : les 876 exercices traduits une fois en français (nom, consigne en étapes) et classés avec les
  codes de `ExerciseCatalog` (36 muscles, type, contraction, niveau, maison ou salle, matériel).
- `photos/{id}_{n}.jpg` : leurs photos réduites à 400 px (n = 0 départ, 1 arrivée).
- Données figées : l'API ne va jamais les chercher dehors. `ExerciseCatalogTests` vérifie que chaque entrée respecte
  les listes fixes et que ses photos existent.

# Chiffres de « Où j'en suis » (ADR 0045)

`standing.json` : les chiffres publiés auxquels la page se compare, chacun avec sa source. Aucune donnée personnelle. Il se
modifie par une PR après lecture de la source ; un chiffre sans source solide n'y entre pas. Les VO2max viennent du registre
FRIEND 2022 (tapis), reprises du programme public
[FRIENDanalysis](https://github.com/JimPeterman/FRIENDanalysis) ; `SportStandingTests` vérifie le fichier.
