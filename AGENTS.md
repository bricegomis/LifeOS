# LifeOS

## Stack and active scope
- Angular 22 + TypeScript in `src/frontend-angular`, UI kit Angular Material 3 with the
  LifeOS theme (ADR 0016) on every screen: Material components, Material Symbols, the
  `lo-*` classes and `shared/ui` components, colours from `--mat-sys-*` only. New screens
  follow it; `src/app/ui-kit.spec.ts` checks it.
- ASP.NET Core / EF Core / PostgreSQL in `src/backend`.
- The API signs users in with Google and is its own OAuth server (ADR 0011); no Supabase.
- Modules in place: Food (generic foods, recipes, products and prices, receipts kept as
  stored photos), Sport (sessions, goals, challenges, exercises, routines, Garmin import),
  Tasks, Health (private to the account), Reading (books, readings, series), Films and series (household titles followed per
  episode, viewings per profile, suggestions), Board games (household game library rated per profile, extensions, BGG rating,
  suggestions), Video games (household library rated per profile, IGDB, suggestions), Notes (Markdown pages private to the account) and the synthesis module Budget (private to the
  account). `src/garmin-sync` copies Garmin Connect through the import endpoints.
  The first week planner was removed (ADR 0008); the new one, meals first, is decided (ADR 0035, mockup validated): its API, Claude's tools, the Semainier page and today's meals on the home page exist.
- Products are commercial price references subordinate to foods, not a competing library.
- Target (ADR 0009): modular monolith with Food, Sport, Tasks, Health and Planning
  modules, plus synthesis modules such as Budget (ADR 0020); the planner is the core, filled by proposals from an external AI agent
  that the user validates.
- No stock, shopping list or Vue frontend. The API never calls an AI provider; it calls a public data source only
  when an ADR decides it (ADR 0027: film and series ratings from TMDB and OMDb); ADR 0038 lets it write the household's
  Outlook.com calendar through Microsoft Graph.

