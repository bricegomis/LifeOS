using System.ComponentModel;
using LifeOS.Api.Assistant;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Sports;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LifeOS.Api.Sports;

/// <summary>
/// Sport tools for the assistant (ADR 0011, ADR 0013): templates, logged sessions and the week
/// report, through the same libraries and contract as the endpoints.
/// </summary>
[McpServerToolType]
public sealed class SportAssistantTools
{
    public const string SportHelp =
        "Sports (code obligatoire) : running (Course), walking (Marche), hiking (Randonnée), cycling (Vélo), " +
        "swimming (Natation), strength (Musculation), crossfit (Crossfit), bodyweight (Renforcement), mobility (Mobilité), " +
        "team_sport (Sport collectif), racket (Sport de raquette), other (Autre). Une distance n'est acceptée que pour " +
        "running, walking, hiking, cycling et swimming.";

    public const string ProfileHelp = "Profil concerné (get_household) ; le profil principal du foyer si omis.";

    [McpServerTool(Name = "get_sport_catalog", ReadOnly = true, Title = "Sports")]
    [Description("Liste les sports possibles et la date du jour du module Sport (Europe/Paris).")]
    public static SportCatalogDto GetSportCatalog(SportReadContract contract) => SportOverviewEndpoints.Catalog(contract.Today());

    [McpServerTool(Name = "list_sport_templates", ReadOnly = true, Title = "Séances types")]
    [Description("Liste les séances types du foyer (archivées comprises si demandé). Une séance type propose des valeurs " +
        "recopiées dans une séance réalisée.")]
    public static async Task<List<SportTemplateDto>> ListSportTemplates(IHttpContextAccessor accessor, SportTemplateLibrary templates,
        bool includeArchived = false, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await templates.ListAsync(household.HouseholdId, includeArchived, ct);
    }

