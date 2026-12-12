# ADR 0033 — Santé : catalogue commun de marqueurs sourcés

Statut : accepté, 2026-12-09 (validé par l'utilisateur) ; code livré le 2026-12-09, passe de sourcing livrée le 2026-12-12 (bandes femme là où une recommandation les donne, pas de bande enfant ; voir `Api/Health/Catalog/README.md`). Pas de maquette (décision de l'utilisateur, 2026-12-09 : l'écran change
peu). Étend l'[ADR 0018](0018-health-module.md) (marqueurs et analyses) sur le modèle des exercices communs
de l'[ADR 0028](0028-exercises-by-muscle.md) ; applique l'[ADR 0009](0009-modular-monolith-and-planning-core.md),
l'[ADR 0011](0011-conversational-assistant-mcp.md) (assistant) et l'[ADR 0016](0016-angular-material-ui-kit.md)
(UI kit).

## Contexte

Aujourd'hui un marqueur appartient au profil : nom, unité, plage du labo, cible, fréquence, bilans et
trois textes (à quoi il sert, si trop bas, si trop haut), tout saisi à la main ou par l'assistant.
L'utilisateur en a construit environ 70, avec des cibles tirées de la formation Centenaire d'Albin
Périgault (valeurs optimales pour un homme) et des textes non sourcés.

Un deuxième compte teste l'application (un collègue, surtout le sport pour l'instant). Un nouvel
arrivant n'a aucun marqueur et devrait tout refaire, alors que l'essentiel est le même pour tout le
monde : ce que mesure la ferritine, sa plage, sa cible, quand la refaire.

Ce qui varie vraiment (échange du 2026-12-09) :

- **Les plages de référence** dépendent du **sexe** (hémoglobine, hématocrite, ferritine, créatinine,
  acide urique, GGT, hormones), de l'**âge** (PSA, phosphatases alcalines, créatinine, SHBG, IGF-1,
  DHEA-S ; toute l'hématologie chez l'enfant) et, pour les dosages immunologiques (TSH, B12, folates,
  ferritine, testostérone, insuline, anticorps), de la **méthode du laboratoire**.
- **Certaines cibles dépendent du risque de la personne** : la cible de LDL des recommandations
  européennes va de 1,16 à 0,55 g/L selon le risque cardiovasculaire, et un médecin peut en fixer une.
- **La fréquence** : pour un adulte sans maladie, il n'y a pas de consensus pour un bilan annuel
  complet ; les recommandations disent quoi dépister, à partir de quel âge et à quel rythme (bilan
  lipidique, glycémie, hépatite C une fois, Lp(a) une fois…).
- **Les unités** changent d'un labo à l'autre (g/L ou mmol/L, ng/mL ou nmol/L) ; la plupart se
  convertissent par un facteur exact tiré de la masse molaire.

## Décision

### 1. Des marqueurs communs, livrés avec l'API

- Un **catalogue de marqueurs** est livré avec l'API (`Api/Health/Catalog/markers.json`), comme le
  catalogue d'exercices. L'API ne va jamais le chercher dehors.
- L'API le lit au démarrage (elle refuse de démarrer s'il est invalide) et le garde en mémoire : les fiches
  ne sont pas copiées en base. Chaque compte n'a en base, pour un marqueur commun, qu'une **ligne de suivi**
  (sa clé, ses réglages personnels, suivi ou non), créée à la première valeur, au premier réglage ou au
  premier suivi, avec un identifiant stable tiré du compte et de la clé (`cholesterol-ldl`) : le même avant
  et après sa création. Une entrée changée est lue telle quelle ; une ligne dont l'entrée a disparu reste
  lisible comme un marqueur du profil (ses valeurs restent).
- Un marqueur commun est **en lecture seule** pour les comptes. Le catalogue se modifie par une PR :
  l'utilisateur demande le changement (une cible, une source), Claude ouvre la PR, l'historique et la
  source restent tracés. Pas d'écran d'administration.
- Un profil voit **tous les marqueurs communs dès le départ** et peut toujours créer **ses propres
  marqueurs**, avec les champs d'aujourd'hui, pour ce que le catalogue n'a pas.
- Le catalogue ne contient aucune donnée personnelle ; il ne touche pas à la confidentialité de la santé.

### 2. Une fiche commune

Chaque entrée du catalogue porte :

