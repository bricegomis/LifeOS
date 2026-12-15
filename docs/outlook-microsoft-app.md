# Application Microsoft du semainier dans Outlook

La synchro du semainier vers un calendrier Outlook.com
([ADR 0038](architecture/decisions/0038-planner-outlook-sync.md)) passe par Microsoft Graph au nom du compte
Outlook.com de l'utilisateur. Il faut pour cela une **application Microsoft** enregistrée une fois. C'est un client
public : elle n'a **pas de secret** et pas d'adresse de retour, la connexion se faisant par un code à saisir sur
`microsoft.com/link`. Son identifiant n'est pas un secret.

## 1. Un annuaire Microsoft Entra

Depuis juin 2024, Microsoft n'accepte plus d'enregistrer une application avec un compte personnel seul : il faut un
annuaire (« tenant ») Microsoft Entra. Le plus simple est d'ouvrir un compte Azure gratuit avec le compte Outlook.com :
il crée l'annuaire. Rien n'y est facturé, l'enregistrement d'une application est gratuit.

## 2. Enregistrer l'application

Dans le [centre d'administration Microsoft Entra](https://entra.microsoft.com), **Applications → Inscriptions
d'applications → Nouvelle inscription** :

1. Nom : `LifeOS` (c'est ce que Microsoft affiche lors de la connexion).
2. Types de comptes pris en charge : **Comptes Microsoft personnels uniquement**.
3. URI de redirection : aucune.
4. Enregistrer.

Puis, dans l'application créée :

1. **Authentification → Paramètres avancés → Autoriser les flux de clients publics : Oui**, enregistrer.
2. **Autorisations d'API → Ajouter une autorisation → Microsoft Graph → Autorisations déléguées** :
   `Calendars.ReadWrite`, `offline_access`, `openid`, `profile`. Aucun consentement administrateur n'est nécessaire :
   l'utilisateur consent lui-même à la connexion.
3. **Vue d'ensemble** : copier l'**ID d'application (client)**, un GUID.

## 3. Le donner à LifeOS

L'identifiant va dans `src/backend/src/LifeOS.Api/appsettings.json`, par une petite PR :

```json
"Outlook": { "ClientId": "<ID d'application (client)>" }
```

Pas de variable ni de changement du compose : l'identifiant est public. Une fois l'image déployée, la section
« Semainier dans Outlook » de Paramètres propose « Connecter Outlook.com ».

## 4. Connecter et partager

1. Paramètres → « Semainier dans Outlook » → « Connecter Outlook.com » : LifeOS montre un code ; l'ouvrir sur
   `microsoft.com/link`, le saisir, se connecter avec le compte Outlook.com et accepter.
2. LifeOS crée lui-même le calendrier « LifeOS » dans ce compte et y écrit, à la minute près, les repas acceptés et les
   séances prévues.
3. Dans Outlook.com, partager ce calendrier avec l'adresse du travail (« peut voir tous les détails »), puis l'accepter
   dans l'Outlook du travail. Retirer ensuite l'ancien abonnement .ics, sinon tout apparaît deux fois.

Si Microsoft refuse le jeton (mot de passe changé, accès retiré, 90 jours sans usage), Paramètres affiche « À
reconnecter » et « À traiter » le signale au bout d'une heure ; la reconnexion reprend là où la synchro s'était arrêtée.
