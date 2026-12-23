using System.ComponentModel;
using LifeOS.Api.Assistant;
using LifeOS.Application.Food.Contracts;
using ModelContextProtocol.Server;

namespace LifeOS.Api.Planning;

/// <summary>
/// Planner tools for the assistant (ADR 0011, ADR 0035): read the planned meals and the planner rules, propose meals that the
/// user accepts or refuses one by one, and change the plan when the user asks. Stock, shopping and batch stay in the
/// conversation; the API never reads Google Agenda, Claude does.
/// </summary>
[McpServerToolType]
public sealed class PlanningAssistantTools
{
    public const string MealHelp = "Un repas : date (AAAA-MM-JJ), moment (breakfast, lunch, dinner) ou start (HH:mm, par pas de 15 minutes, " +
        "entre 06:00 et 21:00 ; l'heure décide du moment : avant 10:30 petit-déjeuner, jusqu'à 16:00 midi, ensuite soir ; sans start, " +
        "8:00, 12:30 ou 18:30), durationMinutes (60 par défaut), place (home, work ou away pour un pique-nique ou une sortie), " +
        "profileIds (les profils présents, get_household ; vide = le profil principal), note, et soit nothing = true (« Rien à prévoir », " +
        "nothingNote « au restaurant »), soit elements. Un élément : kind dish (un plat cuisiné, montré par son nom), " +
        "food (foodId, search_foods, avec sa quantité), text (text : « omelette ») ou choose (« À choisir » : role obligatoire, text = indication facultative " +
        "« un légume du frigo ») ; role facultatif parmi protein, starch, vegetable, fat, seasoning, sweet ; ready = true pour « Déjà prêt » " +
        "(seulement à réchauffer ou sortir : batch, restes) avec readyNote (« batch du dimanche », « reste de lundi soir »). " +
        "Ne parlez jamais en portions : toutes les quantités sont en g, ml ou pièce, le total pour tous les présents (get_household donne le " +
        "coefficient de chaque profil), pesées crues sauf si l'aliment est noté cuit. Un aliment (food) : quantity et unit, ce qui est mangé à ce " +
        "repas (« Carotte 150 g », « Œuf 4 pièce ») ; prenez l'unité dans laquelle il a un prix (search_products). Un plat (dish) garde son nom " +
        "(« Lasagnes ») et ses ingrédients pour tout le plat, et share dit la part mangée à ce repas par tous les présents : 1 pour tout le plat, " +
        "0.5 la moitié, 0.25 un quart. D'où vient le plat, au choix : recipeId (copie d'une recette de la bibliothèque, search_recipes ; donnez " +
        "aussi ingredients pour adapter les quantités à ce que vous prévoyez, par exemple tout doubler), ou name et ingredients (foodId, quantity, " +
        "unit) pour un plat composé pour l'occasion, sans créer de recette, ou dishId (un plat déjà prévu, get_planned_meals). Un plat cuisiné une " +
        "fois et mangé à plusieurs repas est un seul plat : dans une même proposition, mettez le même dishRef (« lasagnes ») dans chaque repas, " +
        "décrivez-le au premier, et donnez à chacun sa share (leur somme ne dépasse pas 1) ; les repas suivants sont ready = true. Avec dishId, " +
        "name ou ingredients changent le plat pour tous ses repas. Changer un plat ne change jamais la recette. " +
        "Prix : LifeOS le calcule avec le prix de référence de chaque aliment. Quand il ne peut pas (texte libre, aliment " +
        "sans prix, quantité inconnue), donnez estimatedCost, votre estimation en euros de ce qui est mangé à ce repas, et estimateNote, ce qu'elle " +
        "compte (« environ 200 g ») ; elle s'affiche comme une estimation et laisse la place au calcul dès qu'il devient possible. Préférez un " +
        "aliment ou un plat à un texte libre. Au restaurant : nothing, sans prix.";