- une **clé** stable, un **nom**, des **autres noms** (« ALAT », « SGPT », « TGP »), pour reconnaître la
  ligne d'un compte rendu ;
- une **unité de référence** et les **unités acceptées** avec leur conversion (partie 6) ;
- des **bilans** (hépatique, lipidique, martial…) ;
- les trois **textes** : à quoi il sert, si trop bas, si trop haut ; informatifs, ils ne remplacent pas
  l'avis d'un médecin ;
- des **plages de référence** et des **cibles** par sexe et tranche d'âge (parties 3 et 4) ;
- une **fréquence** et un **dépistage recommandé** (partie 5) ;
- des **sources** : titre, lien, nature (recommandation officielle, étude, revue, formation) et ce
  qu'elles appuient (plage, cible, fréquence, texte) ; le **jour de la dernière revue** de la fiche.

### 3. Plages de référence par sexe et âge, et celle du compte rendu

- Une plage du catalogue s'applique à un **sexe** (homme, femme ou tous) et à une **tranche d'âge**
  facultative (de N à M ans). L'âge est celui du profil **le jour de la valeur**.
- Le **profil du foyer** gagne un **sexe** et une **date de naissance**, facultatifs. Ils servent aussi
  ailleurs (âge d'un enfant pour les films ou les jeux) et sont visibles du foyer, comme le nom du
  profil. Sans eux, seules les plages pour tous et sans tranche d'âge s'appliquent ; le premier catalogue
  donne ses plages à partir de 18 ans, donc la page le dit (« renseigne ton sexe et ta date de naissance »).
  Le sexe et l'âge sont ceux du premier profil du foyer, celui du compte comme partout dans la santé.
- Une **valeur d'analyse** peut garder la **plage écrite sur son compte rendu**. Quand elle existe,
  c'est elle qui place la valeur (sous, dans, au-dessus de la plage du labo), puisque la valeur a été
  mesurée par cette méthode ; sinon, la plage du catalogue pour le sexe et l'âge du profil.

### 4. Cibles : celle du catalogue, et une cible personnelle facultative

- Le catalogue donne une **cible par défaut**, par sexe et tranche d'âge comme les plages, avec sa source.
  Un marqueur peut ne pas en avoir (la position reste « dans la norme du labo, sans cible »).
- Un profil peut fixer une **cible personnelle** (min et/ou max) avec une courte raison (« cible de mon
  cardiologue ») ; elle remplace celle du catalogue pour lui seul. La page dit quelle cible s'applique et
  d'où elle vient.
- Les cibles de la formation Centenaire restent les cibles par défaut tant qu'aucune source meilleure ne
  les remplace, affichées avec leur source. Quand une recommandation officielle dit autre chose, Claude
  le signale et l'utilisateur tranche ; rien n'est remplacé en silence.

### 5. Fréquence et dépistage recommandé

- La **fréquence** du catalogue dit quand refaire un marqueur déjà mesuré (une fois, tous les N mois),
  avec sa source ; une par fiche (pas par sexe ni âge pour l'instant).
- Le **dépistage recommandé** dit à qui proposer un marqueur jamais mesuré (sexe, âge à partir de, à
  jusqu'à) : seul un marqueur recommandé pour le profil s'affiche « à faire » sans valeur. Les autres
  restent disponibles, sans alerte : un nouvel arrivant ne voit pas 70 marqueurs « à faire ».
- Un profil peut fixer sa **propre fréquence** (suivre son LDL plus souvent), qui remplace celle du
  catalogue pour lui ; il peut aussi **ne pas suivre** un marqueur commun (ni alerte, ni liste par défaut).

### 6. Unités et conversions déclarées

- Chaque valeur garde **le nombre et l'unité du compte rendu**, tels quels. Elle est lue dans l'unité de
  référence du marqueur pour la placer, la comparer et tracer la courbe.
- Le catalogue déclare, par marqueur, ses **unités acceptées et leur conversion** : un facteur exact tiré
  de la masse molaire (glucose g/L × 5,551 = mmol/L ; cholestérol g/L × 2,586 ; triglycérides g/L × 1,129 ;
  créatinine mg/L × 8,84 = µmol/L ; 25-OH vitamine D ng/mL × 2,496 = nmol/L ; testostérone ng/mL × 3,467 =
  nmol/L ; B12 pg/mL × 0,738 = pmol/L), une égalité (ferritine ng/mL = µg/L) ou, pour l'HbA1c, la formule
  publiée entre % NGSP et mmol/mol IFCC, codée et testée à part.
- Une unité absente de la liste est **refusée**, jamais devinée. Ne sont pas convertis : les unités
  internationales (TSH, FSH, LH) en masse, et l'insuline entre µUI/mL et pmol/L (facteur variable selon la
  convention).
- C'est une exception voulue à la règle « jamais de conversion inventée » : ces facteurs ne sont pas
  inventés, ce sont des constantes déclarées une par une dans le catalogue, avec leur source. La règle
  reste entière pour les aliments (ni densité, ni poids de pièce).

### 7. Les marqueurs existants

- Chaque marqueur actuel d'un profil peut être **rattaché** à un marqueur commun, par un choix explicite
  (jamais par le nom) : bouton « Rattacher au catalogue » de sa page, ou outil `link_marker_to_catalog`
  quand l'utilisateur l'a validé. L'unité du marqueur doit être une unité acceptée par la fiche.
- Au rattachement : les valeurs passent au marqueur commun avec leur unité ; la **plage du labo** de
  l'ancien marqueur est recopiée sur ses valeurs passées (elle venait des comptes rendus de l'utilisateur) ;
  sa cible et sa fréquence ne deviennent des réglages personnels que si elles diffèrent du catalogue ; ses
  textes cèdent la place à ceux du catalogue. Un marqueur non rattaché reste un marqueur du profil.
- Les liens des variants génétiques (ADR 0026) vers les marqueurs suivent le rattachement.

### 8. Écrans

- **Paramètres, foyer** : sexe et date de naissance de chaque profil.
- **Page d'un marqueur** : en plus d'aujourd'hui, la plage appliquée et son origine (catalogue pour
  « homme, 30-50 ans » ou compte rendu), la cible appliquée et son origine (catalogue ou personnelle), la
  fréquence, les sources avec leurs liens et le jour de revue. Sur un marqueur commun, la fenêtre de
  modification ne propose que les réglages personnels (cible, fréquence, suivi).
