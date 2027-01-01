# ADR 0034 — Notifications : à l'heure, séries en jeu, à traiter, cloche et messages de Claude

Statut : accepté, 2026-12-09 ; terminé le 2026-12-12 (validé par l'utilisateur, reste à l'essayer à l'usage et à ajuster). Maquette validée le 2026-12-09 sur le canevas des maquettes (« Notifications — ordinateur » et
« — smartphone »). Livraison par lots : (1) la cloche et les tâches à l'heure, livré le 2026-12-09 ; (2) série en jeu, objectifs
et « À traiter », livré le 2026-12-09 ; (3) messages de Claude, livré le 2026-12-09. Étend l'[ADR 0024](0024-iphone-web-app.md) (Web Push, résumés du matin, du midi et du soir) et
l'[ADR 0011](0011-conversational-assistant-mcp.md) (outils MCP).

## Contexte

L'ADR 0024 a livré quatre rappels groupés en trois résumés par jour. L'utilisateur veut que les notifications deviennent le
moyen de « gérer tout ce qu'il y a dans l'appli » : une tâche à une heure précise, une série qui va casser, ce qui attend
une action (propositions de Claude, Garmin en panne, relevé bancaire), et une liste dans l'appli pour retrouver une
notification balayée. Il veut aussi des rappels de préparation (« demain bureau et CrossFit : prépare ton sac ce soir », « les
enfants ont école : sacs prêts ? »). Ces derniers demandent de connaître son agenda : il les confie à une tâche planifiée de
Claude, qui lit Google Agenda, pas à LifeOS. Les notifications ne sont pas encore en service (clés VAPID absentes).

## Décision

### Forme : mixte

- Les **résumés** du matin, du midi et du soir restent (ADR 0024), aux heures choisies, envoyés seulement s'il reste quelque chose.
- Ce qui a une heure part **seul, à son heure** : tâches à l'heure, série en jeu, messages de Claude.

### Tâches à l'heure

