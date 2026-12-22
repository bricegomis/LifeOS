# ADR 0031 — Convention des routes de l'API

Statut : accepté, 2026-12-07. Livré en code le 2026-12-07. Complète l'[ADR 0009](0009-modular-monolith-and-planning-core.md)
(un module, un préfixe).

## Contexte

Les routes avaient grandi module par module avec des préfixes inégaux : l'Alimentation éclatée en `/api/foods`,
`/api/recipes`, `/api/products`, `/api/stores`, `/api/receipts`, `/api/reviews`, `/api/food-needs` ; le Sport à la fois
sous `/api/sport` et `/api/sport-templates` ; l'import Garmin sous `/api/import/garmin` pour trois modules à la fois ;
quelques verbes dans l'URL (`/devices/remove`) et des routes que plus aucun client n'appelait.

## Décision

```
/api/{module}/{ressource-au-pluriel}[/{id}[/{sous-ressource ou action}]]
```

- **Un préfixe par module** : `food`, `sport`, `tasks`, `health`, `reading`, `screen`, `games`, `budget`, `reminders`,
  et pour le noyau `households` (foyer, membres, profils) et `account` (ce qui est propre au compte : connexions de
  l'assistant, jetons d'import, liaison Garmin).
- Segments fixes en **kebab-case** (minuscules, chiffres, tirets) ; les paramètres sont typés (`{id:guid}`).
- **Imbrication seulement quand la clé étrangère l'impose**, sur un niveau : `/api/food/recipes/{id}/ingredients/{ingredientId}`,
  `/api/food/foods/{id}/reviews/{reviewId}`.
- Le CRUD est dit par la méthode HTTP, **jamais de verbe CRUD dans le chemin** (`create`, `add`, `get`, `list`, `update`,
  `edit`, `save`, `delete`, `remove`). Une action qui n'est pas du CRUD se place après l'id (`POST /api/health/markers/{id}/archive`,
  `POST /api/tasks/todos/{id}/complete`) ou sur une ressource unique (`POST /api/account/garmin/sync`).
- **Un service externe importe sous le module qu'il alimente** : `/api/{module}/import/{source}/…`
  (`/api/sport/import/garmin/activities/{activityId}`, `/api/health/import/garmin/wellness`,
  `/api/account/import/garmin/status`). Ces routes, et elles seules, acceptent le jeton d'import.
- **Exceptions**, hors du motif et listées une à une : la connexion OAuth (`/connect/authorize`, `/connect/token`),
  la découverte (`/.well-known/oauth-protected-resource`, `…/mcp`), l'assistant (`/mcp`), `/api/version` (public) et `/healthz` (public,
  contrôle de santé du conteneur : l'API répond et joint PostgreSQL, rien d'autre).
  Les noms des outils MCP ne sont pas des routes et ne suivent pas cette convention.

`RouteConventionTests` (tests d'intégration) lit toutes les routes de l'application et échoue si l'une sort du motif,
si un module n'est pas connu ou si le jeton d'import sert ailleurs que sous `/import/`. Un nouveau module ajoute son
préfixe à la liste de ce test.

## Conséquences

- Les routes ont été renommées d'un coup, sans alias : il n'y a pas d'app iPhone embarquant son propre front (seulement
  la web app ajoutée à l'écran d'accueil, qui prend la nouvelle version à l'ouverture). Les coches en attente hors ligne
  (`/tasks/…`, `/health/supplements/…`) n'ont pas changé de chemin.
- `garmin-sync` appelle les nouvelles routes ; l'image de l'API et celle du service pouvant être remplacées à quelques
  minutes d'écart, une synchronisation peut échouer une fois, la suivante reprend.
- Routes retirées faute de client (la logique reste quand un outil de l'assistant s'en sert) : `POST /api/households`,
  `GET /api/sport/days`, `GET /api/sport/exercises/reference`, `PUT|DELETE /api/sport/routines/{id}/completions`,
  `POST /api/sport/routines/{id}/sessions/log`, `GET /api/health/wellness/{date}/raw`.