- **Saisie d'une valeur** : l'unité parmi les unités acceptées, et la plage du compte rendu, facultative.
- **Page Marqueurs** : les marqueurs communs et ceux du profil dans une seule liste, filtres inchangés,
  plus « non suivis ».

### 9. Assistant

Les outils MCP renvoient, pour chaque marqueur, la plage et la cible appliquées avec leur origine et les
sources. `create_marker` crée un marqueur du profil ; sur un marqueur commun, `update_marker` ne change
que les réglages personnels. Un outil rattache un marqueur du profil à un marqueur commun. Une valeur
d'analyse accepte une unité et la plage du compte rendu. Claude lit le compte rendu, reconnaît la ligne
par les autres noms de la fiche et propose ; l'API ne lit toujours aucun fichier.

## Découpage

1. **Cet ADR**, validé par l'utilisateur.
2. **Code** : catalogue et marqueurs communs, sexe et date de naissance des profils, plages et cibles par
   sexe et âge, plage du compte rendu sur la valeur, réglages personnels, unités et conversions,
   rattachement. Le premier catalogue reprend les fiches actuelles de l'utilisateur (textes, cibles,
   bilans), rendues génériques, sans aucune valeur personnelle.
3. **Passe de sourcing** dans une PR à part : pour chaque fiche, textes revus et plus informatifs,
   sources des plages, cibles et fréquences (recommandations HAS, ESC/EAS, KDIGO, Endocrine Society,
   EASL ; articles PubMed), liens vérifiés un à un ; l'utilisateur relit avant la fusion.

## Conséquences

- Un nouvel arrivant a d'emblée une liste de marqueurs expliqués, sourcés et placés pour son sexe et
  son âge.
- Une fiche n'est écrite qu'une fois ; l'améliorer profite à tous les comptes.
- Les cibles et fréquences par défaut deviennent un choix éditorial du projet : chaque changement passe
  par une PR et garde sa source.
- La santé reste privée au profil : seules les définitions sont communes, jamais les valeurs ni les
  réglages personnels.
- Plus tard, la liste de base des variants génétiques (ADR 0026) pourrait suivre le même chemin ; hors
  de cet ADR.
