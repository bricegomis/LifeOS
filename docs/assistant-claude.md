# Assistant Claude

Claude lit et remplit LifeOS pendant une discussion, avec les droits de ton compte
([ADR 0011](architecture/decisions/0011-conversational-assistant-mcp.md)). L'adresse à
connecter est celle de l'API suivie de `/mcp`, par exemple
`https://api-lifeos.mondomaine.fr/mcp`. Elle est affichée, avec un bouton Copier,
dans LifeOS → Réglages → Assistants connectés.

## claude.ai (web, application iPhone et bureau)

1. Sur claude.ai : **Paramètres → Connecteurs → Ajouter un connecteur personnalisé**.
2. Nom : `LifeOS` ; URL : l'adresse `/mcp`. Ne rien mettre dans les réglages avancés.
3. **Se connecter** : une fenêtre s'ouvre sur LifeOS. Connexion Google si besoin, puis
   l'écran « Autoriser Claude à accéder à LifeOS ? » : **Autoriser**.
4. Le connecteur suit ton compte claude.ai : il est aussi disponible dans l'application
   iPhone. Dans une discussion, l'activer depuis le menu des outils.

## Claude Code

```bash
claude mcp add --transport http lifeos https://api-lifeos.mondomaine.fr/mcp
```

Puis, dans une session, `/mcp` → `lifeos` → **Authenticate**. Le navigateur affiche le
même écran d'autorisation, avec un avertissement : le retour se fait vers un programme
de cet ordinateur. N'autoriser que si tu viens de lancer la commande.

## Vérifier

Demander à Claude : « Quels sont les profils de mon foyer LifeOS ? ». Il appelle l'outil
`get_household` et liste les profils.

## Retirer un accès

LifeOS → Réglages → Assistants connectés → **Retirer l'accès**. Les jetons de cet
assistant cessent de fonctionner ; il devra redemander l'autorisation.

## Ce que fait l'assistant

Claude agit directement dans les bibliothèques (ADR 0011, § 3) : il montre ce qu'il va
créer, tu valides dans la discussion. Il cherche lui-même les valeurs nutritionnelles
(Ciqual en priorité) et les images ; LifeOS ne va jamais chercher ces données seul.

Les réponses restent courtes pour que Claude puisse enchaîner beaucoup d'opérations sans saturer sa mémoire de travail :
les listes (`search_screen_titles`, `search_books`, `list_exercises`, `search_recipes`, `list_budget_operations`) renvoient
des lignes légères par pages (`limit`, `offset`, avec le total et `nextOffset`), la fiche complète se lit un élément à la fois
(`get_*`, ou `detail = full` sur la liste). Les outils qui modifient un film ou une série renvoient une fiche compacte avec
la liste des champs changés (`changed`) ; `detail = full` redonne la fiche entière.

