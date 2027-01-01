# Angular frontend notes

- Angular 22 standalone components, signals (`input()`, `output()`, `signal`,
  `inject()`), new control flow (`@if`, `@for`). Templates are mostly inline.
- Structure: `src/app/core` (the « Nouveautés » list `release-notes/release-notes.ts`, its window in `shared/release-notes`; api client, auth, native/Capacitor bridge, `offline/`: ADR 0024, the home page's reads kept on the
  device and returned without network by `LifeosApiService.get`, the queue of home ticks made offline, replayed when the
  network comes back; the Angular service worker `ngsw-config.json`, off in the Capacitor app, `config.js` read network first), `shared`
  (dialog, household reviews, build version, picture reduction before upload, and
  `shared/ui`: Material building blocks of ADR 0016 — icon registry, list page,
  editor window frame and `openEditor`, breakpoints, loading placeholder `app-skeleton`, the one row of what gets ticked `app-check-row` and the challenge set window `app-set-dialog`, ADR 0023, the full-size picture `image-zoom.ts`: each image component has a `zoomable` input, on for the detail pages), `shell` (computer: Material side menu with one
  foldable group per domain, only the current page's group open; phone, ADR 0023: bottom tab bar `phoneTabs()`, « Plus » bottom sheet
  `more-sheet.component.ts`, page chips `phoneChips`, top bar with the page title and a back arrow on detail pages; computer side panel = named outlet
  `panel` routed in `app.routes.ts` (`todo/:id`, `routine/:id`, `supplement/:id`, opened by `app-check-row`'s `panel` input, lists
  reload through `shared/ui/panel-events.ts`); Ctrl K palette `command-palette.component.ts` with rules in `palette.ts`; the assistant tips' sparkle (floating on the computer, in the top bar on the phone) `assistant-tip.component.ts`,
  ADR 0032, on the menu page given by `assistantTipPage()`, its pages, examples and device choices in `shared/assistant-tips/`, its
  switch and hidden pages in the settings), `login`, and one folder per module: `food` (recipes, foods, products and prices,
  stores, tickets, and the needs page `/needs`, ADR 0030: `food/needs` with a tab per profile and « Cuisine du foyer », the
  trial, step, rule, equipment and text windows, the food page's trials `food/needs/food-trials.component.ts`; rules in
  `food/needs/needs-rules.ts`; the recipes page's tabs Recettes, « Suggérées » with a count badge and « Écartées », `?tab=`,
  the suggestion banner of the recipe page, the reject window `food/recipes/reject-recipe-dialog.component.ts`, rules in
  `food/recipes/recipe-suggestions.ts`), `sports` (today, history, progress, one page per element —
  routines, exercises, challenges, goals, templates — with their windows, and the
  routine page `sports/routine/:id` with its passes and its guided run `sports/routine/:id/run`, the chrono of an exercise done alone `sports/exercise/:id/run`; the exercises page by muscle (tabs Exercices, one list of the household's own and the shared exercises with « Les miens », and Propositions, `sports/exercise-proposals.component.ts`) and one page per exercise `sports/exercise/:id`, read-only for a shared one
  (ADR 0028; the routine page links each exercise to it, the routine window searches every exercise), the silhouette `sports/muscle-map.component.ts` (paths of body-muscles, Apache 2.0, in `sports/exercise-muscle-paths.ts`);
  rules in `sports/routine-format.ts`, `sports/routine-run.ts` and `sports/exercise-muscles.ts`),
  `tasks` (today, all tasks with search, routines, projects, one page per todo `tasks/todo/:id`, routine
  `tasks/routine/:id` and project `tasks/project/:id`, their windows; bags « Prêt à partir » `tasks/bags` and `tasks/bag/:id` (ADR 0051, rules in `tasks/bag-rules.ts`, colours `--lo-bag-*`); rules in `tasks/task-format.ts` and `tasks/routine-rules.ts`),
  `health` (private health: today, supplements, symptoms, analyses with markers and panels, a markers page `health/markers` with position and follow-up filters, body
  measures, documents with encrypted files, appointments, one page per supplement, marker, analysis, document and genetic variant `health/variant/:id` (genotype tab of Analyses, ADR 0026, `?tab=genotype`); images through
  `health/health-image.component.ts`; rules in `health/supplement-rules.ts`,
  `health/symptom-rules.ts`, `health/marker-rules.ts`, `health/document-rules.ts`, `health/genotype-rules.ts`),
  `budget` (private budget, ADR 0020: month, operations of every date with a period filter (`budget/operation-period.ts`), OFX import and classification, planned lines, one page per line
  `budget/line/:id`, rules, evolution; rules in `budget/budget-rules.ts`; each poste on the planned income on the lines and month pages:
  stacked bar `budget/income-share.component.ts`, row gauge `budget/share-meter.component.ts`, rules in `budget/income-share.ts`, chart
  colours `--lo-chart-1…6` of `theme.scss`),
  `reading` (ADR 0022, menu « Loisirs », shown « Livres et BD »: library `/reading` with a « Séries » tab (`?tab=series`;
  `reading/series` redirects there) and state tabs (« Suggérés » with `app-suggestion-card`), search, format and genre chips, grid or list; one page per book
  `reading/book/:id` and per series `reading/series/:id`; book and series covers through `reading/book-cover.component.ts`
  (`seriesId` for a series' own cover); rules in `reading/reading-rules.ts`),
  `screen` (films and series, ADR 0025, menu « Loisirs »: library `/screen` with the series in progress and their « Vu » button,
  state tabs of the user (main profile) (« Suggérés » with accept, « Déjà vu », refuse and « Pour Mia et Léo », « À voir enfants » = films
  another profile has not seen, where « Vu » ticks the children), « Vu par … » under each film, search, type, cancelled and genre
  chips, grid or list; one page per title `screen/title/:id` with « Qui l'a vu » for a film, foldable seasons and episodes to
  tick, and the viewing window choosing the profiles with a rating and review each; posters through `screen/title-poster.component.ts`; rules in
  `screen/screen-rules.ts`; the seasons to tick `screen/title-seasons.component.ts`; public ratings badges `screen/public-ratings.component.ts` and their window `screen/ratings-dialog.component.ts`, ADR 0027),
  `games` (board games, ADR 0029, menu « Loisirs »: library `/games` with state tabs (« Suggérés » with accept and « Pas envie »),
  search, players, duration, age, category and « Aimé de tous » chips, sort by name, mean, a profile or BGG, grid of boxes or a
  table comparing the ratings; one page per game `games/game/:id` with ten stars per profile (`shared/ui/profile-ratings`), the
  BoardGameGeek pill and window `games/bgg-dialog.component.ts`, extensions; boxes through `games/game-box.component.ts`; rules
  in `games/games-rules.ts`),
  `video-games` (ADR 0042, menu « Loisirs »: library `/video-games` with state tabs (À jouer, En cours, Envies, « Suggérés », Terminés, Abandonnés, Pas envie), search, platform, Coop and « Aimé de tous » chips, sort by title, mean or a profile, grid of covers (progress bar for games in progress) or ratings table; one page per game `video-games/game/:id` with the state actions, time played and progress, ten stars per profile, the IGDB pill and window `video-games/igdb-dialog.component.ts`; covers through `video-games/video-game-cover.component.ts`; rules in `video-games/video-games-rules.ts`),
  `notes` (ADR 0046: `/notes`, the tree and lists with the page `/notes/page/:id` beside them on the computer, in their place on the phone;
  `note-session.ts` saves, keeps the unsent text on the device and never overwrites a change made elsewhere; `note-editor.component.ts` is
  CodeMirror, `note-view.component.ts` the only place that shows a note's HTML, always through DOMPurify; `note-markdown.ts` renders no HTML but
  `<details>`; the view loads the page's own files (`data-file`) with the session; rules in `note-tree.ts`, `note-text.ts`, `wiki-links.ts`),
  `planning` (Semainier, ADR 0035: the week page `/planning` (`?date=` opens on that day, the calendar feed's links), a calendar from 6:00 to 21:00, seven days on the computer
  and one day by quarter hours on the phone (day strip, arrows, swipe), meals and the main profile's sport sessions (ADR 0036) dragged to
  move or resized by their edges (long press on the phone), side by side when they overlap, a task, a session or a meal added by a click or a pull on an empty
  time (computer) or « Ajouter », todos and household routines (ADR 0050: with a time, blocks `planning/task-block.component.ts` ticked in place; without, the
  strip `planning/day-strip.component.ts` from which a todo is pulled onto an hour; the window `planning/task-dialog.component.ts`, written through the Tasks routes;
  hours drawn, overlaps and texts in `planning/task-rules.ts`; gestures in `planning/week-gestures.ts`), the proposal banner of meals and sessions, the meal window `planning/meal-dialog.component.ts` (its lines, foods with a quantity and dishes shared between meals, in `planning/meal-elements.component.ts`, ADR 0049; with the price of each element, ADR 0047: texts in `planning/meal-prices.ts`), the session
  window `planning/session-dialog.component.ts` (« Faite », « Pas faite »), unplanned done sessions (the week's `extraSessions`) as read-only « En plus » blocks opening `sports/session/:id`, the goals strip and legend `planning/week-sport-strip.component.ts`,
  the rules window, and the day statuses (ADR 0039: the main profile's chip or « + Statut » under each date, an icon on the phone's
  strip, the window `planning/workday-dialog.component.ts`, days away from the office tinted, rules in `planning/workday-rules.ts`);
  the phone's day pinched down to the whole day, rules in `planning/day-zoom.ts`; the « Repas » tab `/planning/meals` (`planning/meals-page.component.ts`), the week's meals as a list; rules in `planning/planner-rules.ts` and `planning/session-rules.ts`; the sport icons in `shared/ui/sport-icons.ts`),
  `household` (settings, a summary `settings-page.component.ts` with one child route per group `/settings/{household,usages,notifications,calendar,assistant,account}`, groups and summary lines in `settings-groups.ts`, read by `settings-summary.service.ts` provided by the page (a group calls `update()` or `refresh()` after a change): profiles, notifications `reminders-settings.component.ts` with `SwPush`, ADR 0024, rules in
  `reminder-rules.ts`, the Outlook.com sync `outlook-sync-settings.component.ts`, ADR 0038, rules in `outlook-sync-rules.ts`, then the calendar feed `calendar-feed-settings.component.ts` (folded), ADR 0037, rules in `calendar-feed-rules.ts`, versions, account; the bell's page `/notifications`, ADR 0034, `notifications-page.component.ts`, and one notification's message `/notifications/:id` `notification-page.component.ts`, opened by a tap on the device or in the bell, both deleting through `notification-removal.service.ts` (bin, or `loSwipeLeft` of `shared/ui/swipe-left.directive.ts` on the phone, with « Annuler »), whose
  state is `core/notifications/notifications.service.ts` shared with the shell's bell, rules in `core/notifications/notification-rules.ts`), and `today` (the home page `/today`, ADR 0021, the phone's first tab too; `/now` redirects to it:
  one card per kind of thing. `today-page.component.ts` lays the cards out (one column on the phone, two on the computer) around `today.store.ts`, provided by the page, which reads
  and ticks through the Tasks, Sport, Health and Planning endpoints with the API client, without importing their modules, offline queue and undo included; `tasks-card` (« À rattraper », « À faire »),
  `move-card` (sessions, sport routines, challenge rings), `supplements-card` (pills, « Tout cocher »), all in a `day-card`; rules in `today/today-items.ts` (`dayCards`) and `today/today-rules.ts`;
  the next meal `today/next-meal.component.ts` with rules in `today/today-meals.ts`, never ticked, whose tap opens the meal window through the `MEAL_WINDOW` token of `shared/meal-window.ts`, provided in `app.config.ts` from `planning/meal-window.ts`; quick capture of a note, a todo or a symptom
  `shared/quick-capture/` (ADR 0023, ADR 0046), opened by `QuickCaptureService` from the top bar of every page (on a note, kept offline if needed); its « Détails… » opens `/tasks?new=<title>&due=<day>`). Garmin (ADR 0019):
  `sports/standing` (« Où j'en suis », ADR 0045: texts and drawings in `sports/standing-rules.ts`, « Défis de la semaine » `?vue=defis` in `sports/challenge-levels.ts`),
  `sports/session/:id` (with its notes, photos, loads and « Suites de la séance », ADR 0036, windows in
  `sports/session-follow-up-dialogs.component.ts`, rules in `sports/session-follow-up.ts`; the goals page is « Objectifs et
  consignes » with growing volume goals and the guidelines for Claude), `sports/vo2max`, `sports/garmin` (connection, MFA code, import token) and `health/sleep`;
  charts through `shared/ui/line-chart.component.ts` (geometry in `shared/ui/chart-geometry.ts`).
- A module folder holds its models, its API service (all HTTP calls), pure rules in
  plain `.ts` files with a `.spec.ts` (e.g. `food/foods/food-form.ts`,
  `food/recipes/recipe-nutrition.ts`), pages with their `.html`/`.css`, and lazy routes
  (`food/food.routes.ts`). `module-boundaries.spec.ts` fails when a module imports
  another module; sub-features of one module (`food/recipes`, `food/foods`) may share
  `food/shared`.
- Screens follow the validated mockups: photos everywhere (each module's image component, e.g.
  `food/shared/food-image.component.ts`, keeps its own placeholder and loads the authenticated
  image as a blob through `authenticatedImageUrl()` of `shared/ui/authenticated-image.ts`), a filter bar on top of every list page,
  prices secondary and read-only on everyday screens.
- UI kit (ADR 0016), the norm for every screen, new or changed: Angular Material 3 with the
  LifeOS theme (`src/theme.scss`) and the LifeOS building blocks.
  - Icons: Material Symbols as SVG (`<mat-icon svgIcon="name" />`); add the icon to
    `shared/ui/icons.ts` first (check it exists in `@material-symbols/svg-400/rounded`).
  - Fields: `mat-form-field appearance="outline"` with `matInput` or `mat-select`,
    `mat-checkbox`, `mat-button-toggle-group`; buttons `mat-flat-button` (main),
    `mat-stroked-button`, `mat-button`, `mat-icon-button`. A file picker is a hidden native
    `type="file"` input opened by a Material button.
  - Layout classes `lo-*` of `src/lifeos-ui.css`: page (`lo-page`, `lo-page-head`), list rows
    with a picture or icon on the left (`lo-list`, `lo-row`, `lo-row-main`), `lo-panel` for the
    sections of a detail page, `lo-table` for grids, `lo-stat`, `lo-tag` (`is-ok`, `is-warn`,
    `is-off`, `is-done`), `lo-chip` / `lo-filter-chip`, `lo-notice`, `lo-error`, `lo-status`,
    `lo-desktop-only` / `lo-phone-only`, `lo-bar-title` on a page `h1` the phone top bar already shows. Library pages use `app-list-page`; a list page that cannot use it searches with its bar `app-search-field`, never a form field. A detail page edits with a `mat-flat-button` « Modifier » on the computer and a pencil `mat-icon-button` on the phone. On the phone, adding is always the floating `lo-fab`; a page with several ways to add gives them to `app-add-button`, which opens a menu. A button that creates says « Ajouter un X », and so do its window and « Ajouter » to save. A library (ADR 0041) uses `app-library-tabs` (« Tous » first), `app-library-filters`, `app-suggestion-card` and `lo-tile-rating` on its page, `app-profile-ratings`, `app-rating-dialog` and `app-source-pill` on its sheets, and computes with `shared/ui/library-rules.ts`. A row of tabs or chips that scrolls sideways takes `loActiveInView`. What a long press does also has a visible button.
  - Long lists (libraries, foods, recipes, exercises, tasks, budget operations): the page keeps every item for its counts, search and sort, and draws
    `pager(() => this.shown(), () => [tab, filters, sort])` of `shared/ui/pager.ts` (60 at a time, back to 60 when the second function's
    signals change): `@for (x of page.items(); …)` then `<app-show-more [pager]="page" />`, which adds the rest on scroll. Any list
    that can grow past a hundred rows does the same. Pictures wait to be near the screen (`authenticatedImageUrl()`).
  - Loading: `app-skeleton` (list rows or `variant="page"`), never a bare « Chargement… ». A tick shows at once
    (optimistic), only the touched item waits. UI text uses « tu » (ADR 0016).
  - Colours only from theme variables (`var(--mat-sys-*)`; charts with several series also `var(--lo-chart-1…6)`): no hex value, no `--lifeos-*`
    token (they are gone). The theme follows the system light/dark setting (each variable is
    a `light-dark()` value), so a screen must read well in both schemes.
  - Windows: `openEditor(dialog, Component, data)` + `app-editor-frame` (full screen on the
    phone, dangerous action bottom left with a second-click confirmation; without `formId`
    the window only has "Fermer"). Any other question before an action (delete, archive,
    leave a modified page) goes through `ConfirmService.ask()` of `shared/ui/confirm.ts`, a
    small Material window; never `window.confirm`/`alert`. Feedback after an action: `MatSnackBar`.
  - `src/app/ui-kit.spec.ts` fails on native selects/inputs/text areas, PrimeIcons, old
    tokens, fixed colours or the former shared classes. Don't add another UI library.
- Dialogs keep the dirty-draft guard of `dialog-guard.ts` (through `app-editor-frame`):
  closing a modified draft asks first, a pending request blocks closing, errors stay visible.
- Accessibility matters: whole-card links must be keyboard-reachable, keep
  `aria-*` attributes and visible labels. UI text is French.
- Data comes only from the LifeOS API (`core/api/lifeos-api.service.ts`) with the
  API's own access token (`core/auth`: OAuth code + PKCE against the API, ADR 0011;
  no Supabase). No demo/fallback data:
  an empty library stays empty.
- Hash-based routing; post-login redirects accept known internal routes only. The site is an
  installable web app (`public/manifest.webmanifest`, icons rendered from `favicon.svg`);
  `core/navigation/last-route*.ts` reopens the installed app (or the iPhone app) on the page left
  last, under 12 hours old, when it starts on its start address; `core/navigation/app-update*.ts` takes a new service worker version on opening or coming back (reload at once when quiet,
  else « Recharger »); `core/navigation/stale-build.ts` reloads the app
  when a page of a previous build is missing after a deploy (nginx: `index.html` no-cache, hashed files immutable).

## Usages (ADR 0044)
- `core/usages` (`usages.ts`, `UsagesService`): a switched-off usage is guarded in `app.routes.ts`, filtered from the
  menus (`navigationBlocks`, `phoneTabs`, palette, « Plus ») and neither read nor shown by the home pages. A new module
  adds its usage and filters what it shows outside its own pages.

## Tests
- `npm test` runs `node --test "src/**/*.spec.ts"` (Node's runner with native TS
  type stripping, no Angular TestBed). Put testable logic in plain `.ts` modules
  and import them with the `.ts` extension (also between pure modules), using `node:test` and `node:assert/strict`.
- `npm run e2e` runs the Playwright tests of `e2e/` on the production build (`npm run build` first) against an API in memory
  (`e2e/fake-api.ts`): what pure rules cannot prove, such as the session, offline ticks, a page left open, signing out, the
  gestures of the Semainier.
- Today's date is always `parisToday()` of `core/paris-day.ts` (a spec forbids the other ways). A page showing the day calls
  `DayService.onReload()` (`core/navigation/day.service.ts`) to read its data again when the day turns or after five minutes away.
  Signing out always goes through `SignOutService` (`core/auth`).
- `npm run type-check` / `npm run build` generate `public/config.js` from
  `.env.local` (copy `.env.example`). `LIFEOS_API_URL` has no `/api` suffix.
  Frontend config holds only `LIFEOS_API_URL`; never put a secret in it.

## iOS (Capacitor)
- `ios/` holds the Xcode project and widget extension; see `docs/ios-v1.md`. Any change
  there is compiled unsigned by the `iOS native` workflow (macOS), not here. The widget
  receives an empty snapshot until roadmap step 6.
- No JWT is shared with the widget extension; don't disable ATS.
