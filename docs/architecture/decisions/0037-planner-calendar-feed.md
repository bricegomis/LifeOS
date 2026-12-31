# ADR 0037 — Le semainier dans Outlook : un calendrier abonné publié par LifeOS

Statut : accepté, 2026-12-14 ; livré en code le 2026-12-14. Cadrage mené avec l'utilisateur le 2026-12-14 ; maquette validée
le même jour (canevas « LifeOS — Maquettes », planches « Calendrier abonné — Paramètres et aperçu dans Outlook (ordinateur) » et « — le dîner sur le
téléphone »). Fait suite au « Hors V1 » de l'[ADR 0036](0036-sport-in-planner.md) et s'appuie sur
l'[ADR 0035](0035-meal-planner.md) (repas planifiés), l'[ADR 0009](0009-modular-monolith-and-planning-core.md)
(Planning lit les contrats publiés) et l'[ADR 0031](0031-api-route-convention.md) (routes). Modifié par l'[ADR 0049](0049-meals-dishes-and-weighed-foods.md) : les repas n'y donnent plus que les
noms et la part de chaque plat.
Modifié par l'[ADR 0050](0050-tasks-and-events-in-planner.md) : les tâches à l'heure y partent aussi, « Occupé » seul quand elles sont privées.

## Contexte

Le semainier contient maintenant les repas et les séances de sport. Les autres rendez-vous de l'utilisateur (travail,
cours des enfants, sorties) sont tous dans **Outlook**, qu'il consulte au travail (appli Outlook, l'entreprise accepte
les abonnements à des calendriers extérieurs), chez lui sur le Mac et sur l'iPhone. Il veut une vision complète de ses
journées **dans Outlook**, et pouvoir y lire le repas du soir en entier sans ouvrir LifeOS.

Pour l'instant, il ne veut pas voir les événements d'Outlook dans le semainier.

Trois voies ont été comparées :

- **un flux iCal publié par LifeOS**, auquel Outlook s'abonne : simple, accepté partout, mais en lecture seule et relu
  par Outlook à son rythme (en général toutes les quelques heures, sans réglage possible) ;
- **Claude écrit dans un calendrier** par son connecteur : immédiat quand Claude passe, mais les changements faits dans
  LifeOS (repas déplacé, séance validée par Garmin) n'y arrivent pas tant qu'il ne repasse pas ;
- **l'API pousse vers Microsoft Graph** : immédiat et fiable, mais elle demande une application Microsoft, des jetons
  OAuth stockés, une table de correspondance des événements, une file d'envois avec reprises et une réconciliation ;
  sur un Outlook d'entreprise, l'accord de l'administrateur est en général nécessaire. Environ quatre à cinq fois le
  travail du flux.

## Décision

### Un flux iCal par foyer

- Le Planning publie le semainier du foyer à une **adresse secrète** :
  `GET /api/planning/calendar-feeds/{jeton}` (le suffixe `.ics` est accepté), au format iCalendar (RFC 5545).
- L'adresse est **anonyme** : Outlook ne sait pas se connecter. Le jeton fait 32 octets aléatoires et désigne un foyer ;
  il est gardé tel quel en base (il ne donne à lire que ce que la base contient déjà) pour pouvoir être recopié plus tard,
  par exemple pour l'ajouter à un deuxième Outlook. Un jeton inconnu ou désactivé répond 404. La dernière lecture par un
  calendrier est notée (au plus toutes les 5 minutes) et affichée, pour mesurer le rythme d'Outlook.
