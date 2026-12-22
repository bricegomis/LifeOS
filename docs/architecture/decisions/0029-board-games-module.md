# ADR 0029 — Jeux de société : la ludothèque du foyer, notée par chacun

Statut : accepté, 2026-12-05. Maquette validée le 2026-12-05 (canevas des maquettes, « Jeux de société — ordinateur » et
« Jeux de société — smartphone »). Livré en code le 2026-12-05. Étape 10 de la [roadmap](../../01-roadmap.md).
Applique l'[ADR 0009](0009-modular-monolith-and-planning-core.md) (module à part, contrat publié),
l'[ADR 0011](0011-conversational-assistant-mcp.md) (outils de l'assistant) et l'[ADR 0016](0016-angular-material-ui-kit.md)
(UI kit). Reprend la forme des Films et séries ([ADR 0025](0025-films-and-series-module.md)) pour les suggestions et
celle de l'[ADR 0027](0027-public-ratings-from-rating-sites.md) pour la note du public.

## Contexte

Le domaine « Loisirs » a la Lecture (livres et BD) et les Films et séries. L'utilisateur veut y ajouter une
**ludothèque** : les jeux de société qui sont à la maison, ceux qu'il aimerait avoir, et une **note sur 10 pour lui et
pour chaque enfant** (Mia et Léo, profils du foyer sans compte). Il veut pouvoir comparer les notes, choisir un jeu
qui convient à la soirée et laisser Claude proposer des jeux.

## Décision

### Périmètre de la V1

- Une **ludothèque** de jeux, avec un état par jeu, partagée par tout le foyer (filtrée par foyer).
- Une **note actuelle par profil** du foyer, saisie par l'utilisateur pour lui et pour les enfants.
- Des **extensions** rattachées à leur jeu de base.
- Une liste **« Suggérés »** remplie par Claude, à accepter ou refuser dans l'appli.
- La **note BoardGameGeek** récupérée par l'API.
- Pas de parties jouées (date, joueurs, gagnant, scores) en V1 : elles demanderont leur propre cadrage.
- Pas d'idée cadeau (pour qui, quelle occasion), pas de prêt, pas de prix, rien sur l'accueil « Aujourd'hui ».

### Jeu

- **Nom** (obligatoire), **photo de la boîte** facultative (image stockée comme les couvertures de livres, trouvée par
  Claude, envoyée à la main ou prise sur BoardGameGeek).
- **Joueurs** min et max, **durée** d'une partie en minutes (une valeur, ou min et max : « 30-45 min »), **âge minimum**,
  tous facultatifs.
