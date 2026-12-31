# ADR 0038 — Le semainier écrit dans un calendrier Outlook.com

Statut : accepté, 2026-12-15 ; livré en code le 2026-12-15, application Microsoft enregistrée le même jour
([outlook-microsoft-app.md](../../outlook-microsoft-app.md)). Cadrage mené avec l'utilisateur le 2026-12-15 ; maquette validée le même jour (canevas
« LifeOS — Maquettes », planches « Synchro Outlook.com — Paramètres, Outlook du travail et « À traiter » (ordinateur) » et
« — Paramètres sur le téléphone »). Prolonge l'[ADR 0037](0037-planner-calendar-feed.md) (flux iCal), dont elle reprend le
contenu, et s'appuie sur l'[ADR 0034](0034-notifications.md) (« À traiter ») et l'[ADR 0009](0009-modular-monolith-and-planning-core.md).
Modifié par l'[ADR 0050](0050-tasks-and-events-in-planner.md) : les tâches à l'heure y partent aussi, « Occupé » seul quand elles sont privées.

## Contexte

Le flux iCal de l'ADR 0037 marche, mais Outlook le relit à son rythme, souvent plusieurs heures après un changement : un
repas déplacé ou une séance validée par Garmin n'apparaît pas tout de suite au travail ni sur l'iPhone. L'utilisateur veut
un calendrier dédié à LifeOS, à jour en une minute environ.

Écrire directement dans Outlook passe par Microsoft Graph. Sur le compte du travail, l'accord du service informatique
serait en général nécessaire et pourrait être refusé ou retiré. Sur un compte **Outlook.com personnel**, rien de tel ; et
d'après Microsoft, un calendrier partagé par un compte Outlook.com se met à jour **aussitôt** chez celui qui le reçoit,
y compris dans un Microsoft 365 d'entreprise (entre deux entreprises, c'est environ toutes les trois heures).

## Décision

### Le montage

- LifeOS écrit dans un calendrier « **LifeOS** » du compte **Outlook.com personnel** de l'utilisateur, par Microsoft Graph
  (droits délégués `Calendars.ReadWrite` et `offline_access`).
- L'utilisateur **partage** ce calendrier depuis Outlook.com avec son adresse du travail (« Peut voir tous les détails ») et
  accepte l'invitation au travail. L'iPhone et le Mac le voient par l'appli Outlook avec le compte personnel.
- **Une connexion par foyer**, faite par un adulte du foyer, comme le flux.
- **Le flux iCal reste** : il sert à un autre calendrier (Google, un deuxième Outlook). La section de Paramètres rappelle de
  retirer l'abonnement .ics d'Outlook une fois la synchro en place, sinon chaque repas apparaît deux fois.
- L'API appelle Microsoft (`login.microsoftonline.com` et `graph.microsoft.com`) : c'est une écriture vers le calendrier de
  l'utilisateur, décidée ici ; ce n'est pas un fournisseur d'IA, et l'API n'y lit rien d'autre que ce qu'elle a écrit.

### Prérequis, une fois

- Une **application Microsoft** inscrite par l'utilisateur dans un annuaire Microsoft Entra (depuis juin 2024, une
  application doit être inscrite dans un annuaire ; un compte Azure gratuit en donne un). Type de comptes : « comptes
  Microsoft personnels » ; « flux clients publics » autorisés ; aucun secret, aucune adresse de retour. Les étapes sont dans
  [outlook-microsoft-app.md](../../outlook-microsoft-app.md).
- Son **identifiant d'application** (public, pas un secret) est écrit dans `appsettings.json` (`Outlook:ClientId`), donc
  pas de changement de compose. Sans identifiant, la section de Paramètres dit que la synchro n'est pas configurée et
  renvoie à l'adresse .ics.

### Connexion

- Dans **Paramètres**, la section « Semainier dans Outlook » propose « **Connecter Outlook.com** ».
- La connexion se fait par **code à saisir** (flux « device code » de Microsoft) : LifeOS affiche un code et l'adresse
  `microsoft.com/link`, l'utilisateur s'y connecte avec son compte Outlook.com et accepte « Lire et écrire tes calendriers ».
  La section se met à jour d'elle-même ; le code expire au bout de 15 minutes, « Annuler » l'abandonne.
- Pas de secret d'application qui expire : seul le **jeton de renouvellement** de Microsoft est gardé, **chiffré** par la
  protection de données de l'API (clés du volume `lifeos_dataprotection_keys`). Microsoft le remplace à chaque usage et il
  reste valable 90 jours sans usage ; la synchro s'en sert chaque minute, il ne devrait donc pas expirer. Changer le mot de
  passe Microsoft ou retirer l'accès le rend invalide : la section passe à « À reconnecter ».
- À la première connexion, LifeOS crée le calendrier « LifeOS » dans le compte et garde son identifiant. Si ce nom est déjà
  pris (par exemple un ancien calendrier laissé figé), il crée « LifeOS (2) ».

### Synchronisation

- **Chaque minute**, pour chaque foyer connecté, LifeOS calcule les événements voulus — exactement ceux du flux iCal
  (`CalendarFeedLibrary.EventsAsync` : repas acceptés, séances prévues avec ✓ / ✗, des 4 semaines passées à tout le futur)
  — et les compare à ce qu'il a déjà écrit (une **table de correspondance** : identifiant LifeOS, identifiant de
  l'événement Outlook, empreinte du contenu).