    [McpServerTool(Name = "get_planned_meals", ReadOnly = true, Title = "Repas du semainier")]
    [Description("Les repas du semainier entre deux dates (62 jours au plus) : ceux du plan (state planned) et les repas proposés qui " +
        "attendent une réponse (pending), avec leurs éléments (un plat, dish, porte ses ingrédients pour tout le plat ; share, la part mangée ; dishUses, les autres repas du même plat). " +
        "decided = true ajoute les repas proposés refusés (avec la raison donnée) ou expirés. workday donne le statut du jour du profil " +
        "principal (office, remote, travel, off ; absent = rien de noté). cost donne le prix de chaque élément : source computed (calculé), estimated " +
        "(votre estimation) ou none, avec missingPrices, les aliments mesurés dont il manque un prix. skipped = true : l'utilisateur a noté le repas « pas pris » ; " +
        "sinon un repas passé est supposé pris. Lisez les semaines passées pour varier.")]
    public static async Task<List<PlannedMealDto>> GetPlannedMeals(IHttpContextAccessor accessor, MealPlanLibrary library,
        DateOnly from, DateOnly to, bool decided = false, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.ListAsync(household.HouseholdId, from, to, decided, ct);
    }

    [McpServerTool(Name = "get_planner_rules", ReadOnly = true, Title = "Règles du semainier")]
    [Description("Les règles du semainier du foyer, en texte libre : routines (« mardi soir : burger féroce »), fréquences, garde des " +
        "enfants, conventions. L'appli ne les vérifie pas : respectez-les et dites dans l'explication de la proposition quand vous vous en écartez.")]
    public static async Task<PlannerRulesDto> GetPlannerRules(IHttpContextAccessor accessor, MealPlanLibrary library, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.RulesAsync(household.HouseholdId, ct);
    }

    [McpServerTool(Name = "set_planner_rules", Title = "Écrire les règles du semainier")]
    [Description("Remplace tout le texte des règles du semainier (8000 caractères au plus). Relisez-le d'abord avec get_planner_rules et " +
        "gardez ce que l'utilisateur n'a pas demandé de changer.")]
    public static async Task<PlannerRulesDto> SetPlannerRules(IHttpContextAccessor accessor, MealPlanLibrary library, string text,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.WriteRulesAsync(household.HouseholdId, AssistantRequest.Validated(new PlannerRulesRequest(text)).Text, ct);
    }

    [McpServerTool(Name = "get_workdays", ReadOnly = true, Title = "Statuts du jour")]
    [Description("Où chaque profil travaille entre deux dates (62 jours au plus) : status office (au bureau), remote (télétravail), " +
        "travel (en déplacement) ou off (congé), avec une note facultative ; un jour absent = rien de noté, ne supposez rien. main = true " +
        "pour le profil principal, celui que montre la page Semainier. profileId facultatif pour un seul profil (get_household). L'appli ne " +
        "vérifie rien avec ces statuts : à vous de repérer un repas « au travail » ou une séance « Vélo taf » un jour sans bureau, et de " +
        "proposer à l'utilisateur de les changer.")]
    public static async Task<List<WorkdayDto>> GetWorkdays(IHttpContextAccessor accessor, WorkdayLibrary library, DateOnly from, DateOnly to,
        Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.ListAsync(household.HouseholdId, from, to, profileId, ct);
    }

    [McpServerTool(Name = "set_workday", Title = "Poser le statut d'un jour")]
    [Description("Pose ou remplace le statut d'un jour pour un profil (le profil principal par défaut) : status office, remote, travel ou " +
        "off, note facultative (200 caractères). Faites-le quand l'utilisateur le dit ou qu'il accepte ce que vous lisez dans Google Agenda ; " +
        "ne l'écrivez plus dans les règles du semainier.")]
    public static async Task<WorkdayDto> SetWorkday(IHttpContextAccessor accessor, WorkdayLibrary library, DateOnly date, string status,
        string? note = null, Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.SetAsync(household.HouseholdId, AssistantRequest.Validated(new WorkdayRequest(date, status, note, profileId)), ct);
    }

    [McpServerTool(Name = "clear_workday", Destructive = true, Title = "Retirer le statut d'un jour")]
    [Description("Retire le statut d'un jour pour un profil (le profil principal par défaut) : le jour redevient « rien de noté ».")]
    public static async Task<string> ClearWorkday(IHttpContextAccessor accessor, WorkdayLibrary library, DateOnly date, Guid? profileId = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.ClearAsync(household.HouseholdId, date, profileId, ct) ? "Statut retiré." : "Rien n'était noté ce jour-là.";
    }

