# ADR 0026 — Santé : génotype et variants suivis

Statut : proposé, 2026-11-29 ; cadrage en cours, points à trancher en fin de document. Maquette à
valider avant tout code. Étend l'[ADR 0018](0018-health-module.md) (module Santé, privé au compte,
fichiers chiffrés) ; applique l'[ADR 0009](0009-modular-monolith-and-planning-core.md), l'[ADR
0011](0011-conversational-assistant-mcp.md) (assistant) et l'[ADR 0016](0016-angular-material-ui-kit.md)
(UI kit).

## Contexte

L'utilisateur a un export brut de génotypage (SelfDecode), rangé dans ses documents de santé : un
fichier texte d'environ 17 Mo et près de 700 000 variants, génome de référence GRCh38, une ligne par
variant (`rsid`, chromosome, position, génotype sur le brin « + », deux lettres comme `AG`).

Il veut connaître et suivre quelques variants qui comptent pour sa santé : ApoE (Alzheimer, lipides),
MTHFR (folates, homocystéine), et ceux que cite la formation Centenaire d'Albin Périgault (vitamines B,
thyroïde). Un génotype n'est pas un nombre : il n'entre pas dans les marqueurs (ADR 0018), qui ne
portent que des valeurs numériques.

Constat du 2026-11-29 : l'assistant ne peut pas lire un tel fichier. L'outil `get_health_document_file`
renvoie au plus 200 000 caractères, environ 1 % du fichier (le début du chromosome 1) : ApoE, sur le
chromosome 19, en est hors de portée.

Les résultats de l'utilisateur ne figurent jamais dans le dépôt : ils restent dans LifeOS.

## Décision proposée

### 1. Des variants suivis, pas tout le génome

Le profil tient une **liste de variants suivis**, comme sa liste de marqueurs : quelques dizaines au
plus, choisis par l'utilisateur ou proposés par l'assistant. Les 686 417 lignes restent dans le
fichier chiffré ; elles ne sont pas copiées en base.

Un **variant suivi** porte :

- le **rsID** (obligatoire, `rs` suivi de chiffres, unique dans la liste du profil) ;
- le **gène** et un **nom d'usage** (« MTHFR C677T ») ;
- le **génotype** lu (deux lettres A, C, G, T, ou une pour X, Y et MT chez l'homme ; « non trouvé »
  quand le fichier ne l'a pas, « non lu » sinon ; `--` quand la puce n'a pas pu le lire) ;
- l'**allèle à surveiller**, facultatif (la lettre sur le brin « + »), qui donne la lecture calculée :
  **aucune copie**, **une copie (hétérozygote)** ou **deux copies (homozygote)** ;
- trois textes facultatifs, comme les marqueurs : **à quoi il sert**, **ce que dit ton génotype**,
  **ce qu'on peut faire** ; écrits à la main ou par l'assistant, jamais par l'API ; informatifs, ils
  ne remplacent pas l'avis d'un médecin ;
- des **marqueurs liés** facultatifs, choisis explicitement (jamais par leur nom) : MTHFR → folates
  érythrocytaires et homocystéine ; ApoE → LDL, ApoB, Lp(a). La page du marqueur montre le variant,
  la page du variant montre les dernières valeurs des marqueurs ;
- la **source** : le document et le fichier d'où vient le génotype, et le jour de lecture.

Des **groupes** libres, comme les bilans des marqueurs (« Méthylation », « Cardio », « Thyroïde »),
rangent les variants.

### 2. Lecture du fichier par l'API, sans interprétation

L'API **lit le génotype des variants suivis dans le fichier brut**, à la demande : elle parcourt le
fichier déchiffré ligne par ligne et recopie, pour chaque rsID demandé, la colonne génotype. C'est un
format texte structuré et déclaré, lu comme un relevé OFX dans le Budget (ADR 0020) ; ce n'est pas
de l'OCR. L'API ne devine rien : pas de correspondance par nom de gène, pas d'interprétation, pas de
changement de brin ; le texte qui explique vient de l'utilisateur ou de l'assistant.

Formats reconnus : l'export brut SelfDecode, et les formats proches à quatre colonnes séparées par des
tabulations, lignes `#` ignorées (23andMe, Ancestry, MyHeritage le sont aussi ; chacun ajouté quand
un fichier réel existe, avec un test). Un fichier ZIP n'est pas lu en V1.

Le changement par rapport à l'ADR 0018 (« l'API ne lit rien elle-même ») est limité à ce cas : un
fichier marqué comme **fichier de génotype** par l'utilisateur, et seulement pour les rsID de sa liste.

### 3. ApoE, un génotype composé

Le génotype ApoE (E2, E3, E4) se déduit de deux variants, rs429358 et rs7412, par une table fixe
(E2/E2 … E4/E4). Il est calculé à la lecture quand les deux variants sont suivis et lus ; une
combinaison ambiguë ou un variant absent donne « indéterminé », jamais une supposition. D'autres
génotypes composés ne s'ajoutent qu'avec une table publiée et un test.

### 4. Écrans

Dans « Santé », un onglet **Génotype** dans Analyses (à confirmer à la maquette) :

- la liste des variants par groupe, avec génotype, lecture (aucune, une ou deux copies) et marqueurs
  liés ; ApoE en tête quand il est connu ;
- le fichier source et un bouton **« Relire dans le fichier »** ;
- une fenêtre par variant (rsID, gène, nom, allèle à surveiller, groupe, textes, marqueurs liés).

### 5. Assistant

Outils MCP : lister les variants suivis, en ajouter (l'assistant propose rsID, gène, allèle et textes,
l'utilisateur confirme), les modifier, et **lire des rsID dans le fichier** (y compris des rsID pas
encore suivis, pour proposer). L'assistant ne reçoit jamais le fichier entier.

### 6. Confidentialité

Comme toute la santé : privé au compte, jamais envoyé à l'agent de planification. Le fichier reste
chiffré ; seuls les génotypes des variants suivis sont copiés en base.

## Points à trancher

1. **Lecture par l'API** (point 2) : d'accord pour que l'API lise les rsID demandés dans le fichier
   brut ? L'autre voie est une saisie à la main ou par l'assistant à partir d'un petit fichier extrait
   par l'utilisateur, sans rien changer à la règle de l'ADR 0018.
2. **Où** : un onglet dans Analyses, ou une page « Génotype » à part dans le menu Santé ?
3. **Liste de départ** : l'assistant propose-t-il une liste initiale (ApoE, MTHFR C677T et A1298C, et
   les variants que cite la formation, avec leurs textes) à valider en une fois ?
4. **Plusieurs fichiers** : un seul fichier de génotype par profil, ou plusieurs (deux tests,
   comparaison) ? Proposé : un fichier source par variant, le plus récent par défaut.
5. **Fichiers ZIP** : les lire (un export compressé tient sous la limite de 20 Mo) dès la V1 ?

## Conséquences

- Le profil connaît ses variants importants sans dépendre du site SelfDecode.
- Un génotype ne change pas : pas de fréquence, pas de « à refaire ».
- L'analyse génétique fine (scores polygéniques, rapports SelfDecode complets) reste hors de LifeOS.
