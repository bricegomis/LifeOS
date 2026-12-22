using System.ComponentModel;
using LifeOS.Api.Assistant;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Sports;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LifeOS.Api.Sports;

/// <summary>Weekly goals and daily challenges for the assistant (ADR 0013).</summary>
[McpServerToolType]
public sealed class SportHabitAssistantTools
{
    private const string GoalHelp =
        "Forme (kind) : template (séances d'une séance type, templateId obligatoire), sport (séances d'un sport, sport " +
        "obligatoire), sessions (nombre de séances, tous sports) ou volume (unit obligatoire : kcal, km ou hours ; sport facultatif, " +
        "seul ce sport compte alors, par exemple running 30 km sans la marche ni le vélo). target : nombre de séances par semaine " +
        "(entier 1 à 21) ou volume visé. Un volume peut progresser de growthPercent % par semaine (0 à 20) à partir de la semaine de " +
        "growthFrom, dont la cible est target (30 km, +5 % : 31,5 puis 33,1 km) ; pas de semaine allégée automatique. Les routines ne " +
        "comptent dans aucun objectif. Ce qui ne se compte pas va dans les consignes (set_sport_guidelines).";
    private const string GrowthHelp = "Volume seulement : hausse de la cible en % par semaine (0 ou omis = cible fixe).";
    private const string GrowthFromHelp = "Un jour de la semaine dont la cible est target (aaaa-MM-jj) ; la semaine en cours si omis.";
    private const string ExcludedHelp = "Sports exclus d'un objectif global (sessions ou volume), par exemple [\"walking\"] pour ne pas compter la marche.";

    [McpServerTool(Name = "list_weekly_goals", ReadOnly = true, Title = "Objectifs de la semaine")]
    [Description("Liste les objectifs en cours d'un profil. Pour leur avancement, utilisez get_sport_weeks.")]
    public static async Task<List<WeeklyGoalDto>> ListWeeklyGoals(IHttpContextAccessor accessor, WeeklyGoalLibrary goals,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await goals.ListActiveAsync(household.HouseholdId, profileId, ct);
    }

    [McpServerTool(Name = "create_weekly_goal", Title = "Créer un objectif")]
    [Description("Crée un objectif de la semaine, compté à partir de la semaine en cours. " + GoalHelp + " " + SportAssistantTools.SportHelp)]
    public static async Task<WeeklyGoalDto> CreateWeeklyGoal(IHttpContextAccessor accessor, WeeklyGoalLibrary goals,
        string kind, decimal target, Guid? templateId = null, string? sport = null, string? unit = null,
        [Description(ExcludedHelp)] List<string>? excludedSports = null,
        [Description(GrowthHelp)] decimal? growthPercent = null, [Description(GrowthFromHelp)] DateOnly? growthFrom = null,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await goals.CreateAsync(household.HouseholdId, AssistantRequest.Validated(
            new WeeklyGoalRequest(profileId, kind, templateId, sport, unit, target, excludedSports, growthPercent, growthFrom)), ct);
    }

    [McpServerTool(Name = "change_weekly_goal", Idempotent = true, Title = "Modifier un objectif")]
    [Description("Modifie un objectif à partir de la semaine en cours ; les semaines passées gardent l'objectif d'alors " +
        "(l'identifiant renvoyé peut changer). " + GoalHelp)]
    public static async Task<WeeklyGoalDto> ChangeWeeklyGoal(IHttpContextAccessor accessor, WeeklyGoalLibrary goals,
        Guid goalId, string kind, decimal target, Guid? templateId = null, string? sport = null, string? unit = null,
        [Description(ExcludedHelp)] List<string>? excludedSports = null,
        [Description(GrowthHelp)] decimal? growthPercent = null, [Description(GrowthFromHelp)] DateOnly? growthFrom = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(
            new WeeklyGoalRequest(null, kind, templateId, sport, unit, target, excludedSports, growthPercent, growthFrom));
        return (await goals.ChangeAsync(household.HouseholdId, goalId, request, ct)).OrNotFound("Objectif");
    }

    [McpServerTool(Name = "get_sport_guidelines", ReadOnly = true, Title = "Consignes du sport")]
    [Description("Lit les consignes pour Claude d'un profil (texte libre : repos, séances qui ne vont pas ensemble, habitudes, " +
        "« jambes jamais à moins de 48 h d'un footing »), avec qui les a modifiées (user ou assistant) et quand. Lisez-les avec les " +
        "objectifs (list_weekly_goals, get_sport_weeks), les séances faites et leurs suites, et le sommeil et la récupération avant " +
        "de proposer des séances ; l'appli ne les vérifie pas, dites quand vous vous en écartez.")]
    public static async Task<SportGuidelinesDto> GetSportGuidelines(IHttpContextAccessor accessor, SportGuidelinesLibrary guidelines,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await guidelines.GetAsync(household.HouseholdId, profileId, ct);
    }

