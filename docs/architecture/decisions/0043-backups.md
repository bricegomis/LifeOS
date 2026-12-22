# ADR 0043 — Sauvegarde chiffrée hors du serveur

- Statut : acceptée le 2026-12-22 (lot 2 du plan d'amélioration), livrée en deux PR : l'image, puis le service dans le compose.

## Contexte

La base et onze volumes de fichiers vivent sur un seul serveur, sans copie. L'ADR 0001 demandait des sauvegardes
régulières et une restauration essayée ; rien ne le faisait. L'appli contient maintenant des données qu'on ne retrouve
pas ailleurs (santé, budget, notes).

## Décision

- Un conteneur à part, `lifeos-backup` (`src/backup`), comme `garmin-sync` : il lit, il n'écrit jamais dans LifeOS. Les
  volumes sont montés en lecture seule. Sans `BACKUP_REPOSITORY` et `BACKUP_PASSWORD`, il reste inactif.
- **Chaque nuit à 3 h** (heure de Paris) : `pg_dump`, puis une copie [restic](https://restic.net) qui contient la base et
  tous les volumes, y compris les clés Data Protection et les jetons Garmin. restic chiffre avant l'envoi et n'envoie
  que ce qui a changé. Un échec est retenté toutes les heures.
- **Conservées** : 7 copies quotidiennes, 5 hebdomadaires, 12 mensuelles.
- **Chaque semaine**, la dernière copie est relue et sa base restaurée dans un PostgreSQL jetable, dans le conteneur :
  l'essai échoue si la base restaurée n'a pas de foyer. Une sauvegarde jamais restaurée ne prouve rien.
- **Un échec se voit** : le conteneur devient *unhealthy* après 36 h sans copie, un essai raté ou 10 jours sans essai.
- **Hors du serveur** : la destination est toute adresse acceptée par restic (S3, SFTP, B2). Un disque du même serveur
  ne protège pas de sa perte.
- **`HEALTH_FILES_KEY` et `BACKUP_PASSWORD` ne sont pas dans la copie.** L'utilisateur les garde dans son gestionnaire de
  mots de passe, avec `AUTH_ENCRYPTION_KEY`. Sans la première, les fichiers de santé restaurés sont illisibles ; sans la
  seconde, toute la copie l'est.

## Conséquences

- Un nouveau volume est aussi monté dans ce service.
- `pg_dump` doit être au moins aussi récent que le serveur : l'image part de `postgres:18-alpine`, à monter avant PostgreSQL.
- Quelqu'un qui prend le contrôle du serveur peut effacer les copies : une destination qui garde les versions
  supprimées (verrou ou historique du stockage) s'en protège.
- La base et les fichiers ne sont pas copiés au même instant : un fichier ajouté entre les deux est en trop, sans gêne ;
  un fichier supprimé entre les deux manque à la copie.
