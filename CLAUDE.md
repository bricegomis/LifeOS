@AGENTS.md

# Claude Code notes for LifeOS

LifeOS is a personal, household-scoped **life planner**: food, sport, tasks and
health, tied together by a week planner (the product's core, to be rebuilt; meals first, ADR 0035). Today
only food and sport templates exist. The user writes in French; product docs and UI strings are French,
code, identifiers and code comments are English.

## Sources of truth (read before changing behaviour)
- Where we are going: `docs/00-vision.md`, ADR 0009 (modular monolith, planner core,
  proposals, external AI agent, per-person health privacy) and `docs/01-roadmap.md`
  (nine steps, step 4 being the planner; each starts with a scoping session, then a clickable mockup the user
  validates before any backend or real UI code).
- Step 1 target: ADR 0010 (simplified food module: receipts become a stored photo,
  JSON import/OCR/purchases/household groups/cooking session removed, fibres and
  recipe images added, products always complete (mandatory package contents), min/max recipe cost
  across stores, full data reset) and
  `docs/02-core-model.md`.
- Food classification: ADR 0012 (family, roles, conservation, season months, tags).
- Step 2 target: ADR 0013 (sport: logged sessions, weekly goals instead of dated
  expected sessions, daily challenges with streaks and jokers; Garmin import later).
- Step 2 extension: ADR 0014 (sport: household exercise library with image and
  instructions, daily routines per profile, one tick per exercise per day with the value
  and load really done, streak per routine, manual targets).
- Sport rework (accepted, mockup validated 2026-11-16): ADR 0015 (one page per element with
  edit popups, menu grouped by domain on desktop and phone, routine passes with one
  counter tick per set; the per-exercise effort and discomfort were removed on 2026-11-27).
- Exercises by muscle (accepted 2026-12-02, mockup validated, delivered by lots): ADR 0028 (exercise card of a
  physiotherapist: primary and secondary muscles among 36 muscles in 16 zones drawn on a front and back silhouette,
  type, contraction, level, home or gym, equipment, indications, precautions, variants, up to 6 photos, video link;
  exercises page by muscle with this week's sets; the 876 free-exercise-db exercises translated once are shared exercises
  common to every household, read-only and used as they are by routines (amended 2026-12-05, no copy); Claude's proposals
  to accept; uploaded videos later).
- Step 3 target: ADR 0017 (tasks: todos with due date, duration, priority, image or
  initial, checklist, tags; household routines on fixed dates or a delay after the last
  time, with history and streak; projects as plain groups; an all-tasks page with text search; no inbox).
- Step 5 target (brought before the planner): ADR 0018 (health: supplements with daily
  dose, period and monthly cost, one tick per supplement per day; symptom journal; blood
  markers with lab range, personal target, frequency and panels; body measures; documents
  and appointments; per-profile privacy, encrypted files, the assistant reads documents).
- Garmin import (delivered 2026-11-23): ADR 0019 (external `garmin-sync`
  service using the unofficial python-garminconnect at a pinned version, writing through
  import endpoints; the API never calls Garmin; sessions get start and end times, perceived
  effort and feeling instead of the 1-10 ressenti; Garmin values overwrite, LifeOS notes stay;
  VO2max in Sport; sleep and recovery in Health, readable by the planning agent).
- UI kit: ADR 0016 (Angular Material 3 with a LifeOS theme, Material Symbols, screen
  conventions for lists, dialogs, add buttons and actions). Applied to every screen;
  any new or changed Angular screen uses it (see `src/frontend-angular/CLAUDE.md`).
- Budget (delivered 2026-11-23): ADR 0020 (budget: private to the account,
  planned lines fixed/envelope/extra, planned and received income, bank OFX operations (deduplicated by FITID)
  classified by user rules or the assistant, spreading over N months; Budget is a synthesis
  module that may read published contracts, e.g. the supplements monthly cost).
- Home page (delivered 2026-11-26, redone 2026-12-23, mockup validated): ADR 0021 (« Aujourd'hui », the same page on phone and computer: the day's
  progress and the night in one line, then one card per kind of thing — next meal, « À rattraper », « À faire », « Bouger » with challenge rings,
  « Compléments » as pills with « Tout cocher », « Ma semaine » — through the modules' own endpoints; done items fold into « Fait aujourd'hui »;
  no steps, stress nor Garmin sync time there; « Maintenant » is gone, `/now` redirects).
- Reading, shown as « Livres et BD » (step 8, delivered 2026-11-28): ADR 0022 (reading: a book library with states
  to read / reading / read / stopped / not interested, dated readings with a 0-10 rating and
  review, series with missing tomes, quotes, menu domain « Loisirs »; no sessions, minutes or
  pages in V1; the assistant adds, imports pasted lists and recommends; since 2026-12-08 series are a tab of the page, not
  a page of their own, and have a cover, else their first tome's).
- Navigation and day (accepted 2026-11-28, delivered by steps): ADR 0023 (phone tab bar Aujourd'hui · Tâches ·
  Sport · Alimentation · Plus with a « Plus » sheet and page chips; one shared check row;
  an optional moment on routines; quick capture of a todo or a symptom; computer Ctrl K palette and side detail panel).
- iPhone web app (accepted 2026-11-29, plan 3 of the UX review): ADR 0024 (no Capacitor: Angular service worker,
  home reads kept on the device and home ticks queued offline, Web Push reminders at times the user sets).
- Films and series (step 9, delivered 2026-11-29): ADR 0025 (a household library of films and series with
  year, poster, genres; « à voir », « pas pour moi » and suggestions for the whole household, each viewing naming the profiles
  who saw it with a rating and review each (revised 2026-12-05), an « À voir enfants » tab of films a child has not seen; series tracked per episode with one dated tick each and « Vu jusqu'ici »; production status in production /
  ended / cancelled (no real ending); states suggested / to watch / watching / up to date / watched / abandoned /
  not for me; dated viewings,
  plus an optional rating per season; Claude fills « Suggérés » with a reason and the profiles it is for, accept → to watch,
  refuse → not for me; series followed by the user alone; no platform, nothing on the home page; menu domain « Loisirs »).
- Genotype (delivered 2026-11-30): ADR 0026 (health: followed genetic variants with rsID, gene, watched allele, texts and
  linked markers; the API reads their genotype in the account's one raw SelfDecode .txt and interprets nothing; ApoE
  computed from rs429358 and rs7412; Génotype tab in Analyses; the base list is added by the assistant).
- Board games (step 10, delivered 2026-12-05): ADR 0029 (board games: the household's
  game library with states suggested / at home / wanted / no longer at home / not wanted, one current 0-10 rating and
  comment per household profile (the user and each child), extensions tied to their base game, players, duration, age,
  categories, BoardGameGeek rating fetched by the API with `PublicRatings__BggApiToken`, Claude's suggestions; no plays
  in V1; menu domain « Loisirs »; new volume `lifeos_game_images`).
- Food needs and suggested recipes (accepted 2026-12-06, mockup validated, delivered 2026-12-06 in two lots — needs page,
  trials, tools; then suggested recipes): ADR 0030 (a « Besoins » page in Food:
  rules per household profile (avoid / limit / reintroduce, free subject and detail), a current step and a
  dated trial journal for each reintroduction (each trial linked to a library food, listed on the food page), profile notes, household kitchen equipment (have / don't have) and habits;
  recipes get a state in library / suggested / rejected: Claude suggests recipes made only of library foods, with a
  reason, the user accepts, edits or rejects them with a reason; Claude reads the needs before suggesting or planning).
- API routes (accepted 2026-12-07): ADR 0031 (`/api/{module}/{resource-plural-kebab}`, one prefix per module, nesting
  only when the foreign key requires it, no CRUD verb in the path, actions after the id, external imports under
  `/api/{module}/import/{source}`; exceptions `/mcp`, `/.well-known`, `/connect`, `/api/version`; `RouteConventionTests`
  enforces it and a new module adds its prefix there).
- Assistant tips (accepted 2026-12-07, mockup validated, delivered): ADR 0032 (a sparkle on the module pages where Claude can act
  — floating bottom right on the computer, a button of the top bar on the phone — with one to three example
  requests per page opening claude.ai with the request typed, or copied; the bubble opens by itself once per page and folds
  after 9 s; « Ne plus montrer ici » per page, a switch and the hidden pages in Paramètres; choices kept on the device;
  examples in `shared/assistant-tips/assistant-tips.ts`; a new MCP tool or module page may deserve an example).
- Shared marker catalogue (accepted 2026-12-09, no mockup, code delivered 2026-12-09, sourcing pass delivered 2026-12-12): ADR 0033 (health markers become
  common read-only entries shipped with the API (`Api/Health/Catalog/markers.json`), changed by PR; reference ranges and
  targets by sex and age band, the report's range kept on the value wins; optional personal target and frequency; a
  « recommended screening » decides what a never-measured marker shows as to do; each value keeps its report unit, converted
  by exact factors declared per marker (no other conversion); profiles get an optional sex and birth date; existing markers
  linked explicitly (page button or `link_marker_to_catalog`); profiles may still create their own markers).
- Notifications (accepted 2026-12-09, mockup validated, delivered 2026-12-09, closed 2026-12-12; to be tried in use and adjusted): ADR 0034 (mixed: the morning, noon and evening
  summaries of ADR 0024 stay, what has a time is sent alone; an optional time and « Me prévenir » (none, at the time, 15 min,
  1 h before) on todos and household routines; « Série en jeu » at 20:00 for challenges and sport routines not done; weekly goals
  in the evening summary; « À traiter » (Claude's pending proposals, Garmin not synced for 24 h, last month's bank statement
  missing from the 5th) at the top of the bell; a bell keeping 30 days of notifications, working without VAPID keys; an MCP
  tool `send_notification` (5 a day) for Claude's evening check of tomorrow, which reads Google Agenda itself; dated sport
  sessions came with ADR 0036, Google Agenda waits for the planner).
- Meal planner (step 4, accepted 2026-12-12, mockup validated 2026-12-13, delivered by lots): ADR 0035 (a « Semainier »
  domain whose V1 holds only meals, proposed by Claude over any number of days and accepted, edited or refused by the
  user meal by meal; a planned meal has a date, a moment (breakfast, lunch, dinner; at most one per date and moment), a
  start time and a duration (default the moment's time, 8:00 / 12:30 / 18:30, and 1 h; 6:00-21:00, 15-min steps; the
  time decides the moment; moving onto a taken moment swaps the meals), a place, the profiles
  present and elements — a dish or a weighed food (ADR 0049), free text, « À choisir » with a role, a « Déjà prêt »
  mark — or « Rien à prévoir »; no portions, Claude uses the profiles' portion coefficient in the conversation; planner
  rules are free text read and written by Claude, not checked by the app; Claude reads Google Agenda, the API never does;
  stock, shopping and batch stay in the conversation, preparations become todos the user agrees to; phone tab
  « Semainier » comes 2nd after Aujourd'hui and Alimentation moves into « Plus » (amends ADR 0023 and 0024), the
  computer page is a week calendar from 6:00 to 21:00 with drag to move or resize, the next meal shows on top of the home page,
  offline too, and opens its window there; nothing to tick, a planned meal counts as eaten unless noted « Pas pris »; Planning module owns slots, proposals and rules, Food owns the meal content;
  sport sessions and routines come in the next lot).
- Sport in the planner (step 4 bis, accepted 2026-12-13, mockup validated, delivered 2026-12-13 in four lots):
  ADR 0036 (planned sessions of the main profile in the Semainier, validated by the Garmin session that matches them,
  routines placed by Claude; lot 0, Sport only: a done session gets notes, photos, loads and results on library exercises
  with « last time », one « Suites de la séance » sheet; volume goals per sport growing by a % a week computed on read;
  free-text guidelines for Claude on the « Objectifs et consignes » page; lot 1, Planning API and Claude's tools: planned sessions
  done by a matching done session, a routine pass or by hand, meal overlap warnings, proposals of meals and sessions; lot 2, the
  Semainier page: session blocks by state beside the meals, the session window, creation by click or pull, goals and pink days;
  lot 3: sessions to validate in « À rattraper » of the home page (28 days back), today's sessions in « Bouger », « Me prévenir »
  through the tasks-at-their-time switch, « N séances à valider » in « À traiter », read by Reminders through `PlanningReadContract`).
- Semainier in Outlook (accepted and delivered 2026-12-14, mockup validated): ADR 0037 (a secret iCal address per household in
  Paramètres, copied, regenerated or disabled; Outlook subscribes read-only; accepted meals with their elements (names and shares only, ADR 0049),
  and planned sessions with ✓ / ✗ and routine exercises, 4 weeks back and all ahead; no alarm, no pending
  proposal, no « Rien à prévoir »; Outlook reads it at its own pace; kept for other calendars beside ADR 0038).
- Semainier written to Outlook.com (accepted and delivered 2026-12-15, mockup validated): ADR 0038 (the household connects one
  personal Outlook.com account in Paramètres by a Microsoft device code; the API creates its own « LifeOS » calendar there, keeps
  its Graph id (never matched by name) and writes the same events as the .ics feed through Microsoft Graph every minute, only what
  changed (fingerprint per event), as UTC text, free, no reminder; nothing read back; a deleted event or calendar is recreated;
  disconnecting leaves the calendar frozen; « À reconnecter » in Paramètres and « Outlook n'est plus mis à jour » in « À traiter »
  after 1 h; the refresh token is kept encrypted by Data Protection; the public client id `Outlook:ClientId` sits in
  `appsettings.json`, registered as in `docs/outlook-microsoft-app.md`; the user shares the calendar with the work account).
- Day statuses (accepted and delivered 2026-12-20, mockup validated): ADR 0039 (one status per household profile and day —
  `office`, `remote`, `travel`, `off` — with an optional note, table `planning.workdays`; the Semainier shows and edits the main
  profile's under each date, days away from the office tinted; Claude reads, sets and clears them (`get_workdays`, `set_workday`,
  `clear_workday`) and sees `workday` on planned meals and sessions; the app infers nothing and removes nothing, Claude proposes
  removing a « Vélo taf » on a remote day; no recurrence, nothing in Outlook, the .ics feed or the home page).
- CrossFit (accepted and delivered 2026-12-20 in two lots, mockups validated): ADR 0040 (movements as shared exercises with aliases, Rx
  loads and scaling; a glossary of terms; the WOD of a done session, with its movements, typed or read by Claude from a photo of the board).
- Library norm and video games (accepted 2026-12-21, mockup validated, code delivered by lots): ADR 0041 (every household library — books, films and series,
  board games, video games — follows one norm: state families, Claude's suggestions as an item in « Suggéré », ratings per profile,
  public source rules, library page and sheet, image volume, MCP tool names, tests; the existing modules are aligned one PR at a time
  after the video games) and ADR 0042 (video games: household library with platforms, modes, PEGI, play time, progress, a note per
  profile, IGDB data and rating, Claude's suggestions; menu « Loisirs »; new volume `lifeos_video_game_images`; delivered by lots — lot 1
  2026-12-21: library API and screens; lot 2: IGDB; lot 3: Claude's tools, all delivered 2026-12-21).
- Week review (accepted and delivered 2026-12-23, mockup validated): ADR 0048 (a « Bilan » tab in the Semainier: sport, sleep, meals
  and tasks of a week computed on read through the published contracts and compared with the week before; Claude's comment written by
  `set_week_review_comment` and the user's note, both private to the account, table `planning.week_reviews`; no budget until the bank
  is imported automatically).
- Usages per account (ADR 0044, accepted and delivered 2026-12-22, mockup validated): each account switches the eleven usages
  on or off (first connection screen, then Paramètres › Usages); a switched-off usage is hidden everywhere, including
  reminders, calendars and Claude's proposal tools, and deletes nothing. A new module is on by default and adds its usage
  (`Domain/Households/Usages`, `core/usages/usages.ts`).
- « Où j'en suis » (accepted 2026-12-22, mockup validated, delivered 2026-12-22 in two lots): ADR 0045 (sport steps rewarding regularity without injury,
  no points nor badges: time run without a stop (a stop = 14 days without running), distances against French figures, next long run at most
  10 % over the longest of 30 days, stops with an optional reason (the only stored data), VO2max by sex and age, hours per week and
  sport; sourced figures shipped in `Api/Sports/Catalog/standing.json`; weekly levels on daily challenges, proposed one by one
  after a won week, never reset, and a pause of the challenges that breaks nothing).
- Notes (step 12, accepted 2026-12-23, mockup validated, delivered 2026-12-23): ADR 0046 (Markdown pages private to
  the account, in a tree of any depth; « À trier », favourites, labels, archives; wiki links kept as `[[id|Titre]]`, backlinks; versioned
  autosave: a 409 never overwrites, the user keeps mine, theirs or both; « Noter » in the top bar of every page, offline too; the API reads the
  title of a link pasted alone (https, public addresses only); optional project; Claude's tools never delete for good; images and PDF
  of 20 MB at most in the volume `lifeos_note_files`, written `![name](files/id)` in the text).
- Prices of planned meals (accepted and delivered 2026-12-23, mockup validated): ADR 0047 (a meal element may carry the quantity eaten —
  g, ml, pièce, or the share of a dish; its price is computed on read at the food's reference price, else Claude's estimate with a note, else
  unknown; « Mon prix de référence » on the food page marks one product and store per food, else the latest price typed; shown per element, meal,
  day and week, « environ » as soon as something is estimated or missing; an envelope of Budget may show it, for information; no unit conversion).
- Dishes and weighed foods (accepted and delivered 2026-12-23, mockup validated): ADR 0049 (no portions anywhere: a meal lists foods in g, ml or pièce
  and dishes that keep their name; a dish has its own ingredients for the whole dish, copied from a recipe or made of foods, halved, doubled or
  changed without touching the recipe; several meals share one dish, each eating a share (¼, ½, ¾, all) and paying only that share; a recipe is a
  model « Pour un plat » without yield; the week, the home page and Outlook show names only).
- Tasks and events in the planner (accepted 2026-12-31, mockup validated, delivered by lots; lot 1, tasks, delivered 2026-12-31): ADR 0050 (todos and
  household routines with a time are blocks of the Semainier ticked in place, those without one in a strip at the top of the day; a todo is dragged,
  which changes its only date and time in Tasks, a routine is not; the grid widens until midnight only when a task asks for it; any two blocks of the main
  profile that overlap warn, nothing is moved; « Privé » writes only « Occupé » in Outlook and the .ics feed; Planning reads Tasks by `TaskReadContract` and
  copies nothing; next lots: events owned by Planning (one-off and all-day, then weekly repetition with exceptions and pauses), Claude's proposals and
  health appointments; personal appointments are kept in LifeOS, the work calendar stays outside).
- Bags « Prêt à partir » (accepted and delivered 2027-01-01, mockup validated): ADR 0051 (in Tasks, the household's reusable packing lists with an icon,
  a colour and optional items, ticked then reset, duplicated or archived; bank-card-size cards in a PDF built on demand and never stored, ten per A4 page, backs
  mirrored for long-edge duplex, blank cards; « À réimprimer » compares the content with the last one generated; PDFsharp kept on 6.2.x, MIT).
- Step 1 bis target: ADR 0011 (conversational assistant through an MCP endpoint in the
  API; Supabase removed, the API signs users in with Google and becomes the OAuth
  server; the assistant acts with the account's rights, writes libraries directly
  and only proposes planner changes; the API never calls an AI provider).
- Public data sources (decided 2026-11-30): the API may call a public data API (ratings, posters, later maybe Open Food
  Facts) when an ADR decides it; only AI providers are forbidden. ADR 0027: films and series get public ratings from TMDB
  then OMDb (IMDb, Rotten Tomatoes, Metacritic) at creation, a missing poster from TMDB, a fix by TMDB address, an hourly
  retry and a 30-day refresh; keys `PublicRatings__TmdbApiKey` / `PublicRatings__OmdbApiKey`, optional. ADR 0038: the API
  writes the household's Outlook.com calendar through Microsoft Graph with the account's delegated consent.
- What exists today: `docs/PROJECT.md` (kept current at every delivery). ADR 0006
  (foods/products/receipts) and ADR 0007 (recipes, household reviews) as amended by
  ADR 0010, and ADR 0008 (first week planner removed).
- `docs/semainier-retour-experience.md`: lessons from the first planner and the
  sport needs already expressed.
- Historical docs were deleted on 2026-11-11 and are no longer kept anywhere. If the docs
  and the code disagree, say so instead of guessing.

## Layout
- `src/frontend-angular` — Angular 22 SPA, also packaged for iPhone with Capacitor 7
  (`ios/`: a SwiftUI widget). See its `CLAUDE.md`.
- `src/backend` — ASP.NET Core (.NET 10) Clean Architecture: Domain / Application /
  Infrastructure / Api, plus `tests/`. See its `CLAUDE.md`.
- `src/garmin-sync` — Python service copying Garmin Connect into LifeOS through the import
  endpoints (ADR 0019); its own image `lifeos-garmin-sync`. Tests: `python -m unittest discover -s tests`.
- `docs/` — product docs (French) and `docs/architecture/decisions/` ADRs.
- `docker-compose.yaml` — production compose (VPS, images from GHCR). On the VPS the stack is a
  **Portainer Git stack** deploying this file from the repository (not editable in Portainer), and
  **watchtower** replaces a container as soon as its image changes on GHCR (no Coolify for now). A
  compose change (volume, variable, service) is applied only when the user runs « Pull and redeploy ».

## Domain invariants that are easy to break
- Every persisted business row is filtered by `household_id` at the application layer
  (no Postgres RLS). New queries/commands must resolve and filter by the caller's
  household; cross-household references must be rejected (composite FKs exist).
- Food classification (ADR 0012): a required family from a fixed list, optional roles
  (fixed, several), conservation, season months (none = not seasonal) and free household
  tags; season is computed on read for the current month; never part of "À compléter".
  A frozen food is a separate food, not stock.
- Food = generic culinary reference with manual, nullable nutrition (base "100 g",
  "100 ml" or "1 pièce", calories, proteins, carbs, fats, fibres, FODMAP, NOVA). Zero
  is a valid value; "À compléter" when any of the 8 fields is null. Product =
  commercial price reference linked to one food, always with its package contents.
  Recipes pick foods (quantities in g, ml or pièce), never a product/brand.
- Receipts: a receipt is only a stored photo with optional store and purchase date,
  `pending` or `processed`. Uploading creates no product and no price; nothing is read
  from the image (no OCR). Prices are entered by hand.
- Prices: a price is paid for one package, typed by hand, and freezes the package
  contents; it compares as a price per kg, L or piece. Mass, volume and pieces are
  never converted into each other (no invented density, piece weight or drained weight).
- No portions (ADR 0049): a recipe and a dish give quantities, nutrition and cost for the whole dish, a meal eats a share of it;
  unknown nutrition stays unknown and makes totals incomplete.
- Reviews: optional integer 0..10 and/or comment, per food or recipe and per household
  profile. 0 ≠ "non noté". Strong FKs, no polymorphic target.
- The week planner (ADR 0035) holds meals and, through its API and Claude's tools, the main profile's sport sessions (ADR 0036, shown
  on the Semainier page); the next meal and today's sessions show on the home page. Whether a planned session is done is computed on read from the
  Sport contract, never written into Sport except the session « Faite » creates. Tasks shown there stay in Tasks (ADR 0050). A planned
  dish has its own ingredients: editing a recipe never rewrites planned weeks, nor the reverse. A meal element points only to a dish or a
  food (a real household FK, never matched by name); a dish is copied from a library recipe, never a suggested or rejected one.
- Module boundaries (ADR 0009): a module never reads another module's tables or
  entities, only its published read contract; domain modules know neither each other
  nor Planning; cross-domain rules live in Planning as signals computed on read.
- The planner changes only through a direct user action or a user-accepted proposal.
  Planning is computed by an external agent; the API never calls an AI provider.
- Budget (ADR 0020) is private to its account like health; it is a synthesis module: it may read the
  published contracts of domain modules (the supplements' monthly cost from Health) and of Planning (the price of the planned meals, ADR 0047); no domain module reads it,
  only Reminders reads its own published contract (missing bank statements, ADR 0034).
  Imported operations are unique per account, bank account and FITID; only user rules (label contains)
  classify them, the API guesses nothing else.
- Health data is owned by a profile, not shared with the household, never sent to the agent,
  except sleep and recovery imported from Garmin (ADR 0019).
- Stored files always go to a named volume. A new file storage (images, documents, any upload)
  is added at once to `Infrastructure/Files/StorageVolumes.cs`, to the Dockerfile `mkdir`/`chown`,
  and to `docker-compose.yaml` (`<Section>__StoragePath`, the mount on the api service and a
  `name: lifeos_<...>` volume), and to the backup list below. Never a `VOLUME` in the Dockerfile:
  it hides a missing mount behind an anonymous volume, lost on recreate. The architecture tests
  check the three agree, and in a container the API refuses to start while a storage folder is
  not mounted (`Storage__AllowUnmountedPaths=true` bypasses it, for a one-off only).
- Out of scope, don't reintroduce: stock, shopping list, planning computed inside the
  API, an AI provider called by the API, an external data source without its ADR, name-based matching between
  LifeOS's own data (foods, products, recipes), Vue. The UI kit is
  Angular Material (ADR 0016); don't add another UI library.

## Verification
- Frontend (from `src/frontend-angular`): `npm run type-check`, `npm test`,
  `npm run lint`, `npm run build`, then `npm run e2e` on that build (CI runs all five).
- Backend (from `src/backend`): `dotnet build` and `dotnet test`. Integration tests
  need a running Docker daemon (Testcontainers PostgreSQL); if Docker is unavailable,
  say so instead of claiming the tests pass.
- iOS (`npm run cap:sync`, Xcode builds) needs macOS/Xcode; on
  Linux, report it as not run. Unsigned builds never prove an iPhone install.
- Local checks are not a production verification.

## Git and delivery
- Commit messages: Conventional Commits with a scope, in English,
  e.g. `feat(foods): add optional food images`, `fix(reviews): ...`.
- Work on a branch and open a PR to `main`; never push to `main` directly. Every merge
  to `main` publishes Docker images (`ghcr.io/bricegomis/lifeos-{api,web,garmin-sync}:latest`)
  that watchtower picks up (each build keeps its `build-<number>` tag too: `docs/exploitation.md`), and deploys GitHub Pages: it is a deploy. While the project is
  in test (user decision, 2026-11-28; losing data is acceptable), merge your own PR as soon as
  its CI is green, without asking and without waiting for a backup, migrations included. There
  is no integration environment for now (single user, little data); it will come back once the
  app holds critical data (`docs/01-roadmap.md`), and asking before merging with it.
- Roadmap step 1 may drop existing data (user decision, 2026-11-11): a destructive
  migration is allowed there, once the user confirms what is reset.
- Never run migrations against a shared/production database by hand, reset user data, or
  touch the VPS (a merged migration is applied by the API at startup). The user already backs the whole VPS up, service by
  service (2026-12-22): LifeOS has no backup of its own, don't add one. Once the app holds
  critical data, the user backs up PostgreSQL **and** the `lifeos_receipts`,
  `lifeos_food_images`, `lifeos_sport_images`, `lifeos_task_images`, `lifeos_book_images`, `lifeos_screen_images`, `lifeos_game_images`, `lifeos_video_game_images`, `lifeos_note_files`, `lifeos_health_files`, `lifeos_dataprotection_keys` and `lifeos_garmin_tokens` volumes, plus the
  `HEALTH_FILES_KEY` encryption key kept apart, then refreshes the containers themselves. A change that needs the compose
  (a new volume, variable or service) ships in two PRs: first one touching only `docker-compose.yaml`
  (harmless for the running image), merged, then the user runs « Pull and redeploy » in Portainer; only
  after the user confirms, the PR with the code. Merged together, watchtower may start the new image
  before the stack is redeployed (e.g. the API refusing to start without a mount).
- A delivery the user can see adds an entry at the top of `RELEASES` in
  `src/frontend-angular/src/app/core/release-notes/release-notes.ts` (next `id`, delivery day, one short French
  sentence per change, « tu »): the app shows it in the « Nouveautés » window after the update.
- When behaviour changes, update the directly affected docs (ADR status/extension,
  `docs/PROJECT.md`, `docs/02-core-model.md`, the relevant README). Replace stale
  text instead of stacking "superseded" notes; don't keep history in the docs.

## End of a session (user request, 2026-12-05)
- The user closes a session only when told to. Once everything asked is done — the PR merged with a
  green CI and, for code, the `main` image build finished (watchtower then deploys), nothing left
  waiting on you — the last message says so unmistakably:
  - it starts with the heading `# ✅ SESSION TERMINÉE — tu peux clôturer la session`;
  - it shows the banner `docs/assets/session-terminee.png` (send it with `SendUserFile`,
    `display: "render"`, when that tool exists; otherwise link it from the repository);
  - then, briefly in French: what was delivered (PR links), what was verified and what was not,
    and anything the user still has to do themselves (Portainer redeploy, a secret, a check on the iPhone).
- Once the PR is merged while the `main` image build is still running (user request, 2026-12-22), say so with the green
  frame `docs/assets/en-attente-de-deploiement.png` (`SendUserFile`, `display: "render"`, else linked from the
  repository) and the words « Code poussé sur main, en attente de déploiement », then wait for the build.
- Never show this heading or banner while something is pending (CI running, a PR not merged, a
  question or a Portainer redeploy awaiting the user): end instead with
  « ⏳ Pas encore fini : … » naming what is awaited.
