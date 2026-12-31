# ADR 0035 — Semainier des repas : repas proposés par Claude, composés d'éléments

Statut : accepté, 2026-12-12. Cadrage de l'étape 4 de la [roadmap](../../01-roadmap.md), mené avec l'utilisateur du
2026-12-08 au 2026-12-12. Maquette validée le 2026-12-13 (canevas « LifeOS — Maquettes », planches « Semainier des
repas — ordinateur » et « — smartphone ») ; elle a fixé les horaires, le calendrier et la décision repas par repas.
Livrée en code le 2026-12-13, en trois lots (§ Livraison). Applique
l'[ADR 0009](0009-modular-monolith-and-planning-core.md) (Planning, propositions, agent externe, snapshots) et
l'[ADR 0011](0011-conversational-assistant-mcp.md) (l'assistant propose, l'utilisateur valide). S'appuie sur
l'[ADR 0030](0030-food-needs-and-suggested-recipes.md) (besoins de chacun, cuisine du foyer), l'[ADR 0017](0017-tasks-module.md)
et l'[ADR 0034](0034-notifications.md) (todos à l'heure, avec rappel). Tient compte de
[semainier-retour-experience.md](../../semainier-retour-experience.md).
Complété par l'[ADR 0047](0047-planned-meal-prices.md) (prix de chaque élément) et modifié par l'[ADR 0049](0049-meals-dishes-and-weighed-foods.md) (une recette prévue
devient un plat avec ses propres ingrédients, partagé entre plusieurs repas ; aliments pesés ; aucune portion).
Modifié par l'[ADR 0050](0050-tasks-and-events-in-planner.md) : la page montre aussi les tâches, et la grille s'étend jusqu'à minuit si une tâche le demande.

## Contexte

Besoin principal : **ne plus avoir la charge mentale de choisir quoi manger**, et préparer facilement les jours à venir
le week-end. Le premier semainier ([ADR 0008](0008-remove-week-planner.md)) n'a pas servi parce que les semaines
arrivaient vides et que tout était à saisir. Le nouveau doit arriver **déjà rempli**. L'utilisateur valide, change ce
qui ne lui va pas, et exécute.

La vie du foyer, telle que l'utilisateur l'a décrite :

- **Repas de l'utilisateur** : petit-déjeuner, midi et soir, en semaine comme le week-end. Le midi, il est au travail,
  où il a un frigo et un micro-ondes, ou en télétravail à la maison. Ce qu'il mange au petit-déjeuner et le midi dépend
  du lieu.
- **Enfants (Mia, Léo)**, en garde alternée. Une semaine « Papa » commence le lundi soir à la sortie de l'école. Le
  dernier dîner ensemble est le dimanche soir, et le petit-déjeuner du lundi matin se prend encore ensemble. Pendant ces
  semaines, les enfants mangent à la maison le soir, le week-end et le mercredi midi, et à la cantine les autres midis
  d'école.
- **Week-end** : randos et balades. Un repas peut devenir un **pique-nique sain**, plutôt que des sandwichs achetés
  chers et moins sains.
- **Cuisine** :
  - gros volume le dimanche après-midi, avec l'idée que chaque portion attend au congélateur ;
  - un soir de semaine, 20 à 30 minutes au plus, le moins possible ;
  - des plats rapides (steak féroce en 8 minutes, pâtes de sarrasin) ;
  - des légumes épluchés et coupés pendant le batch, cuits le jour même à la vapeur ;
  - les restes sont mangés le lendemain midi.
- **Un repas est un assemblage** : une protéine, un accompagnement choisi selon les restes, l'envie et ce qu'il y a au
  frigo. Un plat complet (des lasagnes) reste un seul élément.
- **Routines et règles** : un repas fixe à un moment donné (« mardi soir, burger féroce ») ou une fréquence
  (« légumineuses un soir par semaine », « steak féroce deux fois », « sardines trois midis »). Elles ne valent pas
  pendant les vacances scolaires : ces semaines sont planifiées au cas par cas, avec l'assistant.
- **Courses** : magasin bio et fermes locales, une à deux fois par semaine (le samedi, et le mercredi pour le frais).
- **Usage** : la semaine commence le lundi, se prépare le dimanche, ou le samedi s'il y a des courses à faire. Plutôt
  sur ordinateur, sur téléphone si l'interface s'y prête.
- **Refusé explicitement** : tenir un stock dans l'appli (trop pénible), et modéliser le batch cooking dans l'appli.