    [McpServerTool(Name = "set_sport_guidelines", Idempotent = true, Title = "Écrire les consignes du sport")]
    [Description("Remplace tout le texte des consignes pour Claude d'un profil (4000 caractères), à la demande de l'utilisateur : " +
        "relisez-les avec get_sport_guidelines et renvoyez le texte complet modifié. Les chiffres vont dans les objectifs, pas ici.")]
    public static async Task<SportGuidelinesDto> SetSportGuidelines(IHttpContextAccessor accessor, SportGuidelinesLibrary guidelines,
        [Description("Texte complet des consignes, une par ligne.")] string text,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        AssistantRequest.Validated(new SportGuidelinesRequest(profileId, text));
        return await guidelines.WriteAsync(household.HouseholdId, profileId, text, SportGuidelines.ByAssistant, ct);
    }

    [McpServerTool(Name = "stop_weekly_goal", Destructive = true, Title = "Arrêter un objectif")]
    [Description("Arrête un objectif : il compte encore cette semaine et disparaît des suivantes (un objectif créé cette semaine est supprimé).")]
    public static async Task<string> StopWeeklyGoal(IHttpContextAccessor accessor, WeeklyGoalLibrary goals, Guid goalId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        if (!await goals.StopAsync(household.HouseholdId, goalId, ct)) throw AssistantRequest.NotFound("Objectif");
        return "Objectif arrêté.";
    }

    [McpServerTool(Name = "list_daily_challenges", ReadOnly = true, Title = "Défis du jour")]
    [Description("Défis du jour d'un profil avec le total du jour, la cible, la série en cours, le record, les jokers restants " +
        "cette semaine, les totaux et le prochain palier. Un jour manqué consomme un joker de sa semaine s'il en reste. week : le niveau " +
        "de la semaine (total demandé du lundi au dimanche), les niveaux gagnés et proposedTarget, le niveau suivant à proposer. " +
        "pausedSince : défis en pause, rien n'est compté.")]
    public static async Task<IReadOnlyList<ChallengeReportDto>> ListDailyChallenges(IHttpContextAccessor accessor, SportProfiles profiles,
        SportReadContract contract,
        [Description("Semaines de calendrier jour par jour à joindre (0 à 53).")] int calendarWeeks = 0,
        bool includeStopped = false,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var profile = await profiles.ResolveAsync(household.HouseholdId, profileId, ct);
        return await contract.ChallengesAsync(household.HouseholdId, profile, calendarWeeks, includeStopped, ct);
    }

    [McpServerTool(Name = "create_daily_challenge", Title = "Créer un défi")]
    [Description("Crée un défi quotidien qui démarre aujourd'hui, par exemple « Pompes », reps, 100 par jour, 1 joker par semaine.")]
    public static async Task<DailyChallengeDto> CreateDailyChallenge(IHttpContextAccessor accessor, DailyChallengeLibrary challenges,
        string name,
        [Description("reps (répétitions) ou minutes.")] string unit,
        [Description("Cible par jour.")] int dailyTarget,
        [Description("Jours manqués tolérés par semaine sans casser la série (0 à 2).")] int jokersPerWeek = 0,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await challenges.CreateAsync(household.HouseholdId,
            AssistantRequest.Validated(new DailyChallengeRequest(profileId, name, unit, dailyTarget, jokersPerWeek)), ct);
    }

