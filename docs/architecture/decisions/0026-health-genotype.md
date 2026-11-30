# ADR 0026 — Santé : génotype et variants suivis

Statut : accepté, 2026-11-29 ; maquette validée le 2026-11-30 (canevas des maquettes, « Santé — génotype ») ; livré en code le 2026-11-30. Étend l'[ADR 0018](0018-health-module.md) (module Santé, privé au compte,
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

## Décision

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

Format reconnu en V1 : l'export brut SelfDecode en `.txt` (quatre colonnes séparées par des
tabulations, lignes `#` ignorées). Un **seul fichier de génotype par profil** : le fichier d'un
document de santé que l'utilisateur désigne comme tel ; en désigner un autre le remplace. Pas de ZIP
ni d'autre format (23andMe, Ancestry…) en V1 : chacun s'ajoutera avec un fichier réel et un test.

Le changement par rapport à l'ADR 0018 (« l'API ne lit rien elle-même ») est limité à ce cas : un
fichier marqué comme **fichier de génotype** par l'utilisateur, et seulement pour les rsID de sa liste.

### 3. ApoE, un génotype composé

Le génotype ApoE (E2, E3, E4) se déduit de deux variants, rs429358 et rs7412, par une table fixe
(E2/E2 … E4/E4). Il est calculé à la lecture quand les deux variants sont suivis et lus ; une
combinaison ambiguë ou un variant absent donne « indéterminé », jamais une supposition. D'autres
génotypes composés ne s'ajoutent qu'avec une table publiée et un test.

### 4. Écrans

Dans « Santé », un onglet **Génotype** dans Analyses, à côté de Marqueurs, Analyses et Bilans :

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

### 7. Liste de départ

On ne recopie pas « tout ce qui est connu » : la valeur de SelfDecode est sa base d'interprétation
de centaines de milliers de variants, propriétaire, que LifeOS n'a pas et que l'API n'irait pas
chercher (pas d'enrichissement externe, ADR 0011). LifeOS suit une **liste de base** de variants
bien étudiés, utiles à la prévention et souvent cités, que l'assistant ajoute après la livraison
avec leurs textes et leur allèle à surveiller, et que l'utilisateur valide en une fois. Elle
s'allonge ensuite à la demande. Le code de l'API n'embarque ni la liste ni les textes.

| Groupe | Variants (gène, rsID) |
|---|---|
| Méthylation, vitamines B | MTHFR C677T rs1801133, MTHFR A1298C rs1801131, MTR rs1805087, MTRR rs1801394, BHMT rs3733890, PEMT rs7946, FUT2 rs601338, TCN2 rs1801198, COMT V158M rs4680 |
| Cardio, lipides, coagulation | APOE rs429358 et rs7412, LPA rs10455872 et rs3798220, PCSK9 rs11591147, 9p21 (CDKN2B-AS1) rs10757278, facteur V Leiden rs6025, prothrombine rs1799963 |
| Fer | HFE C282Y rs1800562, HFE H63D rs1799945 |
| Glycémie, poids | TCF7L2 rs7903146, MTNR1B rs10830963, FTO rs9939609, MC4R rs17782313, PPARG rs1801282 |
| Vitamine D, oméga-3 | GC rs2282679, CYP2R1 rs10741657, VDR rs1544410, FADS1 rs174537 |
| Thyroïde | DIO2 Thr92Ala rs225014, DIO1 rs2235544 |
| Digestion, alimentation | lactase (MCM6) rs4988235, HLA-DQ2.5 rs2187668, HLA-DQ8 rs7454108, CYP1A2 rs762551, ALDH2 rs671, ADH1B rs1229984 |
| Inflammation, longévité, muscle | IL6 rs1800795, FOXO3 rs2802292, ACTN3 rs1815739 |

L'allèle à surveiller de chacun est vérifié par l'assistant sur le brin « + » du GRCh38 avant d'être
proposé ; un variant absent du fichier reste « non trouvé ». Les HLA ne disent qu'une prédisposition
(cœliaquie possible, jamais un diagnostic).

## Conséquences

- Le profil connaît ses variants importants sans dépendre du site SelfDecode.
- Un génotype ne change pas : pas de fréquence, pas de « à refaire ».
- L'analyse génétique fine (scores polygéniques, rapports SelfDecode complets) reste hors de LifeOS.
