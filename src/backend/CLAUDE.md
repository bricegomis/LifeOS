# Backend notes

- .NET 10, solution `LifeOS.slnx`. Layers point inward:
  `LifeOS.Domain` (entities, invariants, parsing; no EF or I/O) →
  `LifeOS.Application` (use cases, ports) → `LifeOS.Infrastructure` (EF Core
  `LifeOSDbContext`, Npgsql, repositories, file storage) → `LifeOS.Api`
  (minimal API endpoints, DTOs, validation, auth, error handling).
- Modules (ADR 0009): `Households` (core: households, members, profiles), `Food`
  (foods, recipes, reviews, stores, products and prices, receipts), `Sports` (session
  templates, logged sessions, weekly goals, daily challenges; ADR 0013; exercises and
  daily routines and their passes; ADR 0014, ADR 0015), `Tasks` (todos with checklist, household routines, projects; ADR 0017), `Health` (supplements, symptoms, analyses, body measures, documents, appointments; ADR 0018), `Reading` (books, readings, quotes, series; ADR 0022), `Screen` (films and series; ADR 0025), `Games` (board games; ADR 0029), `VideoGames` (video games; ADR 0042), `Notes` (Markdown pages; ADR 0046), and the synthesis modules `Budget` (ADR 0020), `Reminders` (ADR 0024) and `Planning` (the meal planner, ADR 0035). Each has a folder in every project: `Domain/Food/Recipes` (entities and
  rules), `Infrastructure/Food/Recipes` (EF mapping), `Api/Food/Recipes` (endpoints and
  DTOs). Plain management endpoints use the DbContext directly on their own module's
  tables; actions with real rules, or called by another module, are use cases in
  Application, testable without HTTP or a database. A module never touches another
  module's tables or entities; the household core is the only shared reference.