- **Auteurs** et **éditeur** en texte libre, **année** facultative.
- **Catégories** : étiquettes libres du foyer (coopératif, ambiance, stratégie, cartes…), plusieurs par jeu.
- **Description** facultative du jeu (thème, but, déroulement d'une partie), écrite à la main ou par Claude, distincte
  des notes.
- **Notes** libres (règles maison, pièces manquantes…).
- **Extension de** : facultatif, le jeu de base de la ludothèque. Une extension est un jeu à part entière (son état,
  ses notes par profil, sa boîte) ; une extension ne peut pas avoir d'extension. Les extensions sont sur la fiche de
  leur jeu de base, qui indique leur nombre ; dans la ludothèque, une extension n'apparaît seule que si son état diffère
  de celui de son jeu de base (une extension « Envie » d'un jeu « À la maison » est dans les Envies). Supprimer un jeu
  de base supprime ses extensions, après une confirmation qui les nomme.

### États

Un jeu a un état, choisi directement (rien ne le calcule) :

| État | Sens |
| --- | --- |
| Suggéré | proposé par Claude avec sa raison, ni accepté ni refusé |
| À la maison | le jeu est dans la ludothèque |
| Envie | on aimerait l'avoir ; « Très envie » facultatif le met en tête de la liste |
| Plus à la maison | vendu, donné ou perdu ; date et raison facultatives ; le jeu garde ses notes |
| Pas envie | écarté exprès (raison facultative) ; Claude ne le propose plus et tient compte de la raison |

Passages proposés par l'appli : Envie → À la maison (« Je l'ai ») ; À la maison → Plus à la maison (et retour) ; Envie,
Suggéré → Pas envie (et retour à Envie) ; Suggéré → Envie (« Accepter »). Les règles du domaine, que l'assistant suit
aussi : seul un jeu à la maison passe « Plus à la maison », un jeu à la maison ne passe ni en Envie ni en Pas envie, seul
un jeu en envie (ou déjà suggéré) se suggère ; les autres passages sont libres. Un jeu ajouté à la main choisit son état
parmi À la maison, Envie et Pas envie.

### Notes du foyer

- Une **note de 0 à 10** et un **commentaire** facultatifs par jeu et par profil du foyer (Moi, Mia, Léo ; un profil
  ajouté plus tard apparaît de lui-même). 0 est une note, pas « non noté ». La note se change quand l'avis change ;
  l'ancienne n'est pas gardée.
- Tout jeu se note, quel que soit son état (un jeu « Envie » essayé chez des amis), sauf un jeu suggéré.
- La **moyenne du foyer** est celle des notes données ; « Aimé de tous » veut dire que chaque profil du foyer a noté
  le jeu 7 ou plus.

### Note BoardGameGeek

- Un jeu garde son **identifiant BGG**, la **note moyenne** des joueurs BGG (sur 10, une décimale, avec le nombre de
  votes), son **rang** BGG et la date de la réponse. Ce n'est pas une note du foyer.
- **À l'ajout** d'un jeu (application ou assistant), l'API cherche sur l'API XML de BoardGameGeek avec le nom (jeu de
  base ou extension selon le cas) : le résultat dont un nom (principal ou alternatif, souvent français) est exactement
  le même, sinon le premier. Elle remplit alors les champs **vides** (joueurs, durée, âge, année, auteurs, éditeur)
  sans jamais remplacer une valeur saisie, et télécharge la **photo de la boîte** s'il n'y en a pas.
- **Si BGG ne répond pas** (panne, jeton refusé, limite atteinte), l'ajout réussit quand même et le jeu est redemandé à
  la relance suivante. Changer le nom oublie la correspondance.
- **Correction** : si BGG a trouvé un autre jeu, l'utilisateur colle l'adresse de la bonne page BGG (ou son numéro)
  dans la fenêtre « Note BoardGameGeek » de la fiche, qui redemande la note tout de suite ; l'assistant peut faire de même.
- **Relance** : toutes les heures, les jeux jamais trouvés à cause d'une panne et ceux vus il y a plus de 30 jours,
  30 à la fois.
- **Jeton** : `PublicRatings__BggApiToken`, facultatif (BGG demande d'enregistrer l'application et d'envoyer un jeton).
  Sans jeton, rien n'est cherché et la fenêtre répond que la note n'est pas configurée. BGG demande d'être cité : la
  pastille dit « BoardGameGeek » et renvoie à la page du jeu.

### Suggestions

- Une suggestion est un **jeu à l'état « Suggéré »** avec la **raison** de Claude et sa date (pas de table à part).
- **Accepter** le passe à « Envie » ; **Pas envie** l'écarte avec une raison facultative.
- Claude lit la ludothèque, les notes de chaque profil, les commentaires et les « Pas envie » ; il ne suggère jamais un
  jeu déjà présent (il cherche avant de créer et demande en cas de doute). LifeOS ne relie jamais deux jeux par le nom.

### Écrans (menu : domaine « Loisirs », entrée « Jeux de société », après « Films et séries »)

- **Ludothèque** : onglets Tous (par défaut), À la maison, Envies, Suggérés (avec leur nombre), Plus à la maison, Pas envie ;
  recherche texte sans accents ni majuscules (nom, auteurs, catégories, noms des extensions) ; filtres « Joueurs »
  (2, 3, 4, 5, 6 et plus : jouable à ce nombre), « Durée » (30 min ou moins, 1 h ou moins), « Âge » (dès 6, 8, 10 ans :
  âge minimum au plus celui-là), catégories et « Aimé de tous » ; tri par nom, moyenne du foyer, note d'un profil ou
  note BGG. Deux vues : **grille** de boîtes (nom, joueurs, durée, moyenne) et **tableau** qui compare les notes (une
  colonne par profil, moyenne, BGG ; sur téléphone, les notes en pastilles sous le nom). Bouton d'ajout.
- **Suggérés** : une carte par suggestion (boîte, nom, joueurs, durée, âge, raison de Claude) avec « Accepter » et
  « Pas envie ».
- **Fiche jeu** : boîte, état et actions selon l'état, infos (joueurs, durée, âge, année, auteurs, éditeur, catégories),
  pastille BoardGameGeek, description, **notes du foyer** (une ligne par profil avec dix étoiles et la note sur 10 : toucher une étoile
  note directement, toucher la même étoile retire la note ; le commentaire et la note 0 se règlent dans une popup),
  extensions (avec leur état et leur moyenne, « Ajouter une extension »), notes libres. Une extension montre
  « Extension de … » avec un lien vers son jeu de base. Modifications en popups, plein écran sur téléphone.

Pas de bilan en V1.

### Assistant (outils MCP)

- Rechercher, créer et modifier des jeux et des extensions ; boîte par URL ; changer l'état ; noter pour un profil ;
  redemander la note BGG avec une adresse BGG. Les suppressions restent à l'interface.
- **Ajouter et compléter** : l'utilisateur donne des noms ou une photo de son étagère, Claude crée les jeux avec leurs
  infos et leurs catégories.
- **Suggérer** : Claude crée des jeux « Suggéré » avec leur raison, à partir des notes de chacun.
- **Conseiller quoi sortir** dans la conversation (« on est trois avec Léo, 30 minutes ») : Claude choisit parmi les
  jeux « À la maison » d'après les joueurs, la durée, l'âge et les notes. Rien n'est écrit dans LifeOS.

## Conséquences

- Nouveau module Jeux de société (`Games` dans le code : schéma `games`, contrat publié, isolation par foyer testée,
  test d'architecture).
- Nouveau volume d'images `lifeos_game_images`, à ajouter aux sauvegardes. Il arrive en deux PR : d'abord le seul
  `docker-compose.yaml`, redéployé par l'utilisateur dans Portainer, puis le code.
- L'API appelle un site de plus (`boardgamegeek.com`, images sur `cf.geekdo-images.com`) ; le rapprochement par le nom
  se fait pour ce site seulement, jamais entre les données de LifeOS.
- Contrat de lecture publié pour le futur semainier : jeux « À la maison » avec joueurs, durée, âge et notes par profil.
- Le menu « Loisirs » gagne une troisième entrée.