## Décision

### Périmètre de la V1

- Le **Semainier est un domaine à part entière** du menu, à côté de l'Alimentation et du Sport. Il affichera les
  repas, les séances de sport et, plus tard, les loisirs et le reste. La V1 commence par **les repas**. Le **sport**
  est le lot suivant, avec son propre cadrage :
  - les **séances prévues** (une notion qui n'existe pas encore), puis la séance réalisée une fois la date passée ;
  - les **routines** du jour.

  Tâches, santé et bilan énergétique (ADR 0009 § 5) viendront ensuite.
- Les repas sont **proposés par Claude**, sur un nombre de jours libre (« les 4 prochains jours », « la semaine
  prochaine »), puis acceptés par l'utilisateur. Ensuite, chaque repas se modifie directement.
- **Pas de stock**, **pas de liste de courses**, **pas de batch modélisé** : ils restent hors périmètre (vision,
  ADR 0009). L'assistant fait ce travail dans la conversation (§ Préparations, stock et courses).

### Repas planifié

Un repas planifié a :

- une **date** et un **moment** : Petit-déjeuner, Midi, Soir ;
- une **heure de début** et une **durée** : par défaut l'horaire du moment (petit-déjeuner 8 h, midi 12 h 30, soir
  18 h 30) et 1 h. Le repas reste entre 6 h et 21 h, par pas de 15 minutes, et dure au moins 15 minutes. L'heure décide
  du moment : avant 10 h 30 petit-déjeuner, jusqu'à 16 h midi, ensuite soir ;
- un **lieu** : Maison, Travail ou À emporter (pique-nique, sortie) ;
- les **profils présents** (Moi, Mia, Léo), pour savoir qui mange. Claude adapte les quantités avec le coefficient de portion de
  chaque profil présent (page Foyer) ; chaque élément peut porter la quantité mangée, tous présents confondus (ADR 0047) ;
- de **1 à plusieurs éléments** (ci-dessous), ou l'état **« Rien à prévoir »** avec une précision facultative
  (« au restaurant », « chez les grands-parents ») : Claude ne remplit pas un créneau marqué ainsi ;
- une **note** facultative.

Il y a au plus un repas par date et par moment. Déplacer un repas sur un moment déjà pris **échange** les deux
repas (le second prend le jour, l'heure et la durée du premier).

**Élément** d'un repas :

- un **rôle** facultatif, pris dans les rôles des aliments ([ADR 0012](0012-food-classification.md)) : Protéine,
  Féculent, Légume, etc. ;
- un **contenu**, au choix :
  - un **plat** (ADR 0049), copié d'une recette de la bibliothèque (jamais une recette suggérée ou écartée, ADR 0030) ou composé
    d'aliments : modifier la recette ne réécrit jamais un repas planifié ;
  - un **aliment** de la bibliothèque (« boîte de sardines », « banane »), avec son snapshot ;
  - un **texte libre** (« omelette », « fromage de chèvre ») ;
  - **« À choisir »** : seul le rôle est fixé, avec une indication facultative (« un légume du frigo »). Le choix se
    fait le jour même, selon l'envie et ce qui reste ;
- une marque **« Déjà prêt »** avec une précision facultative (« batch du dimanche », « reste de lundi soir ») :
  l'élément ne demande rien d'autre que le réchauffer ou le sortir. C'est ainsi que le batch et les restes se voient,
  sans être modélisés.

Recettes et aliments sont de vrais liens (clés étrangères du foyer), jamais retrouvés par le nom. Un aliment ou une
recette archivés gardent leurs repas planifiés.

### Propositions de Claude

- Claude prépare une **proposition** : les repas d'une plage de jours, avec une **explication** courte (« 2 steaks
  féroces, lentilles corail jeudi soir (ton palier), lasagnes du batch mardi et vendredi ; enfants à partir de lundi
  soir »).
- Pour la préparer, il lit :
  - les besoins de chaque profil et la cuisine du foyer (ADR 0030) ;
  - la bibliothèque de recettes, avec les avis ;
  - les profils du foyer et leur coefficient de portion ;
  - les **règles du semainier** (ci-dessous) ;
  - les repas déjà planifiés ou passés, pour varier ;
  - **Google Agenda**, que Claude lit lui-même : présence des enfants, télétravail, vacances, sorties.