- Usages (ADR 0044): an account stores the usages it switched **off** (`UserAccount.DisabledUsages`, `Domain/Households/Usages`;
  `AccountUsages`, `/api/households/usages`). Modules never read it: Reminders, the calendar feed (the household owner's),
  Budget and MCP (`Api/Assistant/AssistantUsages`) apply it at the edge. A new module adds its id, and its reminders,
  pending items and proposal tools to those places.
- Endpoints take a `HouseholdContext` parameter (`Api/Households`): it resolves the
  caller's household once (auto-provisioned on first sight). Filter every query and
  command on `household.HouseholdId` and reject cross-household IDs. Do not wrap
  domain calls in `try/catch`: the global handler turns `ArgumentException` into 400
  and PostgreSQL unique / foreign key violations into 409.
- `tests/LifeOS.Architecture.Tests` fails the build when a module references another
  module, when a module endpoint resolves the household by hand, or when
  Domain/Application reference EF or HTTP. Add a new module's name to its list when
  you create the folder.
- Routes (ADR 0031): `/api/{module}/{resource-plural-kebab}[/{id}[/{sub-resource or action}]]`, one prefix per
  module (`food`, `sport`, `tasks`, `health`, `reading`, `screen`, `games`, `video-games`, `notes`, `planning`, `budget`, `reminders`, `households`,
  `account`); nest only where the foreign key requires it; CRUD by the HTTP method, never a CRUD verb in the path,
  other actions after the id (`POST /{id}/archive`); an external service imports through `/api/{module}/import/{source}/…`,
  the only routes taking the import token. Exceptions (`/mcp`, `/.well-known/*`, `/connect/*`, `/api/version`) are
  listed in `RouteConventionTests`, which fails on any other route outside the pattern. New module checklist: its
  folder in every project and in `ModuleBoundaryTests`, its route prefix in `RouteConventionTests`, its schema.
- Files (receipt photos `/data/receipts`, food and recipe images `/data/foods`, exercise
  images `/data/sports`, todo images `/data/tasks`, book covers `/data/books`, film and series posters `/data/screen`, board game boxes `/data/games`, video game covers `/data/videogames`, note images and PDF `/data/notes`, health files `/data/health`, encrypted at rest with `HealthFiles:EncryptionKey`
  through `EncryptedFileStorage`) live on durable volumes, only served through authenticated,
  household-checked routes. The storage code is shared, outside the modules
  (`Infrastructure/Files`, `Api/Files`); each module declares its own storage class
  (`FoodImageStorage`, `ReceiptPhotoStorage`, `SportImageStorage`, `TaskImageStorage`, `BookImageStorage`,
  `ScreenImageStorage`, `GameImageStorage`, `VideoGameImageStorage`, `HealthFileStorage`).
  Every storage is listed in `Infrastructure/Files/StorageVolumes` (section, folder, named volume). A new
  one goes there, in the Dockerfile `mkdir`/`chown` and in `docker-compose.yaml` (environment, mount, `name:`
  volume; the compose part ships first in its own PR, redeployed before the code, see the root `CLAUDE.md`); `StorageVolumeTests` checks it, and the Dockerfile has no `VOLUME` (an unmounted
  folder would become an anonymous volume). In a container outside Development, the API refuses to start while
  a storage folder is not a mount point (`/proc/self/mountinfo`; `Storage:AllowUnmountedPaths` bypasses it).
  The ASP.NET Data Protection key ring (session and consent cookies) is one of them: `/data/dataprotection`,
  volume `lifeos_dataprotection_keys`, each key encrypted with AES-GCM under a key derived from `Auth:EncryptionKey`
  (`Api/Authentication/DataProtectionKeys`); in Development and Testing it stays in memory/default.
- A receipt is only a stored photo (ADR 0010): no OCR, no lines, no purchases.
- Food needs (ADR 0030, `Domain/Food/Needs`): a `NeedRule` belongs to a household profile (composite FK, cascade; subject
  unique per profile), level `avoid`, `limit` or `reintroduce`; a reintroduction has a current `Step` (text) and owns
  `NeedEntry`s (table `need_entries`): trials (day, optional `FoodItemId` with a composite FK to a food of the household,
  restrict, or a dish `What`, portion, verdict good/mild/bad, note) and step changes (from, to), written by `ChangeStep`. The
  step's trials (`TrialsOfCurrentStep`) are every trial until the first step change, then those from its day. A trial takes
  an active food only (an archived one stays when unchanged). `FoodNeedsNote` holds a profile's notes or, with no profile,
  the household's cooking habits; `KitchenEquipment` (name unique per household, `Has`, detail). Management code is
  `FoodNeedsLibrary` (`Api/Food/Needs`, endpoints `/api/food/needs/*`, tools in `FoodNeedsAssistantTools`; `get_food`
  returns the food's trials).
- Suggested recipes (ADR 0030): a `Recipe` has a `State` `library` (default, every recipe created by hand or
  `create_recipe`), `suggested` or `rejected`, with `SuggestionReason`, `SuggestedOn`, `SuggestedFor` (profile ids, `uuid[]`,
  unknown ids left out on read), `RejectReason` and `RejectedOn`. `Suggest` needs ingredients and a reason (active foods of
  the household only, checked by `RecipeLibrary.SuggestAsync`), `Accept` moves a suggested or rejected recipe to the library
  (the reason stays), `Reject` only a suggested one; only a library recipe is archived, a suggested or rejected one is deleted
  (`DeleteSuggestionAsync`). Reviews (`ReviewsEndpoints.TargetExists`), the read contract and the default list take library
  recipes only. Tools `suggest_recipe`, `accept_recipe_suggestion`, `reject_recipe_suggestion`, `search_recipes` with `state`.
- Sport (ADR 0013): every row carries a household profile (`SportProfiles` resolves the
  main one, the household's first profile, when none is given). Reports are computed on
  read by the published contract `Application/Sports/Contracts/SportReadContract`
  (week reports, challenge streaks with jokers, sport days); "today" is the Paris day
  (`SportClock`). Calories are typed, never computed.
- Garmin import (ADR 0019): a `SportSession` has `StartedAt`/`EndedAt` (Paris day in `Date`), effort 1-10 and a
  five-level `Feel` (the former 1-10 "ressenti" is gone), and a source `manual` or `garmin`. Garmin values are
  overwritten by `ApplyGarmin`; notes, template and a sport changed in LifeOS (`SportOverridden`) never are; a manual
  session of the same sport whose times overlap becomes the Garmin one (`MatchesGarmin`). Type mapping and the watch's
  scales live in `GarminActivityMapping`. `Vo2MaxMeasure` (Sport) and `DailyWellness` (Health, with Garmin's raw JSON)
  are imported by day. The external `src/garmin-sync` service writes through `/api/{sport,health,account}/import/garmin/*` with an
  `ImportToken` (household core, header `X-LifeOS-Import-Token`, policy `Import`; the token acts for the account that
  created it and opens no other endpoint). `GarminLink` (household core) holds the connection state the service
  reports and the user's requests (sync, reconnect, MFA code kept 15 minutes and handed over once). The API never
  calls Garmin.
- Session follow-up (ADR 0036, lot 0): a `SportSession` owns up to six `SportSessionPhoto`s (`sport_session_photos`, files in
  `SportImageStorage`, deleted with the session or when Garmin removes it), up to 30 `SportSessionLoad`s
  (`sport_session_loads`: always an `ExerciseId` the household sees, own or shared, load kg, sets, reps, note; `SetLoads`
  replaces them all) and one optional `SessionAftermath` (`sport_session_aftermaths`: zone codes of `ExerciseCatalog.Zones`,
  max intensity 1-10, days 1-14 counted from the day after, prevented training, note). `ApplyGarmin` never touches them, nor
  the notes. « Last time » for a load line is computed on read by `SportSessionLibrary.DetailAsync` (the profile's latest
  earlier session with that exercise, its heaviest line) with the gap. A volume `WeeklyGoal` may count one sport only
  (`CountsInVolume`) and grow by `GrowthPercent` (0-20) a week from the Monday `GrowthFrom`: `TargetFor(monday)` computes
  each week's target on read (`GoalProgress.Target`). `SportGuidelines` (`sports.guidelines`, one free text per profile,
  `UpdatedBy` user or assistant) are the « consignes » Claude reads and writes, never checked by the app
  (`/api/sport/guidelines`, `SportGuidelinesLibrary`). Tools: `set_sport_session_notes`, `set_sport_session_loads`,
  `set_sport_session_aftermath`, `clear_sport_session_aftermath`, `get_sport_session_photo`, `get_sport_guidelines`,
  `set_sport_guidelines`; `create_weekly_goal`/`change_weekly_goal` take the growth.
- « Où j'en suis » (ADR 0045): `RunningStanding` and `ActivityStanding` (Domain) compute everything on read from the sessions;
  `SportStandingLibrary` serves `/api/sport/standing` and the tools of `SportStandingAssistantTools`. Only the reason of a stop is stored
  (`RunningStopReason`, `sports.running_stop_reasons`, keyed by profile and last run day). The published figures and their sources
  are in `Api/Sports/Catalog/standing.json` (`StandingReferenceData`), changed by PR; no figure without a solid source.
  Weekly levels sit on `DailyChallenge` (`WeeklyLevels`, `WeeklyTargets` from a Monday on, daily target = a seventh rounded up);
  `ChallengeWeek` computes won weeks and the proposed level on read; `ChallengePause` (one open per profile) skips days in `ChallengeProgress`.
- WOD (ADR 0040, lot 2): a `SportSession` owns at most one `SessionWod` (`sport_session_wods`: name, format `fortime`, `amrap`, `emom`,
  `tabata`, `force` or `other`, time cap, a score whose fields depend on the format, note) and up to 20 ordered `WodMovement`s
  (`sport_session_wod_movements`: an `ExerciseId` the household sees, own or shared, reps as the board writes them, load, `Scaled`).
  `SetWod` replaces both, `ClearWod` removes them; Garmin never touches them. « Rx » is computed (movements, none scaled);
  `SportSessionLibrary.WodAsync` adds the profile's earlier WODs of the same name (case ignored) and the comparison with the latest,
  `Comparable` only for the same format and the same Rx (`SessionWod.Better`). Tools `set_sport_session_wod`, `clear_sport_session_wod`.
- Routines (ADR 0014, ADR 0015): a `Routine` owns dated versions (days of the week as bits,
  jokers, ordered lines with targets and an optional load, null = bodyweight); a change
  applies from today and past days are judged with the version they had. A routine is done
  in passes (`RoutineSession`, several per day, one unfinished at a time, with an optional comment); an
  `ExerciseCompletion` is one exercise done by a profile with its sets, value and load (no
  feeling: effort and discomfort were removed on 2026-11-27), ticked in a pass or done alone
  (`CreateAlone`, no routine nor pass). An `Exercise` (ADR 0028) also carries the physiotherapist's card set by
  `Describe` (`ExerciseDescription`): codes of `ExerciseCatalog` (36 muscles in 16 zones, kinds, contractions, levels,
  equipment) in `text[]` columns, primary and secondary muscles disjoint, variants among the exercises the household sees,
  https video link; and up to six owned `ExercisePhoto`s (table `exercise_photos`, ordered, the first is the thumbnail
  served by `/image`). An exercise is the household's own or **shared** (ADR 0028 as amended on 2026-12-05): `HouseholdId`
  null and `CatalogId` set, one row per entry of the catalogue shipped with the API (`Api/Sports/Catalog/exercises.json`,
  876 `CatalogExercise`s, free-exercise-db translated, and `photos/{id}_{n}.jpg`, read once by the singleton
  `ExerciseCatalogData`), kept in step at startup after the migrations by `ExerciseCatalogSync` (`Exercise.Shared`,
  `SyncFrom`: stable id `CatalogExercise.ExerciseIdOf`, never its measure; an entry gone is archived). A shared exercise's
  photo paths start with `catalog/` and are served from the shipped files. Shared exercises are read-only for households
  (`CheckEditable`); routine lines, completions, variants and proposal lines point to either kind through a plain FK, and the
  application checks `IsVisibleTo(household)` (no composite key can tie a row without household). `GET /api/sport/exercises`
  lists the household's own and the shared ones it uses (routines, history, proposals), `all=true` every shared one too.
  An `ExerciseProposal` (ADR 0028, Claude's proposal: a new routine or lines to add to a routine, each line an `ExerciseId`
  own or shared) changes nothing until `ExerciseProposalLibrary.AcceptAsync` creates or updates the routine in one
  transaction; accepted or refused, it is deleted. A routine is never stopped, only deleted: its passes go,
  its completions stay as the exercises' history (routine and pass set to null first). A pass is finished, never stored, when every line of that
  day has all its sets; a finished pass is not reopened. A day is done once one pass is
  finished. Days that are not planned are skipped by the streak.
- Tasks (ADR 0017): a `Todo` belongs to a household profile (`TaskProfiles`, main profile by
  default) and is `open`, `done` (with its day) or `abandoned`; an open todo is late after its
  due day until it is done, postponed (an update with a new due day) or abandoned, nothing slides
  by itself. Its checklist is an owned, ordered list; ticking every sub-task does not complete
  it. "Today" is the Paris day (`TaskClock`). Search (`TodoLibrary.SearchAsync`) runs in memory
  over the household's todos, ignoring case and accents. A household routine is a `TaskRoutine` (fixed dates or a delay,
  `Recurrence`) with `RoutinePass`es (done or skipped, each closing one due day); the next due day,
  lateness, streak and record are computed on read by `RoutineSchedule`, never stored; one open due
  day at a time, a pause never makes it late (`ResumedOn`). A `TaskProject` groups todos
  (`Todo.ProjectId`, composite FK in the household) and may sit under a parent project
  (`ParentId`, same composite FK; a tree of any depth, `MoveUnder` refuses cycles); its progress is
  computed on read over its whole sub-tree (done todos over todos not abandoned) and closing it never
  touches its todos or sub-projects; a todo only joins a project in
  progress. Management code is `TodoLibrary`, `TaskRoutineLibrary` and `TaskProjectLibrary`
  (registered in `Api/Tasks/TasksModule.cs`). The published read contract for the planner is
  `Application/Tasks/Contracts/TaskReadContract` (open todos, routine due days projected by
  `RoutineSchedule.DueDays`, done todos and passes per day and profile; `PlannerAsync`: the tasks of the Semainier by day, ADR 0050).
  `POST /api/tasks/todos/{id}/move` gives an open todo a day, a time (null: none) and a duration; `IsPrivate` on todos and routines.
- Bags « Prêt à partir » (ADR 0051, `Bag` with owned `BagItem`s, `BagLibrary`, `/api/tasks/bags`): ticks are reset, never closed; `CardState`
  compares a fingerprint of the printed content with the last one. `POST /api/tasks/bag-cards` builds the PDF in memory: `BagCardLayout`
  (Application) places the cards, backs mirrored, and `Infrastructure/Tasks/Cards/BagCardsPdf` draws them with PDFsharp, kept on 6.2.x (MIT; later
  versions are AGPL).
- Read contracts for the future planner (ADR 0009): `Application/Food/Contracts/FoodReadContract`
  (active recipes with ingredients, nutrition and min-max cost per serving, season of the Paris month; `NeedsAsync`: food
  needs per profile with the step's trial counts, profile notes, kitchen equipment and habits, ADR 0030)
  and `Application/Health/Contracts/HealthReadContract` (Garmin sleep and recovery only, per account;
  the rest of health stays out until the planner is scoped).
- Health (ADR 0018): private to an account, not only a household. Every row carries
  `HouseholdId`, `OwnerUserId` and `MemberProfileId` (`HealthOwners` resolves them from the
  caller) and every query filters on household **and** account, so another member of the same
  household sees nothing (tested). Files and images go to `HealthFileStorage` (AES-GCM, key
  from the configuration, never in the database); without the key, uploads are refused. A
  `Supplement` has a daily dose and unit, a package, purchase links and a `SupplementPeriod`
  (all year, or a cure repeated after a pause; a week is 7 days, a month 30); one
  `SupplementIntake` per day taken; monthly cost and streak are computed on read. Symptoms:
  `SymptomType` (the owner's list, seeded with defaults on first read), `SymptomEntry` (1-10)
  and `CalmDay` ("rien à signaler", dropped when a symptom is noted that day). A `Marker` is the profile's own (lab range, target, frequency 0 = once, panels, three
  texts written by hand or by the assistant) or the account's follow row of a **common** marker (ADR 0033, `CatalogKey`):
  the cards are `CatalogMarker`s of `Api/Health/Catalog/markers.json`, read once by the singleton `MarkerCatalogData`
  (startup fails when `MarkerCatalogRules.Problems` finds one), never copied to the database; the row (id
  `MarkerCatalogRules.FollowId(owner, key)`, the same before it exists) is created on the first value, setting or follow,
  holds the personal target, its reason and frequency, archived = not followed. Ranges and targets by sex and age band
  (`RangesFor`, most specific wins, age on the value's day) use the first profile's `Sex`/`BirthDate`; screening decides
  which never-measured entries are followed. An `Analysis` holds one value per marker with the report's `Unit`, `LabMin`,
  `LabMax`; `MarkerReading` converts with the entry's declared factors (or the HbA1c formula), the report range placing
  the value first. `LinkAsync` turns an own marker into a common one (values moved, variants relinked). Status, trend
  and next due day are computed on read. `MeasureType` (defaults on
  first read; an optional `Source` such as `garmin_resting_heart_rate` merges the owner's `DailyWellness` days on read,
  a hand-typed `Measurement` of the same day winning) and `Measurement`. A `HealthDocument` (type, title, day, doctor, notes) owns its
  encrypted files (20 at most; photos, PDF, text, Word/Excel/OpenDocument, ZIP — `HealthDocumentFile.Formats`, type from the extension, signature checked; the app creates a document with its files in one request, `POST /api/health/documents/with-files`); an analysis may point to it (set null on delete). An
  `Appointment` has a day, optional time, booking link (https; LifeOS never calls the site) and an
  optional report document. Genotype (ADR 0026): a `GeneticVariant` (rsID unique per account, gene, name, free group, watched
  allele A/C/G/T on the "+" strand, genotype and read time, three texts, `MarkerIds` linked by hand) and one `GenotypeSource` per
  account (a text file of a health document, cascade on the document); `GenotypeFile.Find` reads the asked rsIDs in the raw
  SelfDecode export (tab-separated, `#` comments) and interprets nothing; copies and `ApoE.From` (rs429358 + rs7412, null when
  ambiguous) are computed on read. Management code: `SupplementLibrary`, `SymptomLibrary`,
  `AnalysisLibrary`, `HealthDocumentLibrary`, `AppointmentLibrary`, `GenotypeLibrary` (registered in `Api/Health/HealthModule.cs`; genotype tools in `GenotypeAssistantTools`).
- Household libraries (ADR 0041) share `Domain/Common/SearchText` (every text search: accents, case and punctuation ignored),
  `Api/Households/HouseholdProfilesReader`, `ImageFileEndpoints.TryStoreFromSourceAsync` (a public source's picture) and
  `Files/ImageFileStorage`; `LibraryNormTests` checks each library's tools, volume, read contract and suggestion.
- Reading (ADR 0022): a `Book` belongs to a household profile (`HouseholdProfilesReader`, main profile by default), with free
  genres, an optional `BookSeries` (composite FK in the household) and tome (decimal), notes, owned `BookReading`s and
  `BookQuote`s. Its state is never stored: the last reading decides (`reading`, `read`, `stopped`), else `notwanted` (only a
  book never read), `suggested` (`SuggestedOn` and `SuggestionReason`, `suggest_book`, `/accept`; left out of `all` and of its
  series' tomes) or `toread`. One reading in progress per book (filtered unique index); a past reading may have no
  dates; a rating 0..10 and a review belong to a finished reading, a reason to a stopped one. Missing tomes (whole numbers
  1..TotalTomes without a book) are computed on read; deleting a series keeps its books. A series may have its own cover
  (`ImagePath`, same `BookImageStorage`, `/api/reading/series/{id}/image`, tools `set_book_series_cover_from_url` and
  `remove_book_series_cover`); without it, `BookSeriesDto.CoverBookId` names the first tome with a cover. Search runs in memory, ignoring case
  and accents. Management code: `BookLibrary`, `BookSeriesLibrary` (`Api/Reading`, endpoints `/api/reading/*`, tools in
  `ReadingAssistantTools`); read contract `Application/Reading/Contracts/ReadingReadContract` (pending suggestions, books in progress, readings
  ended per day and profile). The API calls no book database.
- Films and series (ADR 0025, module `Screen`): a `ScreenTitle` (kind `film` or `series`, fixed) belongs to the household (no
  profile; « à voir », « pas pour moi » and suggestions are the household's), with year, free genres, notes, a film's duration or a series' production status
  (`running`, `ended`, `cancelled`). A series owns `ScreenEpisode`s (season, number, optional title and air day; `AddSeason`
  numbers N episodes, `UpsertEpisodes` fills a season by number). Owned `ScreenViewing`s (`watching`, `watched`, `abandoned`; one
  in progress, filtered unique index) each own their `EpisodeTick`s (episode id, day; an id key, not a composite one, so EF
  inserts new ticks), `SeasonRating`s and `ScreenViewer`s (table `screen.viewers`: who saw it, each with a rating 0..10 and a
  review only when watched; composite FK to the profile, cascade; at least one, one only for a series). The state is never
  stored and is per profile (`StateFor`): the profile's last viewing decides (`uptodate` = in progress, every known episode
  ticked, production `running`), else `suggested` (`SuggestedOn`, `SuggestedFor` profiles), `notwanted` or `towatch`;
  `SeenBy`, `LastRatingOf`. `HouseholdProfilesReader.AllAsync` (`Api/Households`, shared by the libraries) gives `HouseholdProfiles` (main = first profile; the DTO's `State`,
  `LastRating`, `WatchCount` are the main profile's, `Profiles` lists each one with its name). A series is followed by the
  main profile. A film's quick « Vu » is `MarkSeen` (`POST /seen`, profiles who never saw it) and `UnmarkSeen` (`POST /unseen`,
  each leaves their last watched viewing, an empty viewing goes). Search state `kids` = films « à voir » for another profile. Ticking starts a viewing;
  a watched title is watched again with `StartViewing` (ticks from zero), an abandoned one is resumed with `Resume` (ticks kept);
  a film has no viewing in progress. `ScreenTitle` is split by subject (`.Episodes`, `.Viewings`, `.PublicRatings`). Management code: `ScreenLibrary` (`Api/Screen`, endpoints `/api/screen/titles/*`, tools in
  `ScreenAssistantTools`); read contract `Application/Screen/Contracts/ScreenReadContract` (series in progress with their next
  episode and its profile, films to watch with the profiles who have not seen them, viewings ended (one line per profile) and
  episodes seen per day and profile). Public ratings (ADR 0027): `ScreenTitle`
  keeps `TmdbId`, `ImdbId`, TMDB/IMDb ratings and votes, Rotten Tomatoes, Metacritic and `RatingsCheckedAt`
  (`ApplyTmdb`, `ApplyOmdb`, `MarkRatingsChecked`; a new title or year forgets the match, `MatchTmdb` fixes it by hand).
  The port `Application/Screen/IPublicRatingsSource` is `Infrastructure/Screen/PublicRatingsClient` (TMDB in French, then
  OMDb by IMDb id; a failing site never stops the other; keys `PublicRatings:TmdbApiKey`/`OmdbApiKey`, none = disabled).
  `ScreenLibrary` looks up at creation and on a title/year change (never failing the action), stores TMDB's poster when
  there is none, keeps TMDB's French synopsis as `Summary` (`ApplyTmdbSummary`, `SummaryFromTmdb`; a summary written with
  `SetSummary` is never replaced, a lost match clears TMDB's; `ScreenTitleRequest.Summary` null = unchanged), and `POST /api/screen/titles/{id}/ratings` (tool `refresh_screen_title_ratings`) asks again with an optional
  TMDB id, `RefreshRatingsBatchAsync` (tool `refresh_screen_titles_batch`) up to 50 titles with one result line each; `PublicRatingsRefresher` (hosted, hourly) retries titles not checked and refreshes those older than 30 days.
- Board games (ADR 0029, module `Games`): a `BoardGame` belongs to the household (no profile), with players, duration (min
  and max minutes), minimum age, year, authors, publisher, free categories (`text[]`), a description (what the game is, apart from the notes), notes and an optional `BaseGameId`
  (an extension, composite FK in the household; an extension has no extension, checked by `GameLibrary`; deleting a base game
  deletes its extensions first). Its state is stored and chosen directly: `suggested` (`SuggestedOn`, reason kept once
  accepted), `home`, `wanted` (`VeryWanted`), `gone` (day and reason) or `notwanted` (reason); only a game at home goes
  `gone`, a game at home goes neither `wanted` nor `notwanted`. Owned `GameRating`s (table `games.ratings`): one current
  rating 0..10 and comment per household profile (composite FK to the profile, cascade), not on a suggestion; the mean and
  « aimé de tous » (every profile ≥ 7) are computed on read. BoardGameGeek (ADR 0029): `BggId`, rating, votes, rank and
  `BggCheckedAt`; the port `Application/Games/IBoardGameGeekSource` is `Infrastructure/Games/BoardGameGeekClient` (XML API 2,
  search by name among base games or expansions, exact name else first result, then `thing?stats=1`; bearer token
  `PublicRatings:BggApiToken`, none = disabled; 202 and 429 are failures). `ApplyBgg` fills only empty fields; a new name
  forgets the match, `MatchBgg` fixes it by hand. `GameLibrary` looks up at creation and on a rename (never failing the action),
  stores BGG's box when there is none, and `POST /api/games/board-games/{id}/bgg` (tool `refresh_board_game_bgg`) asks again with an
  optional BGG page or number; `BggRefresher` (hosted, hourly, 30 games) retries games not checked and refreshes those older
  than 30 days. Search (`GameLibrary.SearchAsync`) runs in memory: a state tab lists base games and the extensions whose state
  differs from their base game's. Endpoints `/api/games/*`, tools in `GamesAssistantTools` (no deletion); read contract
  `Application/Games/Contracts/GamesReadContract` (games at home with players, duration, age and ratings).
- Notes (ADR 0046, module `Notes`, schema `notes`): a `NotePage` belongs to an account (`OwnerUserId`) in its household; every query
  filters both. `NoteLibrary` (`Api/Notes`, `/api/notes/pages`) serves the app and the tools. The text keeps links as `[[id|Titre]]`
  (`Domain/Notes/WikiLinks`): `[[Titre]]` gets the id of the only page of that exact title, `notes.links` is computed again at each save, a
  new title is copied in the citing pages without a new version. `Version` is the concurrency token: a save on an old one is a 409.
  A client may choose the id of a new page: sent twice, it is created once. `LinkTitleWorker` reads the title of a link noted alone through
  `ILinkTitleSource` (off in tests, `Notes:LinkTitles`). Outgoing calls to an address the user typed go through `PublicNetwork`
  (public addresses only, checked at each connection). `NoteFiles` stores the images and PDF of a page (`notes.files`,
  `NoteFileStorage`, content checked by its signature), shown in the text by `files/{id}`; a deleted page takes its files, except one another
  page shows. `NoteAssistantTools` has no permanent deletion.
- Video games (ADR 0042, module `VideoGames`): a `VideoGame` belongs to the household (no profile), with fixed lists of platforms and
  modes (`text[]` codes), PEGI 3/7/12/16/18, free genres (10 at most), a description and notes. Its state is stored: `suggested`
  (`SuggestedOn`, reason kept once accepted), `wanted` (`VeryWanted`), `toplay`, `playing`, `done`, `dropped` (reason), `notwanted` (reason);
  `Start` (from toplay, dropped, done; a replayed `done` game restarts at 0 %), `Finish` (progress 100, today added to `FinishedOn`), `Drop`
  (playing only), `UpdateProgress` (hours, progress, last played day, owned states only). Owned `VideoGameRating`s (table `videogames.ratings`):
  one rating 0..10 and comment per household profile, not on a suggestion; mean and « aimé de tous » computed on read. Management code
  `VideoGameLibrary` (`Api/VideoGames`, endpoints `/api/video-games/games` and `/api/video-games/genres`); covers in `VideoGameImageStorage`
  (`/data/videogames`); read contract `Application/VideoGames/Contracts/VideoGamesReadContract` (suggestion count, games to play).
  IGDB (ADR 0042): `IgdbId`, `IgdbUrl`, `IgdbRating` (players, /100), `IgdbVotes`, `IgdbCriticRating` and `IgdbCheckedAt`; the port
  `Application/VideoGames/IIgdbSource` is `Infrastructure/VideoGames/IgdbClient` (Twitch client-credentials token kept in memory,
  `POST api.igdb.com/v4/games`: search by title, exact name else first result, or `where id`/`where slug` for a fix; keys
  `PublicRatings:IgdbClientId`/`IgdbClientSecret`, none = disabled). `ApplyIgdb` fills only empty fields (never the PEGI); a new title
  forgets the match, `MatchIgdb` fixes it by hand. `VideoGameLibrary` looks up at creation and on a rename (never failing the action),
  stores IGDB's cover when there is none, and `POST /api/video-games/games/{id}/igdb` asks again with an optional IGDB page (its slug) or
  number; `IgdbRefresher` (hosted, hourly, 30 games) retries games not checked and refreshes those older than 30 days.
  Tools in `VideoGamesAssistantTools` (`search_video_games`, `get_video_game`, `list_video_game_genres`, `create_video_game`,
  `update_video_game`, `set_video_game_state`, `rate_video_game`, `set_video_game_image_from_url`, `refresh_video_game_igdb`,
  `suggest_video_game`, `accept_video_game_suggestion`; no deletion).
- Budget (ADR 0020): a synthesis module, private to an account like Health (rows carry `HouseholdId`, `OwnerUserId`,
  `MemberProfileId`; every query filters on household and account). It reads domain modules only through their published
  contracts (`HealthReadContract.SupplementsMonthlyCostAsync`); the architecture test allows `Application/<Module>/Contracts`
  and nothing else, and forbids domain modules from reading Budget. A `BudgetLine` is fixed, envelope, extra, off or income,
  with dated `BudgetAmount`s (per month, year or every N months; a change applies from a month on) or the supplements' cost.
  A `BudgetOperation` comes from an OFX statement (`OfxStatement`: OFX 2 XML or OFX 1 SGML; unique per owner, account and
  FITID; the purchase day is read from "CARTE dd/mm/yy" labels) or is typed by hand; it may be spread over 1 to 36 months.
  `BudgetRule`s (label contains, ignoring case and accents; direction; first in order wins) classify imports and the
  unclassified operations when a rule is saved. `Validated` is the user's own check of a classified operation (`PUT
  /operations/{id}/validation`, filter `tovalidate`): set by a classification by hand, cleared when a rule or the assistant changes
  the line or spread; it changes no computation and has no assistant tool. Months, trend and line history are computed on read by
  `Application/Budget/BudgetReports`; management code is `BudgetLibrary` (`Api/Budget`), shared with `BudgetAssistantTools`.
- Reminders (ADR 0024): a synthesis module like Budget, private to an account. `ReminderSettings` (times of matin, midi,
  soir chosen by the user, null = no reminder; four switches; the last day each moment was sent) and `PushDevice` (Web Push
  endpoint and keys, unique endpoint). `Api/Reminders`: endpoints `/api/reminders/*`, `ReminderLibrary` reads what is left
  today through `TaskReadContract`, `SportReadContract` (main profile) and `HealthReadContract.TodayAsync`, the text is
  `Application/Reminders/ReminderComposer`; `ReminderSender` (hosted service, every minute, 45 min window) sends with
  `Lib.Net.Http.WebPush` and VAPID keys `WebPush:PublicKey`/`PrivateKey`/`Subject`; without keys, devices cannot subscribe
  and nothing is pushed. Devices answered 404/410 are deleted. ADR 0034: every notification is a `SentNotification` (table
  `reminders.notifications`, kind, unique key per account, title, body, hash-route url, read time), kept 30 days for the bell
  (`/api/reminders/notifications`, `/{id}/read`, `/read`, `DELETE /{id}` then `/{id}/restore`: a deleted row only gets `DeletedAt`, its key still blocks a resend) whether or not a device got it; `ReminderLibrary.NotifyAsync` keeps
  then pushes, once per key. `Todo.DueAt` and `TaskRoutine.At` with `RemindMinutesBefore` (0, 15, 60, `TaskTime`) feed
  `Application/Reminders/TimedTaskReminders` through `TaskReadContract`; the sender runs without VAPID keys too, unless
  `Reminders:Sender=false` (the integration tests call `RunOnceAsync` by hand). An account with a device but settings never saved gets default settings created by the sender. « Routines à avancer » (`RoutineNudgesAt`, times chosen per account, empty = off; key `routines:{day}:{HHmm}`) is `Application/Reminders/RoutineNudges` over the main profile's routines behind. « Série en jeu » (`StreakAt`, 20:00 by default, null = off; key
  `streak:{day}`) and the evening summary's weekly goals are `Application/Reminders/SportReminders` over `SportReadContract`
  (main profile); « À traiter » is `Application/Reminders/PendingItems`, computed on read (bell `Pending`, morning line counted
  by the switches `PendingProposals`/`PendingGarmin`/`PendingBank`) from the proposal counts of the Food, Sport, Screen and Games
  contracts, `GarminLink.LastSuccessAt`, `Application/Budget/Contracts/BudgetReadContract` (missing statements, read by
  Reminders only) and `Application/Planning/Contracts/PlanningReadContract` (ADR 0036: planned sessions left « à valider » over
  the last 28 days, item `sessions` in the `garmin` group; today's sessions to do with « Me prévenir » join the tasks at their
  time as kind `session`, opening `#/planning`; its port `IPlanningReadData` is `Api/Planning/PlanningReadData` over
  `SessionPlanLibrary`; `ModuleBoundaryTests` lets a synthesis module read another one's `Contracts` and nothing else). Claude's
  messages: tool `send_notification` (`ReminderAssistantTools`, `ReminderLibrary.ClaudeMessageAsync`, kind `claude`, at most
  `SentNotification.MaxClaudeMessagesPerDay` = 5 a Paris day, refused when the `ClaudeMessages` switch is off).
- Meal planner (ADR 0035, module `Planning`, a synthesis module in `ModuleBoundaryTests`): a `PlannedMeal` (table
  `planning.meals`) has a day, a `Start` (`time`, 15-min steps) and a duration (6:00-21:00, at least 15 min; `MealMoments`:
  the time decides the `Moment`, before 10:30 breakfast, until 16:00 lunch, then dinner; defaults 8:00, 12:30, 18:30 and 1 h),
  a place (`home`, `work`, `away`), `ProfileIds` (`uuid[]`, unknown ids left out on read, none = main profile), a note, and
  either `Nothing` (« Rien à prévoir », with a note) or a `ContentId`, and `Skipped` (« Pas pris »: a planned meal counts as eaten unless noted
  otherwise; `MarkSkipped`: a meal of the plan, not of a day to come; moving it to another day forgets it; `POST /api/planning/meals/{id}/skipped`). A meal Claude proposes is a row of the same table with
  a `ProposalId` (`MealProposal`: explanation) and a `Decision` `pending`, `accepted`, `refused` (reason) or `expired` (a
  newer proposal took its moment); a pending meal whose day passed reads as expired, never stored. The plan is the rows
  without decision or accepted: at most one per day and moment, a deferrable exclusion constraint `ex_planned_meal_moment`
  (added by the `MealPlanner` migration in SQL, unknown to the EF model) so a move onto a taken moment swaps the two meals
  in one save (the other takes the moved one's former day, time and duration). Accepting a meal removes the plan's meal of
  its moment with its content; refusing keeps it. `PlannerRules` (`planning.planner_rules`, one free text per household).
  The content is Food's: `MealContent` (`food.meal_contents`) owns ordered `MealElement`s (`food.meal_elements`; kind
  `dish`, `food`, `text`, `choose`; optional food role, required for `choose`; « Déjà prêt » with a note; composite FKs to
  a dish or a food of the household, restrict). A `MealDish` (ADR 0049, `food.meal_dishes`) has a name, an optional recipe it was
  copied from and its own ingredients for the whole dish (`jsonb`, 40 at most); several contents may hold it, each with its `Share`
  (null = not said); changing it changes it for all, never the recipe; `CleanDishesAsync` deletes the dishes no content holds, after
  the save, and `PlannedMealDto.DishUses` names the other meals of the plan or waiting that eat it. In one proposal, `dishRef` (`MealDishRefs`)
  makes several meals share a new dish. Recipes have no yield. Planning writes
  and reads it only through `Application/Food/Contracts/MealContentContract`, which stages its changes in the shared
  DbContext for Planning's single save; a food already in the content and an ingredient already in the dish stay,
  a new one is an active library food, a new dish copies an active library recipe. Management code `MealPlanLibrary` (`Api/Planning`, endpoints
  `/api/planning/{meals,proposals,rules}`, tools in `PlanningAssistantTools`: `get_planned_meals`, `get_planner_rules`,
  `set_planner_rules`, `propose_meals`, `list_meal_proposals`, `accept_proposed_meals`, `refuse_proposed_meals`,
  `update_planned_meal`).
  Prices (ADR 0047): an element has an optional `Quantity`/`Unit` (a food only; a dish is priced on its ingredients × `Share`) and Claude's `EstimatedCost`/`EstimateNote`;
  `MealContentContract.ReadPricedAsync` computes each `MealElementCostDto` on read with `MealCostCalculator` and `ReferencePrice` (Domain/Food/Costs;
  the usual product, `Product.ReferenceStoreId`, `PUT`/`DELETE /api/food/products/{id}/usual`, tool `set_usual_product`, else the latest price on the
  same dimension); nothing computed is stored. `POST /api/planning/meal-prices` prices a meal being edited without saving. Budget reads
  `PlanningReadContract.WeeklyMealsCostAsync` for the envelopes with `ShowsMeals`.
- Planned sport sessions (ADR 0036): a `PlannedSession` (table `planning.sessions`) belongs to the main profile, with a day,
  a start and a duration (the meals' bounds), a sport code, a template or a routine (plain ids, names copied, values never
  followed), a distance, a note, `RemindMinutesBefore` (0, 15, 60), the meals' proposal fields (`MealProposal` holds meals and
  sessions; a newer proposal expires the waiting sessions of its days) and a hand-made `Outcome` (`done` with the
  `DoneSessionId` created by « Faite », or `notdone` with a reason). Done is computed on read by `SessionPlanLibrary`
  (`Api/Planning`): `SessionMatching` (`Domain/Planning`) pairs the profile's done sessions (Garmin or typed) with the planned
  ones of their day by family (walking validates nothing, cycling only cycling, every other sport any big session), the closest
  start first then the same sport; a routine session is done by a finished pass of that day. The meal overlap is a warning on
  both DTOs. Sport is read and written only through `Application/Sports/Contracts/SportPlannerContract` (sports, templates,
  routine names, done sessions, finished passes, `LogDoneAsync` staged in the shared unit of work) and `SportReadContract`
  (week goals, for `PlannedGoals`: done / planned / proposed). Endpoints `/api/planning/sessions` and
  `/api/planning/sport-weeks/{day}`; tools `get_planned_sessions`, `get_sport_planner_week`, `propose_sport_sessions`,
  `plan_sport_session`, `update_planned_session`, `delete_planned_session`, `mark_planned_session_done`,
  `mark_planned_session_not_done`, `reset_planned_session`; `accept_proposed_meals`/`refuse_proposed_meals` take `sessionIds`.
- Calendar feed (ADR 0037): one `CalendarFeed` per household (`planning.calendar_feeds`, a random 43-character token kept as
  is, unique, and `LastReadAt` noted at most every 5 minutes). `CalendarFeedLibrary` (`Api/Planning`) serves
  `GET /api/planning/calendar-feeds/{token}` (`.ics` accepted), the only anonymous household route (listed in
  `EndpointAuthorizationTests`): the plan's accepted meals (not « Rien à prévoir ») with the names and shares of their content (`MealContentContract.ShownName`, `ShareLabel`), and the planned sessions with the state `SessionPlanLibrary` computes
  and the routine lines of `SportReadContract`, 28 days back to 366 ahead, written by `Application/Planning/CalendarFeedWriter`
  (UTC times, escaping, folding, no alarm). Links open `{first https web redirect URI}#/planning?date=`. `POST` creates or
  regenerates, `DELETE /{id}` disables.
- Tasks in the Semainier (ADR 0050): `PlannedTaskLibrary` (`Api/Planning`) serves `GET /api/planning/tasks?from&to` from
  `TaskReadContract.PlannerAsync`, storing nothing; ticking and moving go through the Tasks routes. The calendar feed and the Outlook sync
  hold the timed ones (30 minutes without a duration, routines 8 weeks ahead, « Occupé » alone when private).
- Day statuses (ADR 0039): a `Workday` (`planning.workdays`) is one status per household profile (composite FK, cascade) and
  day — `office`, `remote`, `travel`, `off` (check constraint) — with a note (200), unique per profile and day. `WorkdayLibrary`
  (`Api/Planning`) lists (62 days at most), upserts (main profile by default) and deletes; endpoints `/api/planning/workdays`
  (`GET`, `PUT` on the collection, `DELETE /{id}`); tools `get_workdays`, `set_workday`, `clear_workday`. `PlannedMealDto.Workday`
  (main profile) and `PlannedSessionDto.Workday` (the session's profile) come from `WorkdayLibrary.StatusesAsync`. Nothing is
  inferred: no conflict warning, no session removed; Claude proposes.
- Outlook sync (ADR 0038): one `OutlookConnection` per household (`planning.outlook_connections`: account, refresh token
  protected by Data Protection `LifeOS.Planning.Outlook.RefreshToken.v1`, calendar Graph id and name, last check and send,
  failing since, error, « à reconnecter », the pending device code) and one `OutlookEvent` per written event
  (`planning.outlook_events`: the feed UID as key, Graph event id, start, SHA-256 fingerprint of `OutlookEventContent`).
  `IOutlookCalendar` (Application) is the port, `OutlookGraphClient` (Infrastructure, `HttpClient`, options `Outlook`:
  `ClientId` public, empty = not configured) speaks to `login.microsoftonline.com/consumers` (device code, refresh token
  rotated at each use) and Graph. `OutlookSyncLibrary` (`Api/Planning`) serves `/api/planning/outlook-connection`
  (`GET`, `DELETE`; `/sign-in` `POST`/`DELETE`; `/sign-in/poll` `POST`) and reconciles the events of
  `CalendarFeedLibrary.EventsAsync` with the stored ones: create, update (404 → create), delete, forget those older than the
  window (left in Outlook), recreate a lost calendar (« LifeOS (2) »… on a name conflict). `OutlookSyncWorker` runs it every
  minute and at once after a sign-in (`OutlookSyncSignal`); access tokens stay in `OutlookTokenCache`; `Outlook:Sync=false`
  turns the worker off (tests). A refused token marks « à reconnecter »; `PlanningReadContract.OutlookFailingSinceAsync`
  feeds the « outlook » pending item of Reminders after 1 h.

## Migrations
- In `src/LifeOS.Infrastructure/Persistence/Migrations`, applied at API startup unless
  `SkipDatabaseMigration=true`. Each module owns a PostgreSQL schema (`households`,
  `food`, `sports`, `tasks`, `health`, `reading`, `screen`, `games`, `videogames`, `planning`, `budget`, `reminders`; OpenIddict uses `auth`); `public` only holds `__EFMigrationsHistory`.
- `FoodModuleReset` (roadmap step 1, ADR 0010) replaced the whole previous history:
  it drops every table of `public` with its data. Never edit it; add a new migration:
  `dotnet ef migrations add <Name> --project src/LifeOS.Infrastructure --startup-project src/LifeOS.Api --output-dir Persistence/Migrations`
- `AccountsAndOAuth` (ADR 0011) truncates every household and its data, once, when
  accounts move from Supabase to LifeOS.
- From now on migrations are additive and preserve IDs, prices and snapshots; rollback
  is by restoring a backup, not a destructive down-migration.

## Tests
- `dotnet test` from `src/backend`. `tests/LifeOS.Domain.Tests` are pure unit tests;
  `tests/LifeOS.Application.Tests` test use cases with in-memory fakes of their data ports.
  `tests/LifeOS.Api.IntegrationTests` use `WebApplicationFactory` + Testcontainers
  PostgreSQL (Docker required) with `ASPNETCORE_ENVIRONMENT=Testing` and
  `TestAuthHandler`: simulate users with `client.AsUser(guid)` (`X-Test-Sub` header).
- New household-scoped data needs an isolation test (see
  `HouseholdIsolationTests.cs`); removed features stay covered by
  `RemovedFeaturesTests.cs`.
- Filter example:
  `dotnet test tests/LifeOS.Api.IntegrationTests --filter 'FullyQualifiedName~ReceiptPhotoTests'`
- Local run: `dotnet run --project src/LifeOS.Api` (http://localhost:5292,
  Scalar at `/scalar/v1` in Development); needs a Postgres connection string
  (`ConnectionStrings__Postgres` or `DATABASE_URL`); signing in also needs the `Auth__Google__*`
  settings (docs/google-oauth.md).
- Auth (ADR 0011): the API is its own OAuth server (OpenIddict, `Api/Authentication`),
  Google sign-in, accounts in `households.users`, OAuth tables in schema `auth`. Clients
  are registered at startup in `OAuthClients` (`lifeos-web`) or just in time from a
  trusted Claude metadata document (`ClientMetadataDocuments`); never dynamic registration.
- Every response carries `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` and `Referrer-Policy: no-referrer`
  (`Api/Http/SecurityHeaders`, checked by `VersionTests`); the web image's nginx sends the same (`nginx-security-headers.conf`).
- The JSON of `/api` is compressed (`Api/Http/ApiCompression`), over HTTPS too since `/api` only takes a bearer token; never extend it to
  pages signed in by cookie.
- An entity that owns several lists, or lists within lists (a series: episodes, viewings, ticks), is read with `AsSplitQuery()`
  (`ScreenLibrary.Titles`): in a single query EF joins them and the rows multiply each other.
- MCP (`/mcp`, `Api/Assistant`): stateless HTTP transport, policy `Assistant` (tokens
  issued for the `/mcp` resource). Tools are `[McpServerToolType]` classes in their
  module's Api folder (e.g. `Food/Foods/FoodAssistantTools.cs`), resolve the
  household with `AssistantRequest.HouseholdAsync` and call the same code as the
  endpoints: Application use cases, or the module's management class shared with the
  endpoints (`FoodLibrary`, `RecipeLibrary`, `StoreLibrary`, `ProductLibrary`,
  `ReviewLibrary`, registered in `Api/Food/FoodModule.cs`; the Sport libraries in
  `Api/Sports/SportsModule.cs`; the Tasks libraries in `Api/Tasks/TasksModule.cs`, tools in
  `Api/Tasks/TaskAssistantTools.cs`, household routines named `*_task_routine` apart from the sport routines; the Health libraries in
  `Api/Health/HealthModule.cs`, tools in `Api/Health/HealthAssistantTools.cs`, the caller's own health only, PDF files
  returned as an embedded blob resource). Never query the DbContext in
  a tool when an endpoint already does the same thing. `ArgumentException` and unique/FK
  violations reach the assistant as readable errors (call-tool filter in
  `AssistantSetup`); not found is `AssistantRequest.NotFound`. Images by URL go through
  `IRemoteImageSource` (https, public addresses only, 10 MB, 20 s).
  Tool descriptions are French documentation, not prompts. Answers stay small so Claude can chain many calls: list tools
  answer light rows by page (`AssistantPage`: `limit`, `offset`, `total`, `nextOffset`; `detail = full` for the full rows,
  fewer per page) and `get_*` reads one item; the films and series write tools answer `ScreenTitleBriefDto` with `changed`
  (the sheet's fields that differ before and after), the full sheet with `detail = full`. The MCP serializer omits null
  properties. `update_screen_title` is a patch (omitted = unchanged, `clear` empties named fields), unlike `PUT` from the app.