    [McpServerTool(Name = "update_daily_challenge", Idempotent = true, Title = "Modifier un défi")]
    [Description("Renomme un défi ; une nouvelle cible ou un nouveau nombre de jokers vaut à partir d'aujourd'hui. L'unité ne change pas.")]
    public static async Task<DailyChallengeDto> UpdateDailyChallenge(IHttpContextAccessor accessor, DailyChallengeLibrary challenges,
        Guid challengeId, string name, [Description("Unité actuelle du défi (reps ou minutes).")] string unit, int dailyTarget,
        int jokersPerWeek, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new DailyChallengeRequest(null, name, unit, dailyTarget, jokersPerWeek));
        return (await challenges.UpdateAsync(household.HouseholdId, challengeId, request, ct)).OrNotFound("Défi");
    }

    [McpServerTool(Name = "set_challenge_levels", Idempotent = true, Title = "Niveaux d'un défi")]
    [Description("Remplace les niveaux d'un défi : des totaux par semaine, du plus petit au plus grand (35, 45, 55). Le premier niveau vaut " +
        "dès cette semaine, et la cible du jour devient le septième du niveau. Une liste vide retire les niveaux.")]
    public static async Task<ChallengeReportDto> SetChallengeLevels(IHttpContextAccessor accessor, DailyChallengeLibrary challenges,
        Guid challengeId, [Description("Totaux par semaine, 12 au plus.")] int[] levels, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new ChallengeLevelsRequest(levels));
        return (await challenges.SetLevelsAsync(household.HouseholdId, challengeId, request.Levels, ct)).OrNotFound("Défi");
    }

    [McpServerTool(Name = "change_challenge_level", Idempotent = true, Title = "Changer de niveau")]
    [Description("Passe un défi à un autre niveau de sa liste, plus haut ou plus bas, à la demande de l'utilisateur. Vaut dès cette semaine, " +
        "ou lundi prochain pour un niveau plus haut quand la semaine est déjà réussie. La cible du jour suit.")]
    public static async Task<ChallengeReportDto> ChangeChallengeLevel(IHttpContextAccessor accessor, DailyChallengeLibrary challenges,
        Guid challengeId, [Description("Total par semaine du niveau voulu.")] int target, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new ChallengeLevelRequest(target));
        return (await challenges.ChangeLevelAsync(household.HouseholdId, challengeId, request.Target, ct)).OrNotFound("Défi");
    }

    [McpServerTool(Name = "pause_daily_challenges", Idempotent = true, Title = "Mettre les défis en pause")]
    [Description("Met en pause tous les défis d'un profil dès aujourd'hui (douleur, maladie, voyage) : ni série cassée, ni joker utilisé, ni " +
        "rappel, niveaux gardés. Seulement à la demande de l'utilisateur.")]
    public static async Task<string> PauseDailyChallenges(IHttpContextAccessor accessor, SportProfiles profiles, DailyChallengeLibrary challenges,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        await challenges.PauseAsync(household.HouseholdId, await profiles.ResolveAsync(household.HouseholdId, profileId, ct), ct);
        return "Défis en pause.";
    }

    [McpServerTool(Name = "resume_daily_challenges", Idempotent = true, Title = "Reprendre les défis")]
    [Description("Reprend les défis d'un profil dès aujourd'hui, au même niveau. Pour repartir plus bas, utilisez ensuite change_challenge_level.")]
    public static async Task<string> ResumeDailyChallenges(IHttpContextAccessor accessor, SportProfiles profiles, DailyChallengeLibrary challenges,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        await challenges.ResumeAsync(household.HouseholdId, await profiles.ResolveAsync(household.HouseholdId, profileId, ct), ct);
        return "Défis repris.";
    }

    [McpServerTool(Name = "stop_daily_challenge", Destructive = true, Title = "Arrêter un défi")]
    [Description("Arrête un défi après aujourd'hui ; son historique est conservé. Demandez confirmation avant.")]
    public static async Task<string> StopDailyChallenge(IHttpContextAccessor accessor, DailyChallengeLibrary challenges,
        Guid challengeId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        if (!await challenges.StopAsync(household.HouseholdId, challengeId, ct)) throw AssistantRequest.NotFound("Défi");
        return "Défi arrêté.";
    }

    [McpServerTool(Name = "add_challenge_entry", Title = "Ajouter une série")]
    [Description("Ajoute une série à un défi (« j'ai fait 30 pompes ») et renvoie l'état du défi : total du jour, série, palier.")]
    public static async Task<ChallengeReportDto> AddChallengeEntry(IHttpContextAccessor accessor, DailyChallengeLibrary challenges,
        Guid challengeId,
        [Description("Répétitions ou minutes faites (1 à 10000).")] int quantity,
        [Description("Jour de la série (aaaa-MM-jj) ; aujourd'hui si omis, jamais dans le futur.")] DateOnly? date = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new ChallengeEntryRequest(quantity, date));
        return (await challenges.LogAsync(household.HouseholdId, challengeId, request, ct)).OrNotFound("Défi");
    }

    [McpServerTool(Name = "remove_challenge_entry", Destructive = true, Title = "Retirer une série")]
    [Description("Retire une série mal saisie (identifiant dans todayEntries de list_daily_challenges).")]
    public static async Task<ChallengeReportDto> RemoveChallengeEntry(IHttpContextAccessor accessor, DailyChallengeLibrary challenges,
        Guid challengeId, Guid entryId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await challenges.RemoveEntryAsync(household.HouseholdId, challengeId, entryId, ct)).OrNotFound("Série");
    }
}