- **Ce qu'il reste au frigo et au congélateur**, l'utilisateur le dit de vive voix dans la conversation. Rien n'est
  enregistré.
- Dans l'appli, une proposition en attente s'affiche sur le semainier, **repas par repas**. Pour chaque repas proposé,
  l'utilisateur peut :
  - **l'accepter** : il remplace le repas déjà prévu à ce moment ;
  - **le modifier puis l'accepter** ;
  - **le refuser**, avec une raison facultative, que Claude lit : le repas déjà prévu à ce moment reste ;
  - le laisser pour plus tard.

  « Tout accepter » et « Tout refuser » s'appliquent aux repas encore en attente. Claude peut aussi accepter ou refuser
  quand l'utilisateur le lui demande dans la conversation.
- Chaque décision est gardée, repas par repas (ADR 0009 § 6). Un repas proposé dont le jour est passé expire.

### Règles du semainier

- Un **texte libre** sur la page du semainier, modifiable dans l'appli et par Claude. Il contient les routines, les
  fréquences et les conventions du foyer. Exemples :
  - « mardi soir : burger féroce » ;
  - « steak féroce 2 fois par semaine, légumineuses 1 soir, sardines 3 midis au travail » ;
  - « semaine Papa : enfants du lundi soir au lundi petit-déjeuner, cantine sauf le mercredi » ;
  - « télétravail et vacances : dans Google Agenda » ;
  - « vacances : pas de routine, on voit ensemble ».
- Claude les respecte et dit dans l'explication de sa proposition quand il s'en écarte. L'appli ne les vérifie pas en
  V1. Des règles structurées, vérifiées par l'appli, ne viendront que si l'usage le demande.

### Préparations, stock et courses : dans la conversation

- **Préparations** : c'est ce qui décharge le plus. Ne plus avoir à penser « qu'est-ce que je dois préparer, et
  quand ». En même temps que sa proposition, Claude propose les **todos** de préparation, et les crée avec l'accord de
  l'utilisateur dans les Tâches (ADR 0017), avec une échéance et une liste à cocher. Exemples :
  - « dimanche : lasagnes (8 portions), éplucher et couper carottes et courgettes » ;
  - « mardi 8 h : sortir les lasagnes du congélateur », avec une heure et « Me prévenir » (ADR 0034).

  Aucun lien n'est stocké entre un todo et un repas.
- **Stock** : l'utilisateur le donne à Claude de vive voix, à chaque planification.
- **Courses** : Claude donne la liste dans la conversation, à partir des repas planifiés, des présents et de ce que
  l'utilisateur dit avoir. Si besoin, il la découpe par passage (samedi, mercredi). Une liste de courses dans
  l'appli demanderait sa propre ADR.

### Écrans

Fixés par la maquette validée :

- **Ordinateur, page Semainier** : un **calendrier classique de la semaine**, du lundi au dimanche, de 6 h à 21 h,
  avec les flèches semaine précédente / suivante et « Cette semaine ». Chaque repas est un bloc à son heure, de la
  hauteur de sa durée ; il montre ses horaires, ses éléments, son lieu, les présents et « Déjà prêt ». Un moment vide
  montre un bloc « + Ajouter » à son horaire par défaut. Un trait marque l'heure courante.
  - **Glisser** un repas change son heure (par pas de 15 minutes) ou son jour ; glisser son **bord haut ou bas** change
    sa durée.
  - Les repas proposés sont en couleur d'attente sur le calendrier. Un **bandeau** montre l'explication de Claude, le
    nombre de repas à valider, « Tout refuser » et « Tout accepter ».
  - Les **règles du semainier** s'ouvrent dans une popup (une note simple).
  - Un repas s'ouvre dans une **popup** : jour, début, fin, « Rien à prévoir », lieu, présents, éléments (rôle, contenu,
    « Déjà prêt » et sa précision), note. Pour un repas proposé, la popup offre « Plus tard », « Refuser » (raison
    facultative) et « Accepter », avec les changements faits.
- **Téléphone** (revu le 2026-12-13) : le même calendrier sur **un seul jour**, dessiné au quart d'heure (40 px par
  quart d'heure, lignes et repères à chaque quart) pour lire les fiches ; une bande des sept jours de la semaine, des
  flèches et un balayage horizontal changent de jour ; la page se place sur l'heure actuelle ou sur le premier repas.
  Un repas se déplace, ou sa durée change par ses bords, en glissant après un **appui long** (une courte vibration le
  confirme ; avant, glisser fait défiler la page). Le bandeau de proposition est replié. La popup reste possible.
  **Deux doigts** (ou un bouton) resserrent le jour jusqu'à le voir entier sur un écran, un repas tenant alors sur une
  ligne ; le choix est gardé sur l'appareil.
