# ADR 0046 — Module Notes : pages Markdown, arborescence, liens wiki

Statut : accepté, maquette validée le 2026-12-23. Livré le 2026-12-23 en deux temps : pages,
saisie, recherche, liens, projets et outils de Claude, puis les fichiers.

## Contexte

L'utilisateur garde dans Notion des notes courtes prises au téléphone, des liens à relire, des images et des PDF, des
pages longues (schémas, listes de matériel, voyages, code) et des idées de projets. Il veut les retrouver dans LifeOS,
avec le texte en Markdown, des liens entre pages, et Claude qui sait les lire et les écrire.

Critère de réussite : noter une idée au téléphone en moins de 10 secondes, la retrouver par la recherche, la relier à
une autre page.

## Décision

### Page
- Une page a un titre (facultatif à la saisie), un contenu en **Markdown brut**, une icône emoji facultative, des
  étiquettes (20 au plus, 50 caractères), un favori, un état archivé, une date de création, une date de modification et
  un numéro de version.
- « À trier » est un état de la page, pas une page. Ranger une note, même au premier niveau, l'en sort.
- Nouveau schéma `notes`. Une page appartient au compte (`owner_user_id`) dans son foyer (`household_id`) : **elle n'est
  visible que par son auteur**, comme la santé et le budget. Le partage viendra plus tard, page par page, avec les
  sous-pages ; il n'y a aujourd'hui qu'un compte par foyer.

### Arborescence
- Un parent facultatif, sans limite de profondeur. Déplacer une page garde ses sous-pages et ses liens. Une page ne
  peut pas aller sous elle-même ni sous une de ses descendantes.
- Archiver une page archive ses sous-pages. La suppression définitive n'existe que dans l'application, depuis les
  archives, avec confirmation ; elle supprime aussi les sous-pages et leurs fichiers.

### Liens wiki
- Le texte enregistré porte l'identifiant de la page visée : `[[identifiant|Titre]]`. L'écran montre toujours le titre
  actuel : un renommage ne casse rien. Le titre recopié dans le texte des pages qui citent suit le nouveau, sans changer
  leur version ni leur date de modification.
- `[[Titre]]` est accepté à l'écriture. Il devient un lien quand **une seule** page de l'auteur porte ce titre, choisie
  par une saisie explicite et non par un rapprochement entre modules ; sinon il reste « à créer ».
- La table des liens (source, cible) est recalculée à chaque enregistrement et sert aux « Pages qui citent celle-ci ».

### Éditeur et rendu
- Éditeur de texte Markdown avec barre d'outils (CodeMirror 6), lecture et aperçu (markdown-it), assainissement
  (DOMPurify). Ces trois dépendances ne se chargent que dans Notes. Pas d'éditeur par blocs.
- Le HTML d'une note n'est pas interprété, sauf `<details>` et `<summary>` pour les sections repliables. Le résultat est
  toujours assaini. Une image externe s'affiche comme un lien, pour ne pas appeler un site tiers à la lecture.
- Enregistrement automatique avec le numéro de version lu. Si la page a changé ailleurs, l'API répond 409 et n'écrase
  rien ; l'utilisateur garde la sienne, prend l'autre ou garde les deux.

### Saisie rapide
- Un bouton « Noter » dans la barre du haut de toutes les pages ouvre la feuille existante (ADR 0023) sur « Note ».
  Hors connexion, la note attend sur l'appareil et part au retour du réseau, une seule fois.
- Un lien collé seul est enregistré aussitôt ; **l'API lit ensuite le titre de la page**. C'est un appel sortant autorisé
  par cet ADR : HTTPS seulement, adresses locales et privées refusées à chaque redirection, délai court, taille
  plafonnée, sans cookie ni identité. Pour YouTube, le titre vient de son adresse publique oEmbed. En cas d'échec, l'adresse sert de titre.

### Fichiers
- Images et PDF, 20 Mo au plus, par glisser-déposer, collage ou photo, dans le volume `lifeos_note_files`. Le type est
  vérifié sur le contenu du fichier. Un fichier n'est servi qu'à l'auteur de la note.
- Le texte l'affiche par `![nom](files/identifiant)` ou `[nom](files/identifiant)`. Un fichier retiré du texte reste listé
  sous la page (« Fichiers ») jusqu'à sa suppression. Il part avec sa page, sauf si une autre page de l'auteur l'affiche :
  il la suit alors. Une photo est allégée sur l'appareil avant l'envoi. Claude ne lit ni n'ajoute de fichier.

### Projets
- Une page peut être rattachée à un projet de Tâches par une clé étrangère du même foyer. Aucun module ne lit l'autre :
  la page du projet demande ses notes à l'API de Notes. Une idée de projet est une note avec une étiquette, rattachée à
  un projet le jour où il démarre.

### Recherche
- Dans le titre, le contenu et les étiquettes, sans tenir compte des accents ni de la casse, sur une colonne normalisée
  par `SearchText`. Pas d'extension PostgreSQL.

### Claude
- Outils : chercher, lire, créer, modifier, remplacer un passage précis, ajouter à la fin, déplacer, archiver et
  restaurer. Remplacer un passage exige qu'il soit présent une seule fois. **Aucune suppression définitive.**

### Navigation et usage
- Nouvel usage `notes` (ADR 0044), actif par défaut. Sur le téléphone, Notes est dans « Plus » ; les cinq onglets ne
  changent pas.

## Conséquences
- Le volume `lifeos_note_files` demande une PR sur `docker-compose.yaml` seul, puis un « Pull and redeploy » dans
  Portainer, avant le code du lot C.
- Restent possibles sans refaire le modèle : transformer une ligne en todo, partager depuis le menu du téléphone,
  importer l'export Notion (Markdown et CSV), l'historique des versions, des modèles de pages, le partage dans le foyer.
- Écartés : éditeur par blocs, bases de données personnalisables, collaboration en temps réel.