| Domaine | Outils |
| --- | --- |
| Foyer | `get_household` (profils, pour les avis) |
| Aliments | `search_foods` (filtres famille, rôle, conservation, étiquette, mois de saison), `get_food` (avec produits, avis et essais de réintroduction), `create_food` (famille obligatoire), `update_food` (remplace toute la fiche, classement compris), `archive_food`, `set_food_image_from_url`, `remove_food_image` |
| Besoins (ADR 0030) | `get_food_needs` (règles par profil, paliers, journal d'essais, notes, matériel et habitudes ; à lire avant de créer une recette), `save_food_need`, `delete_food_need`, `change_reintroduction_step`, `log_reintroduction_trial` (« j'ai mangé 40 g de lentilles corail, ça a bien passé », relié à l'aliment), `remove_reintroduction_entry`, `set_food_needs_notes`, `set_kitchen_habits`, `save_kitchen_equipment`, `delete_kitchen_equipment` |
| Recettes | `search_recipes` (`state` : bibliothèque, suggérées ou écartées), `suggest_recipe` (ADR 0030 : seulement des aliments de la bibliothèque, avec la raison et pour qui), `accept_recipe_suggestion`, `reject_recipe_suggestion`, `get_recipe` (ingrédients, nutrition et coût min–max du plat entier, avis ; aucune portion), `create_recipe` (avec ses ingrédients), `update_recipe`, `add_recipe_ingredient`, `update_recipe_ingredient`, `remove_recipe_ingredient`, `archive_recipe`, `set_recipe_image_from_url`, `remove_recipe_image` |
| Magasins | `list_stores`, `create_store`, `update_store`, `delete_store` |
| Produits et prix | `search_products`, `create_product`, `update_product`, `archive_product`, `add_price`, `remove_price`, `set_usual_product` (le produit et le magasin habituels d'un aliment, quand l'utilisateur le dit ; son prix sert aux repas prévus, [ADR 0047](architecture/decisions/0047-planned-meal-prices.md)) |
| Avis | `list_reviews`, `save_review` (crée ou remplace l'avis d'un profil), `delete_review` |
| Tickets | `list_receipts`, `get_receipt_photo` (Claude lit la photo), `update_receipt` (magasin, date, traité) |
| Sport | `get_sport_catalog` (sports et date du jour), `list_sport_templates`, `create_sport_template`, `update_sport_template`, `archive_sport_template`, `list_sport_sessions`, `log_sport_session`, `update_sport_session`, `delete_sport_session`, `get_sport_weeks` (bilan et objectifs, cible de la semaine pour un objectif qui progresse) ; suivi d'une séance faite ([ADR 0036](architecture/decisions/0036-sport-in-planner.md)) : `set_sport_session_notes`, `set_sport_session_loads` (charges et résultats sur des exercices de la bibliothèque, avec la dernière fois), `set_sport_session_aftermath` et `clear_sport_session_aftermath` (« Suites de la séance »), `get_sport_session_photo` ; `get_sport_guidelines` et `set_sport_guidelines` (consignes pour Claude) |
| Objectifs et défis | `list_weekly_goals`, `create_weekly_goal`, `change_weekly_goal`, `stop_weekly_goal`, `list_daily_challenges` (série, jokers, paliers), `create_daily_challenge`, `update_daily_challenge`, `stop_daily_challenge`, `add_challenge_entry` (« j'ai fait 30 pompes »), `remove_challenge_entry` |
| Routines et exercices | `get_exercise_reference` (16 zones et 36 muscles, types, contractions, niveaux, matériel), `list_exercises` (lignes légères par pages, `detail = full` pour les fiches), `create_exercise` (avec charge habituelle, « par côté », fiche façon kiné et une première photo par URL), `update_exercise`, `describe_exercise` (muscles principaux et secondaires, type, contraction, niveau, maison ou salle, matériel, indications, précautions, équivalent à la maison, vidéo, variantes ; ADR 0028), `archive_exercise`, `add_exercise_photo_from_url` (6 photos au plus, avec légende), `remove_exercise_photo`, `get_exercise_week_sets` (séries des 7 derniers jours par exercice), `search_exercise_catalog` (catalogue partagé de 876 exercices par nom, muscles, lieu, type, matériel), `get_catalog_exercise`, `add_catalog_exercise_to_library` (copie avec ses photos), `propose_exercises` (nouvelle routine ou exercices à ajouter à une routine, avec raisons et avertissement ; l'utilisateur accepte ou refuse dans l'onglet Propositions), `list_exercise_proposals`, `withdraw_exercise_proposal`, `get_exercise_progress` (records, meilleure valeur et charge par semaine, dernières coches), `log_exercise` (un exercice fait seul, hors routine), `delete_exercise_log`, `list_routines` (exercices, cibles, passages du jour, série, jokers), `create_routine`, `update_routine`, `delete_routine` (les exercices faits restent), `complete_exercise` (« j'ai fait la chaise, 4 séries de 45 s », dans le passage en cours ou un nouveau), `uncomplete_exercise`, `log_routine_session` (un passage entier en un appel, avec commentaire), `comment_routine_session`, `delete_routine_session` |
| Todos | `get_tasks_today` (en retard, aujourd'hui, 7 jours, sans échéance, routines du foyer), `search_todos` (texte, état, étiquette, projet), `get_todo`, `get_task_tags`, `create_todo` (avec sous-tâches, projet et image par URL), `update_todo` (reporter = nouvelle échéance ; `isPrivate` n'écrit que « Occupé » dans Outlook), `complete_todo`, `reopen_todo`, `abandon_todo`, `add_checklist_item`, `update_checklist_item`, `remove_checklist_item`, `set_todo_image_from_url` |
| Routines du foyer | `list_task_routines` (prochaine échéance, retard, série), `get_task_routine` (passages), `create_task_routine` (date fixe ou délai), `update_task_routine` (`isPrivate` comme un todo), `complete_task_routine` (« j'ai changé les draps hier »), `skip_task_routine`, `remove_task_routine_pass`, `pause_task_routine` (et reprise), `stop_task_routine`, `set_task_routine_image_from_url` |
| Projets | `list_projects` (avancement, projet parent), `get_project` (ses todos, sous-projets et parents), `create_project` et `update_project` (avec projet parent), `close_project` (terminer, abandonner, rouvrir), `set_project_image_from_url` |
| Prêt à partir | `list_bags` (éléments, coches, état de la fiche imprimée), `get_bag`, `create_bag`, `update_bag` (nom, icône, couleur), `duplicate_bag`, `archive_bag` (ou restaurer), `add_bag_item`, `update_bag_item` (renommer, déplacer, cocher, mettre en option), `remove_bag_item`, `reset_bag` ; le PDF se génère dans LifeOS |
| Santé : compléments | `list_supplements` (coût par mois, coche du jour, série), `create_supplement` (dose, moment, conditionnement, liens d'achat, cure), `update_supplement`, `set_supplement_taken` (« j'ai pris ma vitamine D »), `stop_supplement` (et reprise) |
| Santé : symptômes | `get_symptom_journal` (journal et liste suivie), `create_symptom_type`, `log_symptom` (« j'ai mal au ventre, 6/10 »), `delete_symptom_entry`, `save_symptom_checkin` (bilan du jour, « rien à signaler ») |
| Santé : analyses et mesures | `list_markers` (position, tendance, à refaire), `create_marker`, `update_marker`, `list_analyses`, `create_analysis` (valeurs lues d'un document, après confirmation), `update_analysis`, `delete_analysis`, `list_body_measures`, `create_body_measure_type` (cible facultative), `update_body_measure_type` (nom, unité, cible), `add_body_measure`, `delete_body_measure` |
| Budget | `list_budget_lines`, `get_budget_line`, `create_budget_line` (par exemple depuis ton fichier Excel), `update_budget_line` (nouveau montant à partir d'un mois), `stop_budget_line` (à partir d'un mois), `resume_budget_line` (rouvre une ligne arrêtée ou annule un arrêt à venir), `get_budget_month` (prévu, réel, écart, enveloppes, non classées), `get_budget_trend`, `list_budget_operations` (par pages), `classify_budget_operation` (avec étalement et règle facultatifs), `add_budget_operation`, `list_budget_rules`, `create_budget_rule`, `update_budget_rule`, `delete_budget_rule` |
| Lecture | `search_books` (texte, état, format, genre, série ; lignes légères par pages, lectures et citations avec `detail = full`), `get_book`, `list_book_genres`, `create_book` (déjà lu avec date, note et avis, couverture par URL), `update_book`, `start_book` (aussi relire ou reprendre), `finish_book` (note et avis), `stop_book`, `add_book_reading` (lecture passée), `update_book_reading`, `remove_book_reading`, `set_book_not_wanted` (et retrait), `add_book_quote`, `remove_book_quote`, `suggest_book` (avec sa raison ; un livre à lire ou un nouveau), `accept_book_suggestion`, `set_book_image_from_url`, `remove_book_image`, `list_book_series`, `get_book_series` (tomes manquants), `create_book_series`, `update_book_series`, `set_book_series_cover_from_url` (jaquette d'une série), `remove_book_series_cover` |
| Films et séries | `search_screen_titles` (texte, état, type, genre, statut de production, sans résumé, sans correspondance TMDB ; lignes légères par pages, visionnages et saisons avec `detail = full`), `get_screen_title` (fiche sans les saisons par défaut, `detail = seasons` ou `full`, ou une seule saison avec ses épisodes), `list_screen_title_genres`, `create_screen_title` (déjà vu avec date, note et avis, affiche par URL), `suggest_screen_title` (dans « Suggérés », avec la raison), `accept_screen_title_suggestion`, `update_screen_title` (champ par champ : un champ omis reste, `clear` vide ceux nommés ; résumé), `set_screen_episodes` (une saison entière, titres et dates), `remove_screen_season`, `tick_screen_episode` (« j'en suis à S2E5 »), `untick_screen_episode`, `rate_screen_season`, `finish_screen_title` (note et avis), `abandon_screen_title`, `resume_screen_title`, `rewatch_screen_title`, `add_screen_viewing` (visionnage passé), `update_screen_viewing`, `remove_screen_viewing`, `set_screen_not_wanted` (et retrait), `set_screen_title_image_from_url`, `remove_screen_title_image`, `refresh_screen_title_ratings` (notes du public et résumé TMDB, avec le bon identifiant TMDB si besoin), `refresh_screen_titles_batch` (50 titres par appel, une ligne de résultat chacun, seulement ceux sans résumé si demandé) |
| Semainier (ADR 0035) | `get_planned_meals` (repas du plan et repas proposés en attente ; refusés avec leur raison et expirés sur demande), `get_planner_rules`, `set_planner_rules`, `propose_meals` (des repas sur les jours demandés, avec une explication ; chacun attend la réponse de l'utilisateur ; chaque aliment avec sa quantité en g, ml ou pièce, chaque plat avec sa part, un même plat pouvant servir à plusieurs repas, [ADR 0049](architecture/decisions/0049-meals-dishes-and-weighed-foods.md) ; ou une estimation du prix quand LifeOS ne peut pas le calculer, [ADR 0047](architecture/decisions/0047-planned-meal-prices.md)), `list_meal_proposals` (repas et séances), `accept_proposed_meals` et `refuse_proposed_meals` (à la demande de l'utilisateur, tous ou certains repas et séances), `update_planned_meal` (à la demande de l'utilisateur). Séances de sport ([ADR 0036](architecture/decisions/0036-sport-in-planner.md)) : `get_planned_sessions` (état prévue, faite avec la séance réellement faite, à valider, pas faite avec sa raison, proposée ; repas qui chevauchent), `get_sport_planner_week` (objectifs fait / prévu / proposé, séances faites en plus, jours de gêne), `propose_sport_sessions` (séances, et repas déplacés si besoin, avec une explication ; à lire avant : consignes, objectifs, prévu / fait des semaines passées, suites des séances, sommeil et récupération, muscles des routines, repas, Google Agenda), `plan_sport_session`, `update_planned_session`, `delete_planned_session`, `mark_planned_session_done`, `mark_planned_session_not_done` et `reset_planned_session` (à la demande de l'utilisateur) Statut des jours ([ADR 0039](architecture/decisions/0039-planner-workdays.md)) : `get_workdays` (au bureau, télétravail, en déplacement, congé, par profil), `set_workday`, `clear_workday` ; `get_planned_meals` et `get_planned_sessions` donnent le `workday` du jour ; un jour de télétravail, Claude propose de retirer le « Vélo taf », l'appli ne retire rien |
| Semainier : bilan de la semaine (ADR 0048) | `get_week_review` (sport, sommeil, repas, tâches, ressenti et commentaire d’une semaine), `set_week_review_comment` (le mot de Claude, affiché sur la page Bilan) |
| Jeux vidéo | `search_video_games` (texte, état, plateforme, genre, coop, PEGI, « aimé de tous » ; notes par profil, moyenne et notes IGDB comprises), `get_video_game`, `list_video_game_genres`, `create_video_game` (jaquette par URL), `update_video_game`, `set_video_game_state` (à jouer, en cours, terminé, abandonné, envie, pas envie ; heures, avancement, dernière partie), `rate_video_game` (pour un profil du foyer), `set_video_game_image_from_url`, `refresh_video_game_igdb` (avec l'adresse de la bonne page IGDB), `suggest_video_game` (dans « Suggérés », avec la raison), `accept_video_game_suggestion` ; les suppressions restent dans l'appli |
| Jeux de société | `search_board_games` (texte, état, jouable à N joueurs, durée max, âge, catégorie, « aimé de tous » ; notes par profil, moyenne, note BGG et extensions comprises), `get_board_game`, `list_board_game_categories`, `create_board_game` (jeu ou extension, boîte par URL), `update_board_game`, `set_board_game_state` (à la maison, envie, plus à la maison, pas envie ; « très envie »), `rate_board_game` (pour un profil du foyer), `set_board_game_image_from_url`, `refresh_board_game_bgg` (avec l'adresse de la bonne page BGG), `suggest_board_game` (dans « Suggérés », avec la raison), `accept_board_game_suggestion` ; les suppressions restent dans l'appli |
| Santé : documents et rendez-vous | `list_health_documents`, `get_health_document_file` (Claude lit la photo ou le PDF), `create_health_document`, `update_health_document`, `list_appointments`, `create_appointment` (depuis un e-mail de confirmation ou l'agenda), `update_appointment` (rendez-vous déplacé, compte rendu), `delete_appointment` |
| Santé : génotype (ADR 0026) | `get_genotype` (variants suivis, ApoE calculé), `set_genotype_file` (le .txt d'un document), `reread_genotype`, `lookup_genotypes` (cherche des rsID dans le fichier sans rien enregistrer), `follow_genetic_variants` (plusieurs à la fois, après validation), `update_genetic_variant`, `unfollow_genetic_variant` |

Dans l'appli, une petite étincelle en bas des pages des modules rappelle ce que Claude peut y faire : elle propose des
exemples de demandes qui ouvrent claude.ai avec la demande déjà tapée ([ADR 0032](architecture/decisions/0032-assistant-tips.md)).
« Ne plus montrer ici » la masque sur une page ; Paramètres → Assistants connectés la coupe partout ou la remontre.

Images par URL : `https` uniquement, adresse publique (jamais le réseau local), JPEG,
PNG ou WebP de 10 Mo au plus, téléchargées en 20 secondes au plus.

Recettes suggérées : par exemple « Propose-moi trois recettes pour la semaine » : Claude lit les besoins de chacun, la
cuisine du foyer, les aliments de la bibliothèque et les recettes écartées, puis range ses idées dans l'onglet
« Suggérées » de la page Recettes ; s'il manque un ingrédient important, il le dit dans la discussion sans créer
l'aliment. Tu acceptes, modifies ou écartes chaque idée dans l'appli, ou en le lui disant.

Lecture : par exemple « Voici ma liste Babelio, ajoute ces livres comme lus avec leur note » (en collant la liste ou une
capture), ou « Qu'est-ce que je pourrais lire ensuite ? » : Claude lit la bibliothèque, les notes et les « pas envie »,
puis range ses idées dans « Suggérés », avec la raison ; tu les acceptes ou les écartes dans l'appli, ou en le lui disant.

Films et séries : par exemple « Voici mon export TV Time, ajoute ces séries avec où j'en suis » (Claude crée les titres, les
saisons et coche jusqu'à l'épisode donné), « J'ai vu S2E5 de Severance » ou « Propose-moi trois films pour ce week-end » :
Claude lit la bibliothèque, les notes par visionnage et par saison, les abandons et les « pas pour moi », puis range ses
idées dans « Suggérés », que tu acceptes ou refuses dans l'appli.

Jeux vidéo : par exemple « Qu'est-ce qu'on pourrait lancer en coop ce soir ? » (Claude cherche les jeux à jouer en coop, compare les notes de chacun) ou « Suggère-moi un jeu que j'aimerais » (la suggestion arrive dans « Suggérés », avec sa raison).

Jeux de société : par exemple « Voici une photo de mon étagère, ajoute ces jeux » (Claude crée les jeux avec leurs
catégories ; BoardGameGeek complète joueurs, durée, âge et boîte), « Mia met 9 à Dobble et Léo 6 », « On est trois avec
Léo et on a 30 minutes, on sort quoi ? » (Claude choisit parmi les jeux à la maison d'après les joueurs, la durée, l'âge
et les notes, sans rien écrire) ou « Propose-nous un jeu coopératif » : ses idées arrivent dans « Suggérés ».

Budget : Claude ne voit que le budget du compte connecté. Le relevé OFX s'importe dans
l'application ; ensuite, par exemple : « Range mes opérations non classées d'octobre ; pour
les prélèvements PayPal et Amazon, cherche l'achat dans mes emails ». Pour démarrer : « Crée
mes lignes de budget à partir de ce fichier Excel » (en joignant le fichier).

Santé : Claude ne voit que la santé du compte connecté. Un document (ordonnance, résultat…)
se photographie ou s'envoie en PDF dans l'application ; ensuite, par exemple : « Lis mon
dernier bilan sanguin et saisis les valeurs ». Claude lit le fichier, propose les marqueurs
et valeurs, saisit l'analyse reliée au document après ta confirmation. Rendez-vous, avec les
connecteurs Gmail ou Google Agenda de Claude : « Cherche mes confirmations Doctolib des 30
derniers jours et mets à jour mes rendez-vous LifeOS (sans doublon, montre-moi d'abord) ».
LifeOS ne se connecte jamais à Doctolib.

Tickets : la photo se prend toujours dans l'application. Ensuite, par exemple : « Traite
mon dernier ticket ». Claude lit la photo, propose un produit pour chaque ligne, saisit
les prix que tu confirmes et marque le ticket traité.

## Dépannage

| Symptôme | Cause probable |
| --- | --- |
| « Couldn't reach the MCP server » | Adresse sans `/mcp`, ou API injoignable depuis Internet |
| Erreur `invalid_client` après le clic sur Se connecter | Client Claude inconnu : son document de métadonnées n'a pas pu être lu (journaux de l'API, « Client metadata document ») |
| Retour en boucle sur l'écran de connexion | Adresse Google non autorisée (`AUTH_ALLOWED_EMAIL`) |
| Les nouveaux outils n'apparaissent pas | claude.ai garde l'ancienne liste : déconnecter puis reconnecter le connecteur, ou ouvrir une nouvelle discussion |