- **Onglet « Repas »** (ajouté le 2026-12-27) : les sept jours à la suite, matin, midi et soir, les noms seuls, pour voir
  les repas de la semaine d'un coup d'œil sur téléphone ; un appui ouvre la popup du repas, un moment libre propose
  « Ajouter ».
- **Barre d'onglets du téléphone** (modifie l'[ADR 0023](0023-navigation-and-day.md) et
  l'[ADR 0024](0024-iphone-web-app.md)) : Aujourd'hui, **Semainier**, Tâches, Sport, Plus. L'Alimentation passe dans
  « Plus ».
- **Ordinateur** : le Semainier est un domaine du menu latéral, en deuxième position après « Aujourd'hui ».
- **Accueil « Aujourd'hui »** ([ADR 0021](0021-today-home.md)) : une carte montre le prochain repas et déplie les autres du
  jour et du lendemain ; un appui ouvre la popup du repas, sans passer par le Semainier.
- **Pris ou pas** : rien à cocher, un repas du plan compte comme pris. La popup d'un repas du jour ou passé offre « Pas pris »
  (et « Finalement pris ») ; déplacer le repas à un autre jour l'oublie. Un repas pas pris est rayé sur le Semainier.
- **Hors ligne** ([ADR 0024](0024-iphone-web-app.md)) : les repas du jour et du lendemain restent lisibles sans réseau, comme
  les autres lectures du jour.
- Pas de nutrition affichée par défaut (le premier semainier montrait partout des avertissements « incomplet »).

### Assistant (outils MCP)

- Lire les repas planifiés d'une plage de dates.
- Lire et écrire les règles du semainier.
- Créer une proposition, la lister, en accepter ou en refuser les repas à la demande de l'utilisateur.
- Modifier un repas planifié à la demande de l'utilisateur.
- Les descriptions d'outils disent :
  - de lire les besoins, les règles, Google Agenda et les repas récents avant de proposer ;
  - de demander à l'utilisateur ce qu'il reste au frigo et au congélateur ;
  - de proposer les todos de préparation et la liste de courses dans la conversation.
- Noms d'outils et routes (`/api/planning/...`, ADR 0031) : fixés à l'implémentation.

### Organisation du code

- Selon l'ADR 0009 :
  - le **Planning** (nouveau module, schéma `planning`) porte les créneaux, les propositions et les règles du
    semainier ;
  - le **contenu d'un repas** (éléments, snapshots) appartient à l'Alimentation, qui le publie au Planning par son
    contrat.
### Livraison

1. **API** : module Planning (repas planifiés, propositions décidées repas par repas, règles), contenu des repas dans
   l'Alimentation, routes `/api/planning/...`, outils MCP.
2. **Page Semainier** : calendrier, glisser, popup d'un repas, règles, bandeau de proposition, et la barre d'onglets du
   téléphone (la page doit y être accessible dès sa livraison).
3. **Accueil** : repas du jour sur « Aujourd'hui », hors ligne.

## Hors V1

- Stock, liste de courses et batch modélisé dans l'appli.
- Portions par profil présent.
- Règles structurées vérifiées par l'appli, et échange automatique d'un repas contre un autre compatible.
- Bilan énergétique.
- Tâches, santé et loisirs dans le semainier. Les séances de sport viennent au lot suivant, cadré par l'[ADR 0036](0036-sport-in-planner.md).
- Lecture de Google Agenda par l'API.

## Questions ouvertes

- Aucune.

## Conséquences

- La roadmap décrit l'étape 4 selon cette ADR. Les ADR 0023 et 0024 sont modifiées pour la barre d'onglets, et l'ADR 0024
  pour le hors-ligne.
- `docs/PROJECT.md`, `docs/02-core-model.md`, `CLAUDE.md` et `AGENTS.md` décrivent le semainier décidé ; `PROJECT.md`
  le décrit comme livré à chaque lot.
- L'exclusion du stock et de la liste de courses reste en place.
- Le premier semainier a montré qu'un modèle trop riche tue l'usage. Ici, chaque ajout (stock, courses, règles
  structurées) attend un besoin vu à l'usage.
