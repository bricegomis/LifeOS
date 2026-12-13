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
        "nothingNote « au restaurant »), soit elements. Un élément : kind recipe (recipeId, une recette de la bibliothèque, search_recipes), " +
        "food (foodId, search_foods), text (text : « omelette ») ou choose (« À choisir » : role obligatoire, text = indication facultative " +
        "« un légume du frigo ») ; role facultatif parmi protein, starch, vegetable, fat, seasoning, sweet ; ready = true pour « Déjà prêt » " +
        "(seulement à réchauffer ou sortir : batch, restes) avec readyNote (« batch du dimanche », « reste de lundi soir »). " +
        "Pas de portions : adaptez les quantités dans la conversation avec le coefficient de portion des profils présents.";

    [McpServerTool(Name = "get_planned_meals", ReadOnly = true, Title = "Repas du semainier")]
    [Description("Les repas du semainier entre deux dates (62 jours au plus) : ceux du plan (state planned) et les repas proposés qui " +
        "attendent une réponse (pending), avec leurs éléments (nom de la recette ou de l'aliment tel qu'il était à la planification). " +
        "decided = true ajoute les repas proposés refusés (avec la raison donnée) ou expirés. Lisez les semaines passées pour varier.")]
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

    [McpServerTool(Name = "propose_meals", Title = "Proposer des repas")]
    [Description("Propose des repas sur les jours demandés ; rien ne change dans le plan tant que l'utilisateur n'a pas accepté, repas par " +
        "repas, sur la page Semainier ou en vous le demandant. Avant de proposer : lisez get_food_needs, get_planner_rules, les repas des " +
        "semaines passées (get_planned_meals), les recettes et leurs avis, et Google Agenda (présence des enfants, télétravail, vacances, " +
        "sorties) ; demandez à l'utilisateur ce qu'il reste au frigo et au congélateur. Ne proposez rien sur un moment marqué « Rien à " +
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

    [McpServerTool(Name = "list_meal_proposals", ReadOnly = true, Title = "Propositions de repas")]
    [Description("Les propositions de repas qui ont encore un repas en attente, avec chaque repas et son état (pending, planned une fois " +
        "accepté, refused avec la raison, expired) ; all = true pour les 20 dernières propositions, décidées comprises.")]
    public static async Task<List<MealProposalDto>> ListMealProposals(IHttpContextAccessor accessor, MealPlanLibrary library, bool all = false,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.ListProposalsAsync(household.HouseholdId, all, ct);
    }

    [McpServerTool(Name = "accept_proposed_meals", Title = "Accepter des repas proposés")]
    [Description("À la demande de l'utilisateur seulement : accepte des repas d'une proposition (mealIds ; vide = tous ceux en attente). " +
        "Chacun entre dans le plan et remplace le repas prévu à son moment.")]
    public static async Task<MealProposalDto> AcceptProposedMeals(IHttpContextAccessor accessor, MealPlanLibrary library, Guid proposalId,
        Guid[]? mealIds = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.DecideAsync(household.HouseholdId, proposalId, true, new ProposalDecisionRequest(mealIds?.ToList()), ct))
            .OrNotFound("Proposition");
    }

    [McpServerTool(Name = "refuse_proposed_meals", Title = "Refuser des repas proposés")]
    [Description("À la demande de l'utilisateur seulement : refuse des repas d'une proposition (mealIds ; vide = tous ceux en attente), " +
        "avec sa raison si elle est donnée. Le repas prévu à ce moment reste.")]
    public static async Task<MealProposalDto> RefuseProposedMeals(IHttpContextAccessor accessor, MealPlanLibrary library, Guid proposalId,
        Guid[]? mealIds = null, string? reason = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.DecideAsync(household.HouseholdId, proposalId, false,
            AssistantRequest.Validated(new ProposalDecisionRequest(mealIds?.ToList(), reason)), ct)).OrNotFound("Proposition");
    }

    [McpServerTool(Name = "update_planned_meal", Title = "Modifier un repas du semainier")]
    [Description("À la demande de l'utilisateur seulement : remplace un repas du plan, ou un repas proposé encore en attente, par la " +
        "fiche donnée (tous les champs ; relisez-le d'abord avec get_planned_meals). Un élément dont la recette ou l'aliment reste garde " +
        "son snapshot. Un repas du plan déplacé sur un moment déjà pris échange sa place avec l'autre repas. Pour de nouveaux repas, " +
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
}