    [McpServerTool(Name = "get_week_review", ReadOnly = true, Title = "Bilan de la semaine")]
    [Description("Le bilan d'une semaine (day = un jour de la semaine ; la semaine en cours par défaut) : sport fait et prévu, sommeil, repas, " +
        "tâches, chacun comparé à la semaine d'avant, le ressenti écrit par l'utilisateur (note) et le commentaire déjà écrit (comment). " +
        "Un usage coupé n'a pas de bloc. skipped compte les repas notés « pas pris » : les autres sont supposés pris une fois leur heure passée.")]
    public static async Task<WeekReviewDto> GetWeekReview(IHttpContextAccessor accessor, WeekReviewLibrary library, DateOnly? day = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.GetAsync(household, library.MondayOf(day), ct);
    }

    [McpServerTool(Name = "set_week_review_comment", Title = "Écrire le commentaire du bilan")]
    [Description("Écrit ou remplace le commentaire de la semaine, affiché sur la page Bilan du semainier (day = un jour de la semaine ; la semaine " +
        "en cours par défaut ; comment vide = le retirer). Lisez d'abord get_week_review, dont le ressenti de l'utilisateur. En français, tutoiement, " +
        "court (quelques phrases puis deux ou trois ajustements pour la semaine suivante, un par ligne), texte simple sans Markdown, aucun diagnostic " +
        "médical, rien d'inventé : une donnée absente se dit. 4000 caractères au plus.")]
    public static async Task<WeekReviewDto> SetWeekReviewComment(IHttpContextAccessor accessor, WeekReviewLibrary library, string comment,
        DateOnly? day = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.SetCommentAsync(household, library.MondayOf(day), comment, ct);
    }

    [McpServerTool(Name = "propose_meals", Title = "Proposer des repas")]
    [Description("Propose des repas sur les jours demandés ; rien ne change dans le plan tant que l'utilisateur n'a pas accepté, repas par " +
        "repas, sur la page Semainier ou en vous le demandant. Avant de proposer : lisez get_food_needs, get_planner_rules, les repas des " +
        "semaines passées (get_planned_meals), les recettes et leurs avis, les statuts du jour (get_workdays : un jour en télétravail, " +
        "le midi se prend à la maison, pas au travail) et Google Agenda (présence des enfants, vacances, sorties) ; demandez à l'utilisateur ce qu'il reste au frigo et au congélateur. Ne proposez rien sur un moment marqué « Rien à " +
        "prévoir ». Un repas proposé remplace, une fois accepté, le repas prévu à ce moment ; une nouvelle proposition fait expirer les repas " +
        "encore en attente aux mêmes moments. Ensuite, proposez dans la conversation les todos de préparation (create_todo, avec l'accord " +
        "de l'utilisateur) et la liste de courses. " + MealHelp)]
    public static async Task<MealProposalDto> ProposeMeals(IHttpContextAccessor accessor, MealPlanLibrary library,
        [Description("Explication courte affichée en bandeau : les choix, les règles suivies ou non, la présence des enfants.")] string explanation,
        [Description("Les repas proposés, au plus un par jour et par moment.")] PlannedMealRequest[] meals,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        foreach (var meal in meals) AssistantRequest.Validated(meal);
        return await library.ProposeAsync(household.HouseholdId, AssistantRequest.Validated(new MealProposalRequest(explanation, meals.ToList())), ct);
    }

    [McpServerTool(Name = "list_meal_proposals", ReadOnly = true, Title = "Propositions du semainier")]
    [Description("Les propositions du semainier qui ont encore un repas ou une séance en attente, avec chaque repas et chaque séance et " +
        "leur état (pending, planned une fois accepté, refused avec la raison, expired) ; all = true pour les 20 dernières propositions, " +
        "décidées comprises.")]
    public static async Task<List<MealProposalDto>> ListMealProposals(IHttpContextAccessor accessor, MealPlanLibrary library, bool all = false,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.ListProposalsAsync(household.HouseholdId, all, ct);
    }