- **Un seul flux par foyer** pour l'instant ; un flux par adulte viendra avec les autres adultes connectés.
- Dans **Paramètres**, une section « Calendrier du semainier » permet de créer l'adresse, de la **copier**, de la
  **régénérer** (l'ancienne cesse de répondre) et de la **désactiver**. La section explique comment s'abonner
  dans Outlook et prévient du délai de relecture.
- **Lecture seule** : un événement modifié dans Outlook n'est pas relu, il est écrasé à la relecture suivante. On
  modifie dans LifeOS.
- L'API n'appelle aucun calendrier : c'est Outlook qui vient lire.

### Contenu

**Période** : les 4 semaines passées et tout ce qui est prévu ensuite.

**Repas.** Seuls les repas **acceptés** sortent, pas les propositions en attente ni les repas refusés. Les repas
« Rien à prévoir » ne sortent pas non plus : ils n'ont rien à lire.

- Créneau : la date, l'heure de début et la durée du repas, en heure de Paris, écrites en UTC dans le flux.
- Titre : le moment (Petit-déjeuner, Déjeuner, Dîner) puis les éléments dans l'ordre, par exemple « Dîner — Lasagnes aux légumes, salade verte,
  à choisir : laitage ».
- Lieu (champ `LOCATION`) : le lieu du repas.
- Description, en texte simple :
  - les profils présents ;
  - chaque élément : un **plat**, avec la part mangée (« la moitié du plat »), sans ingrédients ni préparation (ADR 0049) ;
    un **aliment**, avec son nombre quand il est à la pièce ; un **texte libre** ; « **À choisir** » avec son rôle et son indication ; la mention
    « **Déjà prêt** » et sa précision ;
  - la note du repas ;
  - un lien vers le jour dans LifeOS (`#/planning?date=…`, sur l'adresse web de l'appli ; sans adresse configurée, pas de
    lien).

**Séances prévues** (profil principal, ADR 0036) :

- Créneau : la date, l'heure de début et la durée prévue.
- Titre : le sport, la séance type ou la routine, la durée et la distance prévue s'il y en a une, par exemple
  « Course 45 min · 8 km » ou « Renforcement — Gainage 30 min ». Une séance faite (calculé à la lecture, ADR 0036) prend
  « ✓ » en tête du titre ; une séance marquée « pas faite » prend « ✗ ».
- Description : l'état (faite, et par quoi ; pas faite, avec sa raison ; à valider), les exercices de la routine (lus par
  le contrat de Sport), la note et le lien.
- Les propositions de séances en attente ne sortent pas.

**Identité des événements** : un identifiant stable par repas ou séance (`UID` tiré de son id), et une date de
modification tirée de sa dernière mise à jour, pour qu'Outlook remplace l'événement au lieu de le dupliquer. Un repas
ou une séance supprimé disparaît du flux.

**Pas d'alarme** (`VALARM`) : les rappels restent ceux de LifeOS (ADR 0034), sinon ils arriveraient deux fois.

**Rien d'autre** : ni tâches, ni santé, ni budget. Les données de santé restent privées.

### Organisation du code

- Le **Planning** possède le jeton et le flux : il lit ses repas et séances, et le contenu des recettes et routines
  par les contrats publiés de Food et de Sport (ADR 0009). Aucun module de domaine ne connaît le flux.
- La génération iCal est écrite à la main (quelques propriétés, échappement et pliage des lignes de la RFC 5545),
  sans dépendance.
- La route suit l'ADR 0031 (préfixe `/api/planning`) ; elle est ajoutée aux exceptions d'authentification, pas à
  celles du préfixe.
- Pas d'outil MCP : Claude n'a rien à faire du flux.

### Livraison

Un lot, livré le 2026-12-14 : entité `CalendarFeed` (table `planning.calendar_feeds`, migration `PlannerCalendarFeed`),
`CalendarFeedWriter` (Application) et `CalendarFeedLibrary` (Api), routes `GET`/`POST /api/planning/calendar-feeds`,
`DELETE /api/planning/calendar-feeds/{id}` et `GET /api/planning/calendar-feeds/{jeton}` (anonyme), section de Paramètres,
`?date=` sur la page Semainier, tests (contenu, jeton inconnu, régénération, isolation des foyers). Aucun changement de compose.

## Hors V1

- Événements d'Outlook affichés dans le semainier (lecture d'une adresse iCal privée par l'API).
- Écriture directe dans Outlook par Microsoft Graph : faite par l'[ADR 0038](0038-planner-outlook-sync.md) (calendrier
  Outlook.com personnel) ; le flux reste pour les autres calendriers.
- Un flux par adulte, ou filtré (seulement les repas, seulement le sport).
- Tâches avec une heure dans le flux.

## Questions ouvertes

- Le délai de relecture d'Outlook gênait à l'usage : la voie Microsoft Graph est prise par l'[ADR 0038](0038-planner-outlook-sync.md).

## Conséquences

- L'utilisateur voit toute sa journée dans Outlook, au travail comme sur l'iPhone.
- Quiconque obtient l'adresse lit les repas et les séances du foyer, jusqu'à ce qu'elle soit régénérée.
- Un changement fait dans LifeOS arrive dans Outlook avec quelques heures de retard au plus.