- Un todo et une routine du foyer reçoivent une **heure facultative** et un choix **« Me prévenir »** : non, à l'heure,
  15 minutes avant, 1 heure avant (« à l'heure » par défaut quand une heure est donnée). Sans heure, rien ne change : la
  tâche figure dans le résumé du matin.
- La notification donne le titre et l'heure, et mène à la tâche ; une tâche déjà cochée n'envoie rien.

### Sport

- **Série en jeu** : à une heure réglable (20:00 par défaut), une notification liste les défis du jour et les routines
  sportives pas encore faits dont la série atteint 3 jours ou plus, avec la longueur de la série et les jokers restants.
- **Routines à avancer** (2027-01-01) : aux heures que chaque compte choisit (12 au plus ; 12:00, 15:00 et 18:00 par défaut ;
  aucune = coupé), une notification liste les routines sportives du jour du profil principal qui sont en retard (« Squat
  profond : 1 sur 6 séries »). Les séries sont attendues peu à peu : à la i-ème de n heures, i / (n + 1) d'entre elles. Rien
  pour une routine dans le rythme ; une routine « midi » compte à partir de 14:00, une routine « soir » à partir de 18:00.
- **Objectifs de la semaine** : dans le résumé du soir, une ligne pour chaque objectif qui ne peut plus être atteint qu'en
  faisant une séance chaque jour restant (ou plus du tout).

### À traiter

- Une liste d'éléments qui **restent tant qu'ils ne sont pas traités**, calculée à la lecture depuis les contrats des modules :
  propositions de Claude en attente (recettes, exercices, films et séries, livres, jeux de société, jeux vidéo), Garmin sans synchronisation réussie depuis
  24 heures (jamais synchronisé : rien), relevé bancaire du mois passé absent à partir du 5 du mois pour un compte dont un relevé
  a été importé ces trois derniers mois (au-delà, le compte est tenu pour fermé). Le Budget publie pour cela un contrat de
  lecture, lu par les Rappels seulement : un module de synthèse en lit un autre par son contrat publié, jamais ses tables.
- Les **propositions de Claude** (recettes, exercices, films et séries, livres, jeux de société, jeux vidéo) quittent « À traiter » une fois **vues**
  (2026-12-21) : toucher la ligne ou « Tout marquer comme lu » retient combien il y en avait (table
  `reminders.seen_proposals`, par compte et par type). Les suggestions restent dans leur module (« Suggérés ») ; une nouvelle
  suggestion fait revenir la ligne, et une proposition acceptée ou refusée fait redescendre ce qui est retenu. Garmin, Outlook,
  séances à valider et relevé restent tant que la cause demeure.
- Les **repas et séances proposés dans le Semainier** ([ADR 0035](0035-meal-planner.md), [ADR 0036](0036-sport-in-planner.md))
  tiennent sur une ligne, la première : « 14 repas et 5 séances à accepter » (2026-12-23). Datés, ils restent jusqu'à la réponse
  ou l'expiration, même vus. Les Rappels les comptent par `PlanningReadContract` ; même interrupteur que les propositions.
- Elle est en tête de la cloche ; le résumé du matin y ajoute une ligne « N choses à traiter ». Chaque type se coupe dans
  les réglages (il reste alors seulement dans la cloche).

### La cloche

- Une **cloche** dans l'en-tête, avec le nombre de non lues, ouvre la page Notifications : « À traiter » puis « Reçues »
  (par jour, non lues marquées, « Tout marquer comme lu »). Toucher une notification, ici ou sur
  l'appareil, la marque lue et ouvre **son message en entier** (`/notifications/<id>`), avec un bouton vers la page concernée
  (2026-12-23 : ouvrir directement la page faisait perdre le message).
- Une notification se **supprime** (2026-12-23) par la corbeille de sa ligne ou de son message, ou, sur téléphone, en
  **glissant la ligne vers la gauche** ; sans question, « Annuler » la fait revenir pendant 6 secondes. Supprimée, elle quitte la
  cloche mais reste en base jusqu'à ses 30 jours : elle n'est pas renvoyée et compte toujours dans les 5 messages de Claude du jour.
- Chaque notification envoyée est gardée **30 jours**, par compte, même sans appareil abonné ou sans clés VAPID : la cloche
  marche sans Web Push.

### Messages de Claude

- Un outil MCP **`send_notification`** (titre, texte, page à ouvrir facultative) envoie une notification au compte et la garde
  dans la cloche. Usage prévu : la tâche planifiée du soir de Claude, qui lit Google Agenda (bureau ou maison, école des
  enfants, séances prévues) et dit quoi préparer pour le lendemain.
- Au plus **5 messages par jour** ; un interrupteur « Messages de Claude » les coupe. L'API ne fait que relayer : elle
  n'appelle aucun fournisseur d'IA ni Google Agenda.

### Réglages

- Paramètres › Notifications : l'appareil (activer, envoyer un essai), les heures des résumés, puis des interrupteurs par
  groupe : dans les résumés (compléments, routines sportives, tâches du jour, bilan du soir, objectifs), seules à leur heure
  (tâches avec une heure, série en jeu), à traiter (propositions de Claude, Garmin, relevé bancaire), Claude (messages).
- Sans clés VAPID, un bandeau le dit ; la cloche reste.

### Hors périmètre

- Le lien avec Google Agenda (éviter les doublons, relier une séance faite) : au semainier. Les séances de sport datées y
  sont venues avec l'[ADR 0036](0036-sport-in-planner.md) : « Me prévenir » sur une séance prévue, « séances à valider » dans
  « À traiter ».
- La semaine type bureau ou maison et les jours d'école : dans Google Agenda, lus par Claude.
- Les rendez-vous de santé et les analyses à refaire.

## Conséquences

- Module de synthèse « Rappels » (ADR 0024) étendu : réglages (heure de la série en jeu, interrupteurs), une table des
  notifications envoyées (30 jours) et des messages de Claude ; il lit les contrats publiés de Tâches, Sport, Santé, Budget,
  Alimentation, Films et séries, Jeux, et l'état de Garmin. Aucun module ne le lit.
- Tâches : heure et « Me prévenir » sur les todos et les routines du foyer (migration), dans l'éditeur et les outils MCP.
- Le service de fond, qui regarde chaque minute, envoie aussi les notifications à l'heure ; une notification manquée de plus de
  45 minutes n'est pas envoyée en retard, mais elle reste dans la cloche.
- Mise en service par l'utilisateur : clés VAPID dans Portainer (`WEBPUSH_PUBLIC_KEY`, `WEBPUSH_PRIVATE_KEY`,
  `WEBPUSH_SUBJECT`), puis activation sur l'iPhone.