- Il **crée**, **modifie** ou **supprime** dans Graph seulement ce qui a changé. Un repas déplacé, une recette modifiée ou
  une séance validée par Garmin arrive donc dans Outlook en une minute environ ; une minute sans changement n'appelle pas
  Microsoft.
- Les événements sortis de la fenêtre (plus de 4 semaines passées) sont **laissés** dans Outlook et oubliés par LifeOS : ils
  gardent l'historique.
- **Lecture seule** : ce qui est changé dans Outlook n'est pas relu ; un événement modifié là-bas est réécrit au prochain
  changement de ce repas ou de cette séance dans LifeOS. Un événement supprimé dans Outlook est recréé à ce même moment ; un
  calendrier supprimé est recréé avec tout son contenu au prochain changement (il faut alors le partager de nouveau).
- Les événements sont écrits en texte simple, en UTC (Outlook les montre à l'heure de chacun), **sans rappel**
  (`isReminderOn` faux : les rappels restent ceux de LifeOS, ADR 0034) et marqués **Libre**, pour ne pas bloquer l'agenda.
- Microsoft limite les appels : LifeOS envoie les changements un par un et respecte `Retry-After` ; le premier envoi
  (quelques centaines d'événements au plus) peut prendre quelques minutes.

### État et alertes

- La section de Paramètres montre le compte, le calendrier et l'**état** : « À jour · dernier envoi à 14:32 », les
  changements en attente, ou « À reconnecter » avec l'heure du dernier envoi réussi et le nombre de changements en attente.
  Un échec passager (Microsoft injoignable) est retenté chaque minute sans rien dire ; après une heure, la section l'affiche
  avec l'erreur.
- Après **1 heure d'échec** (jeton refusé, ou Microsoft injoignable), une ligne « Outlook n'est plus mis à jour depuis … »
  apparaît dans « **À traiter** » de la cloche (ADR 0034), lue par Reminders dans `PlanningReadContract` ; elle s'en va
  d'elle-même une fois la synchro revenue. Elle compte avec Garmin dans le même interrupteur du résumé du matin (« Garmin
  sans synchronisation depuis 24 h, Outlook pas mis à jour depuis 1 h, séances du semainier à valider »).

### Déconnexion

- « **Déconnecter** » oublie le jeton et la table de correspondance. Le calendrier « LifeOS » **reste** dans Outlook.com tel
  qu'il est, sans plus de mises à jour ; l'utilisateur le supprime lui-même s'il veut.

### Organisation du code

- Le **Planning** possède la connexion et la synchro, comme le flux : tables `planning.outlook_connections` (foyer, compte,
  jeton chiffré, calendrier, dernier envoi réussi, échec depuis, dernière erreur) et `planning.outlook_events` (foyer,
  identifiant LifeOS, identifiant Outlook, empreinte).
- Un client Graph minimal écrit à la main sur `HttpClient` (jeton, calendrier, création / modification / suppression
  d'événement), sans SDK Microsoft ; un faux client pour les tests.
- Un service en tâche de fond (sur le modèle de `ReminderSender`) fait le passage de chaque minute, et tout de suite après
  une connexion. Le jeton d'accès de Graph reste en mémoire jusqu'à son expiration : le jeton de renouvellement sert environ
  une fois par heure.
- Routes selon l'ADR 0031 : `GET` et `DELETE /api/planning/outlook-connection` (état, déconnexion),
  `POST` et `DELETE /api/planning/outlook-connection/sign-in` (démarre la connexion et rend le code, l'abandonne),
  `POST /api/planning/outlook-connection/sign-in/poll` (demande à Microsoft si le code a été saisi).
- Pas d'outil MCP : Claude n'a rien à faire de la synchro.

### Livraison

Un lot, livré le 2026-12-15 : entités `OutlookConnection` et `OutlookEvent` (tables `planning.outlook_connections` et
`planning.outlook_events`, migration `PlannerOutlookSync`), port `IOutlookCalendar` (Application) et `OutlookGraphClient`
(Infrastructure), `OutlookSyncLibrary` et `OutlookSyncWorker` (Api), « À traiter » `outlook`, section « Semainier dans
Outlook » de Paramètres au-dessus de l'adresse .ics repliée, tests (client HTTP, connexion, écriture, changements, événement
et calendrier supprimés à la main, jeton refusé, « À traiter », reconnexion, déconnexion, isolation des foyers). Aucun
changement de compose.

## Hors V1

- Événements d'Outlook lus par LifeOS ou affichés dans le semainier.
- Changements faits dans Outlook relus par LifeOS.
- Un calendrier par adulte, ou filtré (seulement les repas, seulement le sport).
- Tâches avec une heure dans le calendrier.

## Questions ouvertes

- À vérifier dès la première connexion : que le partage Outlook.com → Outlook du travail se met bien à jour aussitôt chez
  l'utilisateur (Microsoft l'annonce ; c'est la raison du montage).

## Conséquences

- Un changement fait dans LifeOS est visible dans Outlook, au travail comme sur l'iPhone, en une minute environ.
- L'API garde un jeton qui donne accès aux calendriers du compte Outlook.com personnel ; il est chiffré, et l'utilisateur
  peut le révoquer depuis son compte Microsoft.
- Une panne côté Microsoft ou un mot de passe changé arrête la synchro jusqu'à la reconnexion, signalée dans « À traiter ».
- Une application Microsoft est à inscrire une fois, et un identifiant public à reporter dans la configuration.