    [McpServerTool(Name = "accept_proposed_meals", Title = "Accepter des repas et séances proposés")]
    [Description("À la demande de l'utilisateur seulement : accepte des repas (mealIds) et des séances (sessionIds) d'une proposition ; " +
        "sans aucun id, tout ce qui attend encore. Chaque repas entre dans le plan et remplace le repas prévu à son moment ; chaque séance " +
        "entre dans le plan à côté des autres.")]
    public static async Task<MealProposalDto> AcceptProposedMeals(IHttpContextAccessor accessor, MealPlanLibrary library, Guid proposalId,
        Guid[]? mealIds = null, Guid[]? sessionIds = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.DecideAsync(household.HouseholdId, proposalId, true,
            new ProposalDecisionRequest(mealIds?.ToList(), null, sessionIds?.ToList()), ct)).OrNotFound("Proposition");
    }

    [McpServerTool(Name = "refuse_proposed_meals", Title = "Refuser des repas et séances proposés")]
    [Description("À la demande de l'utilisateur seulement : refuse des repas (mealIds) et des séances (sessionIds) d'une proposition ; " +
        "sans aucun id, tout ce qui attend encore ; avec sa raison si elle est donnée. Le repas prévu à ce moment reste.")]
    public static async Task<MealProposalDto> RefuseProposedMeals(IHttpContextAccessor accessor, MealPlanLibrary library, Guid proposalId,
        Guid[]? mealIds = null, string? reason = null, Guid[]? sessionIds = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.DecideAsync(household.HouseholdId, proposalId, false,
            AssistantRequest.Validated(new ProposalDecisionRequest(mealIds?.ToList(), reason, sessionIds?.ToList())), ct)).OrNotFound("Proposition");
    }

    [McpServerTool(Name = "update_planned_meal", Title = "Modifier un repas du semainier")]
    [Description("À la demande de l'utilisateur seulement : remplace un repas du plan, ou un repas proposé encore en attente, par la " +
        "fiche donnée (tous les champs ; relisez-le d'abord avec get_planned_meals). Un plat déjà présent se renvoie avec son dishId " +
        "et sa share, sans name ni ingredients s'il ne change pas. Un repas du plan déplacé sur un moment déjà pris échange sa place avec l'autre repas. Pour de nouveaux repas, " +
        "proposez-les avec propose_meals. " + MealHelp)]
    public static async Task<PlannedMealDto> UpdatePlannedMeal(IHttpContextAccessor accessor, MealPlanLibrary library, Guid mealId,
        DateOnly date, string? moment = null, TimeOnly? start = null, int? durationMinutes = null, string? place = null,
        Guid[]? profileIds = null, bool nothing = false, string? nothingNote = null, string? note = null, MealElementInput[]? elements = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new PlannedMealRequest(date, moment, start, durationMinutes, place, profileIds?.ToList(),
            nothing, nothingNote, note, elements?.ToList()));
        return (await library.UpdateAsync(household.HouseholdId, mealId, request, ct)).OrNotFound("Repas");
    }

    // Sport sessions (ADR 0036)

    public const string SessionHelp = "Une séance prévue (profil principal) : date (AAAA-MM-JJ), start (HH:mm, par pas de 15 minutes, entre " +
        "06:00 et 21:00), durationMinutes (approximative, 15 au moins, par pas de 15 ; défaut : celle de la séance type, sinon 60), et soit " +
        "sport (code de get_sport_catalog : running, cycling, crossfit, strength, swimming… ; la marche ne se planifie pas, c'est un « en " +
        "plus »), soit templateId (une séance type, list_sport_templates : son sport, sa durée et sa distance sont recopiés puis modifiables), " +
        "soit routineId (une routine du profil, list_routines : sport « Renforcement » par défaut, faite en passage de routine) ; " +
        "distanceKm facultative pour un sport à distance, note facultative, remindMinutesBefore (« Me prévenir » : 0 à l'heure, 15 ou 60 " +
        "minutes avant, vide = rien). Plusieurs séances le même jour sont permises.";

    [McpServerTool(Name = "get_planned_sessions", ReadOnly = true, Title = "Séances du semainier")]
    [Description("Les séances de sport du semainier entre deux dates (62 jours au plus), avec leur état : planned (à faire), done (doneBy : " +
        "garmin ou session quand une séance faite du même jour l'a validée, avec doneSession, la séance réellement faite, qui prend le dessus ; " +
        "routine pour un passage terminé ; hand pour « Faite » à la main), tovalidate (jour passé sans rien), notdone (avec notDoneReason), " +
        "pending (proposée, en attente) ; mealOverlaps liste les repas du plan qui chevauchent la séance. decided = true ajoute les séances " +
        "proposées refusées ou expirées. workday donne le statut du jour du profil (office, remote, travel, off ; absent = rien de " +
        "noté) : une séance « Vélo taf » un jour sans bureau reste prévue tant que vous ne l'avez pas retirée avec l'accord de l'utilisateur. " +
        "Lisez les semaines passées (prévu / fait, raisons) avant de proposer pour ne pas surcharger.")]
    public static async Task<List<PlannedSessionDto>> GetPlannedSessions(IHttpContextAccessor accessor, SessionPlanLibrary library,
        DateOnly from, DateOnly to, bool decided = false, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.ListAsync(household.HouseholdId, from, to, decided, ct);
    }

    [McpServerTool(Name = "get_sport_planner_week", ReadOnly = true, Title = "Sport de la semaine du semainier")]
    [Description("Le sport d'une semaine du semainier (day = un jour de la semaine) : chaque objectif avec achieved (séances réellement " +
        "faites), planned (séances du plan encore à faire) et proposed (séances proposées en attente) ; les séances faites qui ne valident " +
        "aucune séance prévue (marche, sortie non prévue) ; les jours encore gênés après une séance (« Suites de la séance », zones et " +
        "intensité). Les routines ne comptent dans aucun objectif.")]
    public static async Task<PlannerSportWeekDto> GetSportPlannerWeek(IHttpContextAccessor accessor, SessionPlanLibrary library, DateOnly day,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.WeekAsync(household.HouseholdId, day, ct);
    }

    [McpServerTool(Name = "propose_sport_sessions", Title = "Proposer des séances de sport")]
    [Description("Propose des séances de sport sur les jours demandés (et, si besoin, des repas déplacés après une séance) ; rien ne change " +
        "dans le plan tant que l'utilisateur n'a pas accepté, séance par séance. Avant de proposer, lisez : get_sport_guidelines (consignes), " +
        "list_weekly_goals et get_sport_planner_week (fait / prévu / proposé), get_planned_sessions des semaines passées (prévu / fait, " +
        "séances pas faites et leurs raisons : ne surchargez pas, toutes les routines ne sont pas à placer), les séances faites récentes et " +
        "leurs « Suites » (list_sport_sessions, get_sport_session), les statuts du jour (get_workdays : pas de trajet à vélo vers le " +
        "travail un jour en télétravail, en déplacement ou en congé), get_sleep_and_recovery (sommeil, VFC, Body Battery : pas de semaine " +
        "allégée automatique, tenez compte de la récupération), les muscles des exercices des routines (list_routines, get_exercise) pour ne " +
        "pas charger deux fois les mêmes zones, les repas du plan (le repas se place juste après la séance, jamais avant) et Google Agenda. " +
        "L'appli ne vérifie pas ces règles : expliquez vos choix et dites quand vous vous écartez d'une consigne. Une nouvelle proposition " +
        "fait expirer les séances encore en attente des mêmes jours. " + SessionHelp)]
    public static async Task<MealProposalDto> ProposeSportSessions(IHttpContextAccessor accessor, MealPlanLibrary library,
        [Description("Explication courte affichée en bandeau : la logique de la semaine, la récupération, les consignes suivies ou non.")] string explanation,
        [Description("Les séances proposées.")] PlannedSessionRequest[] sessions,
        [Description("Facultatif : des repas proposés en même temps (un repas déplacé après une séance). " + MealHelp)] PlannedMealRequest[]? meals = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        foreach (var session in sessions) AssistantRequest.Validated(session);
        foreach (var meal in meals ?? []) AssistantRequest.Validated(meal);
        return await library.ProposeAsync(household.HouseholdId,
            AssistantRequest.Validated(new MealProposalRequest(explanation, meals?.ToList(), sessions.ToList())), ct);
    }

    [McpServerTool(Name = "plan_sport_session", Title = "Ajouter une séance au semainier")]
    [Description("À la demande explicite de l'utilisateur seulement (« mets-moi un footing jeudi à 7 h ») : ajoute directement une séance " +
        "au plan. Pour organiser la semaine, proposez plutôt avec propose_sport_sessions. " + SessionHelp)]
    public static async Task<PlannedSessionDto> PlanSportSession(IHttpContextAccessor accessor, SessionPlanLibrary library, DateOnly date,
        TimeOnly start, int? durationMinutes = null, string? sport = null, Guid? templateId = null, Guid? routineId = null,
        decimal? distanceKm = null, string? note = null, int? remindMinutesBefore = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.CreateAsync(household.HouseholdId, AssistantRequest.Validated(new PlannedSessionRequest(date, start,
            durationMinutes, sport, templateId, routineId, distanceKm, note, remindMinutesBefore)), ct);
    }

    [McpServerTool(Name = "update_planned_session", Title = "Modifier une séance du semainier")]
    [Description("À la demande de l'utilisateur seulement : remplace une séance du plan, ou une séance proposée encore en attente, par la " +
        "fiche donnée (tous les champs ; relisez-la d'abord avec get_planned_sessions). " + SessionHelp)]
    public static async Task<PlannedSessionDto> UpdatePlannedSession(IHttpContextAccessor accessor, SessionPlanLibrary library, Guid sessionId,
        DateOnly date, TimeOnly start, int? durationMinutes = null, string? sport = null, Guid? templateId = null, Guid? routineId = null,
        decimal? distanceKm = null, string? note = null, int? remindMinutesBefore = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.UpdateAsync(household.HouseholdId, sessionId, AssistantRequest.Validated(new PlannedSessionRequest(date, start,
            durationMinutes, sport, templateId, routineId, distanceKm, note, remindMinutesBefore)), ct)).OrNotFound("Séance prévue");
    }

    [McpServerTool(Name = "delete_planned_session", Destructive = true, Title = "Retirer une séance du semainier")]
    [Description("À la demande de l'utilisateur seulement : retire une séance du plan. Une séance faite créée par « Faite » reste dans le " +
        "Sport. Une séance proposée se refuse (refuse_proposed_meals), elle ne se retire pas.")]
    public static async Task<string> DeletePlannedSession(IHttpContextAccessor accessor, SessionPlanLibrary library, Guid sessionId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        if (!await library.DeleteAsync(household.HouseholdId, sessionId, ct)) throw AssistantRequest.NotFound("Séance prévue");
        return "Séance retirée du semainier.";
    }

    [McpServerTool(Name = "mark_planned_session_done", Title = "Marquer une séance prévue faite")]
    [Description("À la demande de l'utilisateur seulement, pour une séance du plan d'aujourd'hui ou d'un jour passé que la montre n'a pas " +
        "vue : la marque faite et crée la séance réalisée dans le Sport avec les valeurs prévues (ou start, durationMinutes, sport, " +
        "distanceKm donnés) ; rien n'est créé pour une routine ni quand une séance faite la valide déjà.")]
    public static async Task<PlannedSessionDto> MarkPlannedSessionDone(IHttpContextAccessor accessor, SessionPlanLibrary library, Guid sessionId,
        TimeOnly? start = null, int? durationMinutes = null, string? sport = null, decimal? distanceKm = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.MarkDoneAsync(household.HouseholdId, sessionId,
            AssistantRequest.Validated(new SessionDoneRequest(start, durationMinutes, sport, distanceKm)), ct)).OrNotFound("Séance prévue");
    }

    [McpServerTool(Name = "mark_planned_session_not_done", Title = "Marquer une séance prévue pas faite")]
    [Description("À la demande de l'utilisateur seulement : marque une séance du plan « pas faite », avec sa raison si elle est donnée " +
        "(fatigue, gêne, imprévu) ; vous la relirez avant de proposer les semaines suivantes.")]
    public static async Task<PlannedSessionDto> MarkPlannedSessionNotDone(IHttpContextAccessor accessor, SessionPlanLibrary library,
        Guid sessionId, string? reason = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.MarkNotDoneAsync(household.HouseholdId, sessionId,
            AssistantRequest.Validated(new SessionNotDoneRequest(reason)).Reason, ct)).OrNotFound("Séance prévue");
    }

    [McpServerTool(Name = "reset_planned_session", Title = "Annuler « faite » ou « pas faite »")]
    [Description("À la demande de l'utilisateur seulement : oublie « faite » ou « pas faite » posé à la main ; Garmin et la routine " +
        "décident de nouveau. Une séance réalisée créée par « Faite » reste dans le Sport (delete_sport_session si l'utilisateur le veut).")]
    public static async Task<PlannedSessionDto> ResetPlannedSession(IHttpContextAccessor accessor, SessionPlanLibrary library, Guid sessionId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.ClearOutcomeAsync(household.HouseholdId, sessionId, ct)).OrNotFound("Séance prévue");
    }
}