## Working rules
- Read relevant documentation: `docs/PROJECT.md` (current state), `docs/01-roadmap.md`
  (step order), ADR 0006/0007 (current model), ADR 0010 (step 1 target food model),
  ADR 0011 (step 1 bis: MCP assistant, own OAuth server replacing Supabase),
  ADR 0012 (food classification: family, roles, conservation, season, tags),
  ADR 0013 (step 2 sport module: sessions, weekly goals, daily challenges),
  ADR 0014 (sport: daily routines and exercise library),
  ADR 0015 (sport rework: pages per element, routine passes),
  ADR 0016 (UI kit: Angular Material and screen conventions),
  ADR 0017 (step 3 tasks module: todos, routines, projects, all-tasks page),
  ADR 0018 (step 5 health module: supplements, symptoms, blood markers, documents),
  ADR 0019 (Garmin import: sessions, VO2max, sleep and recovery),
  ADR 0020 (budget: planned lines, OFX operations, rules, private to the account),
  ADR 0021 (home page « Aujourd'hui »: one card per kind of thing to do today, on phone and computer),
  ADR 0022 (step 8 reading: book library, readings, quotes, series),
  ADR 0023 (navigation and day: phone tab bar, check row, quick capture, palette),
  ADR 0024 (iPhone web app: offline home, queued ticks, Web Push reminders),
  ADR 0025 (step 9 films and series: per-episode tracking, viewings per profile, « À voir enfants », season ratings, Claude's suggestions),
  ADR 0026 (health genotype: followed variants read in the raw SelfDecode file, ApoE),
  ADR 0027 (public ratings of films and series from TMDB then OMDb, fetched by the API),
  ADR 0028 (exercises by muscle: physiotherapist's card, silhouette, catalogue, Claude's proposals),
  ADR 0029 (step 10 board games: game library, ratings per profile, extensions, BGG rating, suggestions),
  ADR 0030 (food needs per profile with reintroduction steps and trials, kitchen equipment, recipes suggested by Claude),
  ADR 0031 (API routes: `/api/{module}/{resource}`, kebab-case, imports under `/api/{module}/import/{source}`),
  ADR 0032 (assistant tips: a floating sparkle with example requests to Claude on the module pages),
  ADR 0033 (health: shared marker catalogue, ranges and targets by sex and age, declared unit conversions),
  ADR 0034 (notifications: tasks at their time, streaks at stake, « À traiter », the bell, Claude's messages),
  ADR 0035 (step 4 meal planner: meals proposed by Claude, made of elements, free-text rules, no stock nor shopping list),
  ADR 0036 (step 4 bis sport in the planner: planned sessions validated by Garmin, routines placed by Claude; lot 0: session follow-up, growing goals, guidelines; lot 1: Planning API of planned sessions and Claude's tools; lot 2: the Semainier page with the sessions; lot 3: home page, « Me prévenir » and « À traiter »),
  ADR 0037 (the Semainier in Outlook: a secret, read-only iCal feed of the household's accepted meals and planned sessions),
  ADR 0038 (the Semainier written every minute to a « LifeOS » calendar of a personal Outlook.com account through Microsoft Graph),
  ADR 0039 (day statuses in the Semainier: office, remote, travel or off per profile and day, read by Claude, nothing inferred),
  ADR 0040 (CrossFit: movements with aliases, Rx and scaling, glossary, WOD of a done session),
  ADR 0041 (library norm: one behaviour and one code shape for every household library),
  ADR 0042 (video games: household library, ratings per profile, IGDB, Claude's suggestions),
  ADR 0044 (usages chosen per account: a switched-off usage is hidden everywhere, data kept),
  ADR 0045 (sport « Où j'en suis »: time run without a stop, distances, stops, sourced French figures; weekly challenge levels and a pause),
  ADR 0046 (notes: private Markdown pages in a tree, wiki links by id, versioned autosave, capture from every page, link titles, Claude's tools),
  ADR 0048 (week review: a « Bilan » tab in the Semainier with computed figures, Claude's comment and the user's note),
  ADR 0047 (prices of planned meals: quantity eaten, the food's reference price, else Claude's estimate; shown in the Semainier and, on request, under a budget envelope),
  ADR 0049 (meals: dishes with their own ingredients shared between meals by share, foods in g, ml or pièce, no portions, recipes as models),
  ADR 0050 (tasks in the Semainier: timed todos and routines as blocks, the others in a day strip, « Privé »; then events, not built yet),
  ADR 0051 (bags « Prêt à partir »: reusable packing lists in Tasks, bank-card-size cards as a PDF built on demand, « À réimprimer »),
  ADR 0009 (target architecture and module boundary rules).
- Prefer simple implementations; no unnecessary dependencies or speculative features.
- Preserve household isolation and historical snapshots, IDs, aliases, sources and prices.
- Never infer catalogue links by name or invent unit conversions.
- Angular checks: `npm test`, `npm run type-check`, `npm run lint`, `npm run build`, then `npm run e2e` (browser tests on that build).
- Backend checks: `dotnet test` from `src/backend`; integration tests require Docker.
- Every stored file goes to a named Docker volume: a new storage is declared in
  `src/backend/src/LifeOS.Infrastructure/Files/StorageVolumes.cs`, the Dockerfile folders and
  `docker-compose.yaml` (path, mount, `name: lifeos_*` volume); no `VOLUME` in the Dockerfile.
  Tests check it and the API refuses to start in a container when a storage is not mounted.
- API routes follow ADR 0031: `/api/{module}/{resource-plural-kebab}[/{id}[/{sub-resource or action}]]`, one prefix
  per module, no CRUD verb in the path; a new module adds its prefix to `RouteConventionTests`, which fails otherwise.
- Update directly affected docs for significant changes; do not rewrite historical migrations.
- While the project is in test (2026-11-28), a PR is merged as soon as its CI is green, migrations included,
  without asking nor waiting for a backup; this changes once the app holds critical data.