    [McpServerTool(Name = "create_sport_template", Title = "Créer une séance type")]
    [Description("Crée une séance type du foyer. " + SportHelp + " Les calories sont celles que l'utilisateur donne ; " +
        "ne les calculez pas vous-même sans son accord.")]
    public static async Task<SportTemplateDto> CreateSportTemplate(IHttpContextAccessor accessor, SportTemplateLibrary templates,
        [Description("Nom, par exemple « Footing 45 min ».")] string name,
        string sport,
        [Description("Durée en minutes (1 à 1440).")] int durationMinutes,
        [Description("Calories proposées pour une séance (kcal).")] int calories,
        [Description("Distance en km, seulement pour un sport d'endurance.")] decimal? distanceKm = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new SportTemplateRequest(name, sport, durationMinutes, distanceKm, calories));
        return await templates.CreateAsync(household.HouseholdId, request, ct);
    }

    [McpServerTool(Name = "update_sport_template", Idempotent = true, Title = "Modifier une séance type")]
    [Description("Remplace toute une séance type (un champ omis devient vide). Les séances déjà enregistrées ne changent pas. " + SportHelp)]
    public static async Task<SportTemplateDto> UpdateSportTemplate(IHttpContextAccessor accessor, SportTemplateLibrary templates,
        Guid templateId, string name, string sport, int durationMinutes, int calories, decimal? distanceKm = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new SportTemplateRequest(name, sport, durationMinutes, distanceKm, calories));
        return (await templates.UpdateAsync(household.HouseholdId, templateId, request, ct)).OrNotFound("Séance type");
    }

    [McpServerTool(Name = "archive_sport_template", Destructive = true, Title = "Archiver une séance type")]
    [Description("Archive une séance type : elle n'est plus proposée, les séances passées gardent son nom.")]
    public static async Task<string> ArchiveSportTemplate(IHttpContextAccessor accessor, SportTemplateLibrary templates,
        Guid templateId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        if (!await templates.ArchiveAsync(household.HouseholdId, templateId, ct)) throw AssistantRequest.NotFound("Séance type");
        return "Séance type archivée.";
    }

    [McpServerTool(Name = "list_sport_sessions", ReadOnly = true, Title = "Séances réalisées")]
    [Description("Liste les séances réalisées d'un profil entre deux dates incluses (aaaa-MM-jj), les plus récentes d'abord.")]
    public static async Task<List<SportSessionDto>> ListSportSessions(IHttpContextAccessor accessor, SportSessionLibrary sessions,
        DateOnly from, DateOnly to, [Description(ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await sessions.ListAsync(household.HouseholdId, profileId, from, to, ct);
    }

    [McpServerTool(Name = "log_sport_session", Title = "Enregistrer une séance")]
    [Description("Enregistre une séance réalisée à la main (jamais dans le futur), avec son heure de début et de fin " +
        "(heure de Paris). Les séances de la montre arrivent seules par l'import Garmin : n'en créez pas en double. " +
        "Partant d'une séance type, recopiez ses valeurs et passez templateId pour qu'elle compte dans les objectifs par " +
        "séance type. Calories : celles que l'utilisateur donne ; inconnues, laissez vide (le total de la semaine sera " +
        "partiel), ne les inventez pas. " + SportHelp)]
    public static async Task<SportSessionDto> LogSportSession(IHttpContextAccessor accessor, SportSessionLibrary sessions,
        string sport,
        [Description("Heure de début (HH:mm, heure de Paris).")] TimeOnly startTime,
        [Description("Heure de fin (HH:mm) ; avant le début, elle tombe le lendemain.")] TimeOnly endTime,
        [Description("Jour du début (aaaa-MM-jj) ; aujourd'hui si omis.")] DateOnly? date = null,
        [Description("Durée active en minutes ; fin moins début si omise.")] int? durationMinutes = null,
        Guid? templateId = null,
        [Description("Distance en km, sports d'endurance seulement.")] decimal? distanceKm = null,
        [Description("Calories dépensées (kcal), si connues.")] int? calories = null,
        [Description(EffortHelp)] int? effort = null,
        [Description(FeelHelp)] string? feel = null,
        [Description("Fréquence cardiaque moyenne (bpm).")] int? averageHeartRate = null,
        [Description("Fréquence cardiaque maximale (bpm).")] int? maxHeartRate = null,
        [Description("Texte libre : exercices, séries, charges, WOD, score.")] string? notes = null,
        [Description(ProfileHelp)] Guid? profileId = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new SportSessionRequest(profileId, date, startTime, endTime, sport, templateId,
            durationMinutes, distanceKm, calories, effort, feel, averageHeartRate, maxHeartRate, notes));
        return await sessions.CreateAsync(household.HouseholdId, request, ct);
    }

    [McpServerTool(Name = "update_sport_session", Idempotent = true, Title = "Modifier une séance")]
    [Description("Remplace les valeurs d'une séance réalisée (un champ omis devient vide ; date et heures restent si omises). " +
        "Sur une séance Garmin, seuls le sport, la séance type et les notes changent : les valeurs de la montre restent " +
        "celles de Garmin, et un sport changé n'est plus écrasé. " + SportHelp)]
    public static async Task<SportSessionDto> UpdateSportSession(IHttpContextAccessor accessor, SportSessionLibrary sessions,
        Guid sessionId, string sport, DateOnly? date = null, TimeOnly? startTime = null, TimeOnly? endTime = null,
        int? durationMinutes = null, Guid? templateId = null, decimal? distanceKm = null, int? calories = null,
        [Description(EffortHelp)] int? effort = null, [Description(FeelHelp)] string? feel = null,
        int? averageHeartRate = null, int? maxHeartRate = null, string? notes = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new SportSessionRequest(null, date, startTime, endTime, sport, templateId,
            durationMinutes, distanceKm, calories, effort, feel, averageHeartRate, maxHeartRate, notes));
        return (await sessions.UpdateAsync(household.HouseholdId, sessionId, request, ct)).OrNotFound("Séance");
    }

    internal const string EffortHelp = "Effort perçu de 1 (très facile) à 10 (maximal).";
    internal const string FeelHelp = "Sensation : very_weak (très faible), weak, normal, strong ou very_strong (très forte).";

    [McpServerTool(Name = "delete_sport_session", Destructive = true, Title = "Supprimer une séance")]
    [Description("Supprime une séance réalisée. Demandez confirmation à l'utilisateur avant.")]
    public static async Task<string> DeleteSportSession(IHttpContextAccessor accessor, SportSessionLibrary sessions,
        Guid sessionId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        if (!await sessions.DeleteAsync(household.HouseholdId, sessionId, ct)) throw AssistantRequest.NotFound("Séance");
        return "Séance supprimée.";
    }

    [McpServerTool(Name = "set_sport_session_notes", Idempotent = true, Title = "Notes d'une séance")]
    [Description("Remplace les notes d'une séance réalisée (manuelle ou Garmin), sans toucher au reste. Texte vide pour les effacer.")]
    public static async Task<SportSessionDto> SetSportSessionNotes(IHttpContextAccessor accessor, SportSessionLibrary sessions,
        Guid sessionId, [Description("Notes, 4000 caractères au plus.")] string notes, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        AssistantRequest.Validated(new SportSessionNotesRequest(notes));
        return (await sessions.SetNotesAsync(household.HouseholdId, sessionId, notes, ct)).OrNotFound("Séance");
    }

    [McpServerTool(Name = "set_sport_session_loads", Idempotent = true, Title = "Charges et résultats d'une séance")]
    [Description("Remplace toutes les lignes de charges et résultats d'une séance réalisée (liste vide pour les retirer). Chaque ligne " +
        "pointe toujours un exercice de la bibliothèque (search_exercises, exercices du foyer ou partagés) : s'il manque, créez-le d'abord " +
        "avec create_exercise, jamais de ligne sans exercice. Charge (kg), séries, répétitions et note (« 3 tours en 12:30 ») sont " +
        "facultatives : notez ce que l'utilisateur donne, n'inventez rien. La réponse donne pour chaque ligne la dernière fois et l'écart de charge.")]
    public static async Task<SportSessionDto> SetSportSessionLoads(IHttpContextAccessor accessor, SportSessionLibrary sessions,
        Guid sessionId,
        [Description("Lignes dans l'ordre : exerciseId obligatoire, loadKg (0-1000), sets (1-50), reps (1-1000), note (200 caractères).")]
        List<SessionLoadRequest> loads,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new SessionLoadsRequest(loads));
        foreach (var line in request.Loads) AssistantRequest.Validated(line);
        return (await sessions.SetLoadsAsync(household.HouseholdId, sessionId, request.Loads, ct)).OrNotFound("Séance");
    }

    [McpServerTool(Name = "set_sport_session_wod", Idempotent = true, Title = "WOD d'une séance")]
    [Description("Écrit ou remplace le WOD d'une séance de CrossFit réalisée (un seul par séance), par exemple lu sur la photo du tableau " +
        "(get_sport_session_photo) : nom (« Fran »), format (fortime, amrap, emom, tabata, force ou other), time cap en minutes (la durée d'un " +
        "AMRAP), mouvements dans l'ordre et score. Chaque mouvement est un exercice de la bibliothèque (search_exercises, par nom ou " +
        "acronyme ; créez-le avec create_exercise s'il manque, jamais de mouvement sans exercice) avec ses répétitions telles qu'écrites au " +
        "tableau (« 21-15-9 »), une charge facultative et scaled = true si la version n'est pas Rx. Le score dépend du format et un champ " +
        "d'un autre format est refusé : fortime scoreSeconds ; amrap scoreRounds + scoreReps ; emom scoreRounds (minutes réussies) ; tabata " +
        "scoreReps (pire tour) ; force scoreLoadKg + scoreReps ; other scoreText. Notez ce que l'utilisateur donne, n'inventez ni score ni " +
        "charge. La réponse donne l'historique du même WOD et sa comparaison avec la dernière fois (comparable seulement si même format et " +
        "même Rx ou scaled).")]
    public static async Task<SportSessionDto> SetSportSessionWod(IHttpContextAccessor accessor, SportSessionLibrary sessions,
        Guid sessionId, string name, string format,
        [Description("Time cap en minutes (1-240).")] int? timeCapMinutes = null,
        [Description("Mouvements dans l'ordre : exerciseId obligatoire, reps (« 21-15-9 »), loadKg (0-1000), scaled.")]
        List<WodMovementRequest>? movements = null,
        [Description("For Time : le temps en secondes.")] int? scoreSeconds = null,
        [Description("AMRAP : tours complets ; EMOM : minutes réussies.")] int? scoreRounds = null,
        [Description("AMRAP : répétitions après les tours ; Tabata : pire tour ; Force : répétitions de la charge.")] int? scoreReps = null,
        [Description("Force : la charge la plus lourde en kg.")] decimal? scoreLoadKg = null,
        [Description("Autre format : le résultat en texte (200 caractères).")] string? scoreText = null,
        [Description("Note libre (500 caractères).")] string? note = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new SessionWodRequest(name, format, timeCapMinutes, scoreSeconds, scoreRounds, scoreReps,
            scoreLoadKg, scoreText, note, movements));
        foreach (var movement in request.Movements ?? []) AssistantRequest.Validated(movement);
        return (await sessions.SetWodAsync(household.HouseholdId, sessionId, request, ct)).OrNotFound("Séance");
    }

    [McpServerTool(Name = "clear_sport_session_wod", Destructive = true, Idempotent = true, Title = "Retirer le WOD d'une séance")]
    [Description("Retire le WOD d'une séance et ses mouvements ; la séance, ses photos, notes et charges restent.")]
    public static async Task<SportSessionDto> ClearSportSessionWod(IHttpContextAccessor accessor, SportSessionLibrary sessions,
        Guid sessionId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await sessions.ClearWodAsync(household.HouseholdId, sessionId, ct)).OrNotFound("Séance");
    }

    [McpServerTool(Name = "set_sport_session_aftermath", Idempotent = true, Title = "Suites d'une séance")]
    [Description("Note ou remplace la fiche « Suites de la séance » (une seule par séance, pas de journal quotidien) : courbatures ou " +
        "gêne après une séance. Zones : " + ZoneHelp + ". Servez-vous-en pour espacer les séances et placer le prochain WOD du même type.")]
    public static async Task<SportSessionDto> SetSportSessionAftermath(IHttpContextAccessor accessor, SportSessionLibrary sessions,
        Guid sessionId,
        [Description("Codes des zones qui ont tiré, au moins une.")] List<string> zones,
        [Description("Intensité maximale de la gêne, 1 à 10.")] int maxIntensity,
        [Description("Nombre de jours de gêne après la séance, 1 à 14.")] int days,
        [Description("La gêne a empêché de s'entraîner.")] bool preventedTraining = false,
        [Description("Note libre (500 caractères).")] string? note = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new SessionAftermathRequest(zones, maxIntensity, days, preventedTraining, note));
        return (await sessions.SetAftermathAsync(household.HouseholdId, sessionId, request, ct)).OrNotFound("Séance");
    }

    [McpServerTool(Name = "clear_sport_session_aftermath", Destructive = true, Idempotent = true, Title = "Retirer les suites d'une séance")]
    [Description("Retire la fiche « Suites de la séance » d'une séance.")]
    public static async Task<SportSessionDto> ClearSportSessionAftermath(IHttpContextAccessor accessor, SportSessionLibrary sessions,
        Guid sessionId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await sessions.ClearAftermathAsync(household.HouseholdId, sessionId, ct)).OrNotFound("Séance");
    }

    [McpServerTool(Name = "get_sport_session_photo", ReadOnly = true, Title = "Photo d'une séance")]
    [Description("Renvoie une photo d'une séance réalisée (le tableau du WOD, un chrono) pour la lire, par exemple pour en tirer les " +
        "charges et résultats à faire confirmer avant set_sport_session_loads. Identifiants des photos : get_sport_session.")]
    public static async Task<CallToolResult> GetSportSessionPhoto(IHttpContextAccessor accessor, SportSessionLibrary sessions,
        SportImageStorage storage, Guid sessionId, Guid photoId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var photo = (await sessions.PhotoAsync(household.HouseholdId, sessionId, photoId, ct)).OrNotFound("Photo de la séance");
        if (!storage.Exists(photo.ImagePath)) throw AssistantRequest.NotFound("Photo de la séance");
        await using var file = storage.OpenRead(photo.ImagePath);
        using var bytes = new MemoryStream();
        await file.CopyToAsync(bytes, ct);
        return new CallToolResult
        {
            Content = [new TextContentBlock { Text = $"Photo {photo.Id} de la séance {sessionId}." },
                ImageContentBlock.FromBytes(bytes.ToArray(), photo.ImageContentType)],
        };
    }

    /// <summary>The zones of <see cref="ExerciseCatalog.Zones"/>; <c>SportHelpTests</c> checks they agree.</summary>
    public const string ZoneHelp = "neck (Cou), shoulders (Épaules), chest (Pectoraux), upper_back (Haut du dos), lower_back (Lombaires), " +
        "abs (Abdominaux), obliques (Obliques), biceps (Biceps), triceps (Triceps), forearms (Avant-bras), hips (Hanches), glutes (Fessiers), " +
        "quadriceps (Quadriceps), hamstrings (Ischios), adductors (Adducteurs), calves (Mollets)";

    [McpServerTool(Name = "get_sport_weeks", ReadOnly = true, Title = "Bilan des semaines")]
    [Description("Bilan des dernières semaines (lundi à dimanche) d'un profil : séances, durée, distance, calories " +
        "(caloriesComplete faux si des séances n'ont pas de calories) et avancement de chaque objectif de la semaine (target : la cible " +
        "de cette semaine, qui monte chaque semaine pour un objectif en volume avec progression).")]
    public static async Task<IReadOnlyList<WeekReportDto>> GetSportWeeks(IHttpContextAccessor accessor, SportProfiles profiles,
        SportReadContract contract,
        [Description("Nombre de semaines, la semaine en cours comprise (1 à 104).")] int count = 1,
        [Description("Un jour de la dernière semaine voulue ; aujourd'hui si omis.")] DateOnly? until = null,
        [Description(ProfileHelp)] Guid? profileId = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var profile = await profiles.ResolveAsync(household.HouseholdId, profileId, ct);
        return await contract.WeeksAsync(household.HouseholdId, profile, until ?? contract.Today(), count, ct);
    }
}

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
