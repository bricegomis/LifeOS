# ADR 0024 — iPhone : la web app « Faire »

Statut : accepté, 2026-11-29 ; hors ligne, onglet « Maintenant » et notifications livrés le même jour. Plan 3 de la revue UX du 2026-11-28. Avance une partie de l'étape 6
de la [roadmap](../../01-roadmap.md) sans Capacitor. Complète l'[ADR 0023](0023-navigation-and-day.md). Modifiée par
l'[ADR 0035](0035-meal-planner.md) (onglet Semainier, repas dans « Maintenant » et hors ligne).

## Contexte

L'app iPhone actuelle est le site dans une WebView Capacitor, installée depuis Xcode avec un compte
Apple gratuit : elle embarque sa propre copie du site, doit être réinstallée chaque semaine et ne peut
pas recevoir de notifications push (APNs demande l'abonnement développeur). Le site ajouté à l'écran
d'accueil (web app) se met à jour à chaque déploiement, peut fonctionner hors ligne avec un service
worker et reçoit des notifications push depuis iOS 16.4. La vision demande de « cocher ce qui est
fait, y compris sans réseau ».

## Décision

L'expérience iPhone passe par **la web app**, pas par Capacitor (décision de l'utilisateur,
2026-11-29). Le code Capacitor reste en l'état jusqu'à l'étape 6.

### Hors ligne

- Un **service worker** (celui d'Angular) garde la coquille de l'application : elle s'ouvre sans
  réseau. `config.js`, réécrit au démarrage du conteneur, n'est pas figé : il est lu sur le réseau
  d'abord, sa dernière copie sert hors ligne. Pas de service worker dans l'app Capacitor.
- **Mise à jour sans réinstaller** : à l'ouverture et à chaque retour à l'écran, l'app cherche une
  nouvelle version. Prête dans les 15 s qui suivent, sans fenêtre ouverte, elle recharge d'elle-même ;
  sinon un message « Nouvelle version de LifeOS disponible » propose « Recharger ». Une version en cache
  cassée recharge l'app. L'icône de l'écran d'accueil n'est jamais à supprimer et remettre.
- **Nouveautés** (2026-12-22) : quand l'app s'ouvre sur une version qui apporte du neuf, une fenêtre
  « Nouveautés » (plein écran sur téléphone) liste par date ce qui a changé ; fermée, elle ne revient
  plus sur cet appareil. Au premier passage elle montre les 3 dernières entrées, ensuite celles pas
  encore vues (5 au plus) ; Paramètres › Compte et appareil, « Voir les nouveautés », rouvre toute la
  liste. La liste est écrite à la main dans l'interface (`core/release-notes/release-notes.ts`), une
  entrée par livraison visible ; une livraison technique n'en ajoute pas et n'ouvre rien.
- Les **lectures de la journée** (tâches du jour, routines et défis, compléments, nuit, séances et
  semaine, état de Garmin) sont gardées sur l'appareil à chaque réponse ; sans réseau, la dernière
  copie est affichée, avec un bandeau « Hors ligne ». Les copies de plus de trois jours sont oubliées.
- Une page du jour laissée ouverte **relit ses données** quand le jour change ou au retour après cinq minutes d'absence.
- Les **coches de l'accueil** (todo fait, routine du foyer faite, complément pris ou décoché) faites
  sans réseau sont mises en file sur l'appareil, restent affichées cochées, et partent dans l'ordre
  au retour du réseau, avec le jour où elles ont été faites. Une coche refusée par l'API au retour
  est retirée de la file et signalée ; une API qui redémarre (502), une session à renouveler ou trop de demandes la laissent en
  attente jusqu'au prochain retour sur l'app, une erreur propre à cette coche (500) une semaine au plus. Les autres écrans demandent le réseau.
- Les données gardées restent dans le navigateur de l'appareil (stockage local), santé comprise :
  c'est l'appareil de l'utilisateur ; la déconnexion les efface, d'où qu'elle soit lancée. La session ne
  prend fin que si l'API refuse le jeton, jamais parce qu'elle est injoignable.

### Notifications

- Les notifications passent par le **Web Push** standard : l'API signe avec des clés VAPID
  (configuration `WebPush:PublicKey`, `WebPush:PrivateKey`, `WebPush:Subject`) ; sans clés, les
  notifications sont simplement indisponibles. Elles demandent iOS 16.4 ou plus et la web app
  ajoutée à l'écran d'accueil.
- Quatre rappels (choix de l'utilisateur), chacun activable : compléments par moment (matin, midi,
  soir, s'il reste des prises de ce moment), routines sportives prévues et pas faites, tâches du jour
  (todos et routines du foyer du jour et en retard), bilan du soir (ce qui reste à cocher et le bilan
  santé).
- **Les heures sont choisies par l'utilisateur** dans Paramètres (matin, midi, soir) ; sans heure,
  pas de rappel. Chaque appareil s'abonne de son côté ; un rappel n'est envoyé qu'une fois par jour.
- Les rappels sont calculés par l'API à l'heure dite, en lisant les contrats publiés des modules
  (Tâches, Sport, Santé) : un module de synthèse « Rappels », comme le Budget, qu'aucun module ne lit.
  Le contenu reste court et ne cite pas la santé au-delà du nombre de prises.

### Onglet « Maintenant »

- Sur téléphone, un premier onglet **Maintenant** (choix de l'utilisateur) montre le moment présent
  en grandes tuiles : la routine sportive à démarrer, les prises du moment, le défi du jour, la nuit,
  puis les deux ou trois choses suivantes. L'onglet Aujourd'hui garde la journée complète.
- Semainier ([ADR 0035](0035-meal-planner.md)) : le repas du moment, sinon le prochain repas du jour pas encore mangé,
  a sa tuile dans « Maintenant » avec « Mangé » et le repas suivant (« Ensuite »), l'onglet Semainier vient juste après
  « Maintenant », et les repas du jour sont gardés sur l'appareil comme les autres lectures de l'accueil ; un repas
  coché hors ligne part au retour du réseau.

## Conséquences

- Nouvelle dépendance `@angular/service-worker` (officielle Angular). Côté API, la bibliothèque Web
  Push `Lib.Net.Http.WebPush` et un schéma `reminders` (réglages des rappels par compte, abonnements par appareil) ;
  un service de fond regarde chaque minute les moments venus (rappel manqué de plus de 45 minutes : pas d'envoi en retard).
  Les clés se créent avec `npx web-push generate-vapid-keys` et se donnent au conteneur (`WEBPUSH_PUBLIC_KEY`,
  `WEBPUSH_PRIVATE_KEY`, `WEBPUSH_SUBJECT`), jamais dans le dépôt.
- nginx ne met pas en cache `ngsw-worker.js`, `ngsw.json`, `index.html` ni `config.js`.
- L'app Capacitor installée ne reçoit rien de tout cela ; elle reste pour l'étape 6.
