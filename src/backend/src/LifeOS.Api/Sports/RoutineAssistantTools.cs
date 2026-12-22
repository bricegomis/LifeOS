using System.ComponentModel;
using LifeOS.Api.Assistant;
using LifeOS.Application.Sports.Contracts;
using ModelContextProtocol.Server;

namespace LifeOS.Api.Sports;

/// <summary>
/// Routine tools for the assistant (ADR 0011, ADR 0014, ADR 0015): the exercise library, daily routines, their
/// passes and ticks, through the same libraries and contract as the endpoints.
/// </summary>
[McpServerToolType]
public sealed class RoutineAssistantTools
{
    public const string MomentHelp = "Moment de la journée : matin, midi ou soir ; vide = dans la journée (accueil rangé par moment).";
    public const string MeasureHelp = "Mesure : hold (tenue, en secondes) ou reps (répétitions).";
    public const string LoadHelp = "Charge habituelle en kg, par pas de 0,5, proposée comme cible quand l'exercice est ajouté à " +
        "une routine ; vide ou 0 = au poids du corps.";
    public const string PerSideHelp = "true pour un exercice fait d'un côté puis de l'autre (gainage latéral, fente) : une série " +
        "couvre les deux côtés et la cible (secondes ou répétitions) vaut pour chaque côté.";
    public const string PassHelp = "Une routine peut être faite plusieurs fois le même jour : chaque fois est un passage. Un passage " +
        "est terminé quand chaque exercice a toutes ses séries cochées ; un passage terminé ne se rouvre pas (supprimez-le). Un seul " +
        "passage en cours à la fois par routine et par jour.";

    public const string CardHelp = "Fiche façon kiné (ADR 0028) : codes dans get_exercise_reference. kind : strength, core, mobility" +
        ", stretch, cardio ou crossfit (mouvements de CrossFit, ADR 0040) ; contraction : concentric_eccentric, isometric, eccentric, static_stretch, active_mobility ou motor_control ; " +
        "level : beginner, intermediate ou advanced ; equipment : plusieurs codes ; primaryMuscles et secondaryMuscles : codes des " +
        "36 muscles, au moins un principal, jamais le même dans les deux listes (les muscles profonds vont au muscle visible le plus " +
        "proche : coiffe des rotateurs → deltoid-rear, psoas → hip-flexor, piriforme → fessiers, tibial postérieur → mollets). " +
        "indications, precautions : une par ligne. Ce ne sont pas des avis médicaux.";

    public const string AliasHelp = "Acronymes et autres noms cherchables, 8 au plus, 30 caractères chacun : « T2B », « TTB » pour Toes to bar, " +
        "« DU » pour Double-under (ADR 0040). Le nom reste le nom français, l'anglais s'y ajoute comme alias.";
    public const string RxHelp = "Le standard prescrit (« Rx ») d'un mouvement CrossFit : charge de référence, hauteur, amplitude (500 caractères).";
    public const string ScalingHelp = "Comment alléger le mouvement (« scaled ») : charge, variante, volume (500 caractères).";

    [McpServerTool(Name = "get_exercise_reference", ReadOnly = true, Title = "Listes de la fiche d'exercice")]
    [Description("Les listes fixes de la fiche d'exercice : 16 zones avec leurs 36 muscles, types, contractions, niveaux et matériel " +
        "(code et libellé français).")]
    public static ExerciseReferenceDto GetExerciseReference() => ExerciseReferenceDto.Instance;

    public const string SharedHelp = "Les exercices sont ceux du foyer et les exercices communs à tous les foyers (shared = true : les " +
        "876 exercices de free-exercise-db traduits, avec deux photos réelles chacun), utilisés tels quels par les routines et les " +
        "propositions ; un exercice commun ne se modifie pas (ni fiche, ni photos, ni archivage).";

    [McpServerTool(Name = "list_exercises", ReadOnly = true, Title = "Exercices du foyer")]
    [Description("Liste les exercices propres au foyer et les exercices communs qu'il utilise (routines, historique, propositions), " +
        "archivés compris si demandé. Par défaut (detail = list), une ligne légère par exercice : nom, commun ou non, mesure, type, " +
        "contraction, niveau, maison ou salle, matériel, muscles principaux et secondaires, photo. detail = full donne la fiche complète " +
        "(consigne, charge habituelle defaultLoadKg, indications, précautions, variantes, vidéo, photos), 50 exercices au plus par page ; " +
        "get_exercise lit un exercice. Pour trouver un exercice parmi tous, search_exercises. " + AssistantPage.PagingHelp + " " +
        SharedHelp + " " + MeasureHelp)]
    public static async Task<object> ListExercises(IHttpContextAccessor accessor, ExerciseLibrary exercises,
        bool includeArchived = false,
        [Description("list (par défaut, lignes légères) ou full (fiches complètes).")] string? detail = null,
        [Description("Exercices par page : 100 par défaut, 500 au plus en list, 50 en full.")] int limit = 100,
        [Description("Rang du premier exercice de la page (0 par défaut) : le nextOffset de la page précédente.")] int offset = 0,
        CancellationToken ct = default)
    {
        var full = AssistantPage.WantsFull(detail, "list");
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var found = await exercises.ListAsync(household.HouseholdId, includeArchived, all: false, ct);
        return full ? AssistantPage.Of(found, offset, limit, 50) : AssistantPage.Of(found.Select(ExerciseSummaryDto.From), offset, limit, 500);
    }

    [McpServerTool(Name = "create_exercise", Title = "Créer un exercice")]
    [Description("Crée un exercice dans la bibliothèque du foyer, par exemple « Chaise contre le mur », hold, 10 kg, avec sa fiche " +
        "et une première photo si vous en avez trouvé une. " + MeasureHelp + " " + CardHelp)]
    public static async Task<ExerciseDto> CreateExercise(IHttpContextAccessor accessor, ExerciseLibrary exercises,
        string name, string measure,
        [Description(LoadHelp)] decimal? defaultLoadKg = null,
        [Description("Consigne, une étape par ligne (2000 caractères maximum).")] string? instructions = null,
        [Description("Adresse https d'une photo (JPEG, PNG ou WebP, 10 Mo maximum) ; l'image elle-même, pas la page qui la contient. " +
            "D'autres photos s'ajoutent avec add_exercise_photo_from_url.")] string? imageUrl = null,
        [Description(PerSideHelp)] bool perSide = false,
        string? kind = null, string? contraction = null, string? level = null,
        [Description("Se fait à la maison.")] bool atHome = true, [Description("Se fait en salle.")] bool atGym = false,
        string[]? equipment = null, string[]? primaryMuscles = null, string[]? secondaryMuscles = null,
        string? indications = null, string? precautions = null,
        [Description("Pour un exercice de salle : comment s'en approcher à la maison.")] string? homeAlternative = null,
        [Description("Lien https d'une vidéo de démonstration (YouTube de préférence, lu dans la fiche).")] string? videoUrl = null,
        [Description("Exercice plus facile, du foyer ou commun.")] Guid? easierExerciseId = null,
        [Description("Exercice plus difficile, du foyer ou commun.")] Guid? harderExerciseId = null,
        [Description(AliasHelp)] string[]? aliases = null,
        [Description(RxHelp)] string? rxStandard = null,
        [Description(ScalingHelp)] string? scaling = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var exercise = await exercises.CreateAsync(household.HouseholdId, AssistantRequest.Validated(new ExerciseRequest(name, instructions,
            measure, defaultLoadKg, perSide, kind, contraction, level, atHome, atGym, equipment, primaryMuscles, secondaryMuscles,
            indications, precautions, homeAlternative, videoUrl, easierExerciseId, harderExerciseId, aliases, rxStandard, scaling)), ct);
        if (string.IsNullOrWhiteSpace(imageUrl)) return exercise;
        return (await exercises.AddPhotoFromUrlAsync(household.HouseholdId, exercise.Id, imageUrl, null, ct)).OrNotFound("Exercice");
    }

    [McpServerTool(Name = "update_exercise", Idempotent = true, Title = "Modifier un exercice")]
    [Description("Remplace le nom, la mesure, la charge, la consigne et « par côté » d'un exercice (une consigne ou une charge omise " +
        "devient vide, perSide omis devient false) ; sa fiche (describe_exercise) et ses photos ne changent pas. La mesure d'un " +
        "exercice déjà réalisé ne change pas. Les routines gardent leur propre charge. Refusé pour un exercice commun. " + MeasureHelp)]
    public static async Task<ExerciseDto> UpdateExercise(IHttpContextAccessor accessor, ExerciseLibrary exercises,
        Guid exerciseId, string name, string measure, [Description(LoadHelp)] decimal? defaultLoadKg = null, string? instructions = null,
        [Description(PerSideHelp)] bool perSide = false, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var e = (await exercises.GetAsync(household.HouseholdId, exerciseId, ct)).OrNotFound("Exercice");
        var request = AssistantRequest.Validated(new ExerciseRequest(name, instructions, measure, defaultLoadKg, perSide, e.Kind, e.Contraction,
            e.Level, e.AtHome, e.AtGym, e.Equipment, e.PrimaryMuscles, e.SecondaryMuscles, e.Indications, e.Precautions, e.HomeAlternative,
            e.VideoUrl, e.EasierExerciseId, e.HarderExerciseId, e.Aliases, e.RxStandard, e.Scaling));
        return (await exercises.UpdateAsync(household.HouseholdId, exerciseId, request, ct)).OrNotFound("Exercice");
    }

    [McpServerTool(Name = "describe_exercise", Idempotent = true, Title = "Fiche d'un exercice")]
    [Description("Remplace toute la fiche d'un exercice (un champ omis devient vide, atHome omis devient true, atGym false) ; nom, " +
        "mesure, charge, consigne et photos ne changent pas. Refusé pour un exercice commun. " + CardHelp)]
    public static async Task<ExerciseDto> DescribeExercise(IHttpContextAccessor accessor, ExerciseLibrary exercises, Guid exerciseId,
        string? kind = null, string? contraction = null, string? level = null,
        [Description("Se fait à la maison.")] bool atHome = true, [Description("Se fait en salle.")] bool atGym = false,
        string[]? equipment = null, string[]? primaryMuscles = null, string[]? secondaryMuscles = null,
        string? indications = null, string? precautions = null,
        [Description("Pour un exercice de salle : comment s'en approcher à la maison.")] string? homeAlternative = null,
        [Description("Lien https d'une vidéo de démonstration (YouTube de préférence).")] string? videoUrl = null,
        [Description("Exercice plus facile, du foyer ou commun.")] Guid? easierExerciseId = null,
        [Description("Exercice plus difficile, du foyer ou commun.")] Guid? harderExerciseId = null,
        [Description(AliasHelp)] string[]? aliases = null,
        [Description(RxHelp)] string? rxStandard = null,
        [Description(ScalingHelp)] string? scaling = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var e = (await exercises.GetAsync(household.HouseholdId, exerciseId, ct)).OrNotFound("Exercice");
        var request = AssistantRequest.Validated(new ExerciseRequest(e.Name, e.Instructions, e.Measure, e.DefaultLoadKg, e.PerSide, kind,
            contraction, level, atHome, atGym, equipment, primaryMuscles, secondaryMuscles, indications, precautions, homeAlternative,
            videoUrl, easierExerciseId, harderExerciseId, aliases, rxStandard, scaling));
        return (await exercises.UpdateAsync(household.HouseholdId, exerciseId, request, ct)).OrNotFound("Exercice");
    }

    [McpServerTool(Name = "archive_exercise", Destructive = true, Title = "Archiver un exercice")]
    [Description("Archive un exercice : il n'est plus proposé, son historique reste. Refusé tant qu'une routine en cours l'utilise, et pour un exercice commun.")]
    public static async Task<string> ArchiveExercise(IHttpContextAccessor accessor, ExerciseLibrary exercises,
        Guid exerciseId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        if (!await exercises.ArchiveAsync(household.HouseholdId, exerciseId, ct)) throw AssistantRequest.NotFound("Exercice");
        return "Exercice archivé.";
    }

    [McpServerTool(Name = "set_exercise_favorite", Idempotent = true, Title = "Mettre un exercice en favori")]
    [Description("Met un exercice du foyer ou commun dans les favoris du foyer (onglet « Favoris » de la page Exercices), " +
        "ou l'en retire avec favorite = false. La fiche de l'exercice ne change pas.")]
    public static async Task<string> SetExerciseFavorite(IHttpContextAccessor accessor, ExerciseLibrary exercises,
        Guid exerciseId, [Description("true (par défaut) pour l'ajouter, false pour le retirer.")] bool favorite = true,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        if (!await exercises.SetFavoriteAsync(household.HouseholdId, exerciseId, favorite, ct)) throw AssistantRequest.NotFound("Exercice");
        return favorite ? "Exercice mis en favori." : "Exercice retiré des favoris.";
    }

    [McpServerTool(Name = "add_exercise_photo_from_url", Title = "Ajouter une photo à un exercice")]
    [Description("Télécharge une image (JPEG, PNG ou WebP, 10 Mo maximum, URL https publique) et l'ajoute à la fin des photos de " +
        "l'exercice (6 au plus ; la première sert de vignette). Préférez une photo claire de la position, libre de droits si possible. " +
        "Refusé pour un exercice commun.")]
    public static async Task<ExerciseDto> AddExercisePhotoFromUrl(IHttpContextAccessor accessor, ExerciseLibrary exercises,
        Guid exerciseId, [Description("Adresse https de l'image elle-même (pas de la page qui la contient).")] string url,
        [Description("Légende courte : « Départ », « Arrivée »… (60 caractères maximum).")] string? caption = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await exercises.AddPhotoFromUrlAsync(household.HouseholdId, exerciseId, url, caption, ct)).OrNotFound("Exercice");
    }

    [McpServerTool(Name = "remove_exercise_photo", Destructive = true, Idempotent = true, Title = "Retirer une photo d'un exercice")]
    [Description("Retire une photo d'un exercice (son id dans photos de list_exercises).")]
    public static async Task<ExerciseDto> RemoveExercisePhoto(IHttpContextAccessor accessor, ExerciseLibrary exercises, Guid exerciseId,
        Guid photoId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await exercises.RemovePhotoAsync(household.HouseholdId, exerciseId, photoId, ct)).OrNotFound("Photo");
    }

    [McpServerTool(Name = "search_exercises", ReadOnly = true, Title = "Chercher un exercice")]
    [Description("Cherche parmi tous les exercices que le foyer peut utiliser, les siens et les communs, par nom ou acronyme (T2B, DU), muscles, lieu, type " +
        "et matériel ; résumé sans consigne (get_exercise pour la fiche complète). Les exercices communs sont pauvres en rééducation " +
        "(isométrie, excentrique) : créez alors l'exercice avec create_exercise. " + SharedHelp + " " + CardHelp)]
    public static async Task<List<ExerciseSummaryDto>> SearchExercises(IHttpContextAccessor accessor, ExerciseLibrary exercises,
        [Description("Mots du nom, sans accents ni majuscules exigés.")] string? query = null,
        [Description("Codes de muscles : un exercice correspond si l'un est principal (ou secondaire avec includeSecondary).")] string[]? muscles = null,
        bool includeSecondary = false,
        [Description("home ou gym.")] string? where = null, string? kind = null, string? equipment = null,
        [Description("true : seulement les exercices propres au foyer.")] bool ownOnly = false,
        [Description("true : seulement les favoris du foyer.")] bool favoritesOnly = false,
        [Description("Nombre maximal de résultats (1 à 100).")] int limit = 30, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        static string Plain(string text) => new string(text.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
        var words = Plain(query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var wanted = (muscles ?? []).ToHashSet();
        return (await exercises.ListAsync(household.HouseholdId, includeArchived: false, all: true, ct))
            .Where(e => !e.IsArchived && (!ownOnly || !e.Shared) && (!favoritesOnly || e.Favorite))
            .Where(e => words.All(w => Plain(e.Name).Contains(w) || (e.Aliases ?? []).Any(a => Plain(a).Contains(w))))
            .Where(e => wanted.Count == 0 || e.PrimaryMuscles.Any(wanted.Contains) || (includeSecondary && e.SecondaryMuscles.Any(wanted.Contains)))
            .Where(e => where is null || (where == "home" ? e.AtHome : e.AtGym))
            .Where(e => kind is null || e.Kind == kind)
            .Where(e => equipment is null || e.Equipment.Contains(equipment))
            .OrderByDescending(e => e.Favorite).ThenBy(e => e.Shared)
            .Take(Math.Clamp(limit, 1, 100)).Select(ExerciseSummaryDto.From).ToList();
    }

    [McpServerTool(Name = "get_exercise", ReadOnly = true, Title = "Exercice")]
    [Description("Un exercice du foyer ou commun avec sa fiche complète, sa consigne et ses photos. " + MeasureHelp)]
    public static async Task<ExerciseDto> GetExercise(IHttpContextAccessor accessor, ExerciseLibrary exercises, Guid exerciseId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await exercises.GetAsync(household.HouseholdId, exerciseId, ct)).OrNotFound("Exercice");
    }

    [McpServerTool(Name = "propose_exercises", Title = "Proposer des exercices")]
    [Description("Propose à l'utilisateur une nouvelle routine (routineName, jours, moment) ou des exercices à ajouter à une routine " +
        "existante (routineId) ; rien ne change tant qu'il n'a pas accepté dans l'onglet Propositions. Donnez la raison générale " +
        "(par exemple les séances de la semaine, lues avec list_sport_sessions, ou une douleur du journal de symptômes, lue seulement à " +
        "sa demande) et une raison par exercice. Chaque exercice est un exerciseId du foyer ou commun (search_exercises) ; créez " +
        "d'abord avec create_exercise ce qui n'existe nulle part. Pour une douleur, mettez un " +
        "avertissement : ce n'est pas un avis médical, voir un kiné si elle dure, réveille la nuit ou fait perdre de la force. " +
        "« Une salle vaut-elle le coup ? » se répond dans la conversation, pas par une proposition.")]
    public static async Task<ExerciseProposalDto> ProposeExercises(IHttpContextAccessor accessor, ExerciseProposalLibrary proposals,
        [Description("Titre court, par exemple « Récup course » ou « Épaule droite ».")] string title,
        [Description("Pourquoi cette proposition, en deux ou trois phrases.")] string reason,
        [Description("Exercices dans l'ordre : exerciseId, sets (1 à 20), target (secondes ou répétitions par série, " +
            "par côté pour un exercice par côté), loadKg (vide = poids du corps), why (une phrase).")] ExerciseProposalLineRequest[] lines,
        [Description("Routine existante à compléter (list_routines) ; vide pour une nouvelle routine.")] Guid? routineId = null,
        [Description("Nom de la nouvelle routine.")] string? routineName = null,
        [Description("Jours de la nouvelle routine, 1 (lundi) à 7 ; tous si vide.")] int[]? days = null,
        [Description(MomentHelp)] string? moment = null,
        [Description("Avertissement affiché avec la proposition (500 caractères maximum).")] string? warning = null,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await proposals.CreateAsync(household.HouseholdId, AssistantRequest.Validated(new ExerciseProposalRequest(title, reason, lines,
            routineId, routineName, days, moment, warning, profileId)), ct);
    }

    [McpServerTool(Name = "list_exercise_proposals", ReadOnly = true, Title = "Propositions d'exercices en attente")]
    [Description("Les propositions pas encore acceptées ni refusées par l'utilisateur.")]
    public static async Task<List<ExerciseProposalDto>> ListExerciseProposals(IHttpContextAccessor accessor, ExerciseProposalLibrary proposals,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await proposals.ListAsync(household.HouseholdId, ct);
    }

    [McpServerTool(Name = "withdraw_exercise_proposal", Destructive = true, Idempotent = true, Title = "Retirer une proposition")]
    [Description("Retire une proposition devenue inutile (l'utilisateur l'accepte ou la refuse lui-même dans l'appli).")]
    public static async Task<string> WithdrawExerciseProposal(IHttpContextAccessor accessor, ExerciseProposalLibrary proposals, Guid proposalId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        if (!await proposals.RefuseAsync(household.HouseholdId, proposalId, ct)) throw AssistantRequest.NotFound("Proposition");
        return "Proposition retirée.";
    }

    [McpServerTool(Name = "get_exercise_week_sets", ReadOnly = true, Title = "Séries de la semaine par exercice")]
    [Description("Séries faites par un profil les 7 derniers jours (aujourd'hui compris), par exercice, routines et exercices faits " +
        "seuls confondus ; avec les muscles de list_exercises, montre ce qui a été travaillé ou délaissé.")]
    public static async Task<List<ExerciseWeekSetsDto>> GetExerciseWeekSets(IHttpContextAccessor accessor, ExerciseLibrary exercises,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await exercises.WeekSetsAsync(household.HouseholdId, profileId, ct);
    }

    [McpServerTool(Name = "get_exercise_progress", ReadOnly = true, Title = "Progression d'un exercice")]
    [Description("Suivi d'un exercice pour un profil : record de valeur (secondes ou répétitions), record de charge, la " +
        "meilleure valeur et la meilleure charge de chaque semaine, toutes routines et tous passages confondus, et les dernières " +
        "coches (recent) avec les séries faites.")]
    public static async Task<ExerciseProgressDto> GetExerciseProgress(IHttpContextAccessor accessor, ExerciseLibrary exercises,
        Guid exerciseId, [Description("Nombre de semaines (1 à 104).")] int weeks = 12,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await exercises.ProgressAsync(household.HouseholdId, exerciseId, profileId, weeks, ct)).OrNotFound("Exercice");
    }

    [McpServerTool(Name = "list_routines", ReadOnly = true, Title = "Routines")]
    [Description("Routines d'un profil avec leurs exercices et cibles, les passages du jour (todaySessions, avec leurs coches, " +
        "séries faites), le nombre de passages terminés (passesToday), la série en cours, le record et les jokers " +
        "restants cette semaine. Une routine est faite pour le jour dès qu'un passage est terminé ; les jours non prévus ne " +
        "comptent pas. " + PassHelp)]
    public static async Task<IReadOnlyList<RoutineReportDto>> ListRoutines(IHttpContextAccessor accessor, SportProfiles profiles,
        SportReadContract contract,
        [Description("Semaines de calendrier jour par jour à joindre (0 à 53).")] int calendarWeeks = 0,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var profile = await profiles.ResolveAsync(household.HouseholdId, profileId, ct);
        return await contract.RoutinesAsync(household.HouseholdId, profile, calendarWeeks, ct);
    }

    [McpServerTool(Name = "create_routine", Title = "Créer une routine")]
    [Description("Crée une routine qui démarre aujourd'hui : une liste ordonnée d'exercices du foyer ou communs (search_exercises) avec leur cible, " +
        "par exemple chaise, 2 séries de 45 secondes à 10 kg.")]
    public static async Task<RoutineReportDto> CreateRoutine(IHttpContextAccessor accessor, RoutineLibrary routines,
        string name,
        [Description("Exercices dans l'ordre : exerciseId, sets (séries, 1 à 20), target (secondes ou répétitions par série), " +
            "loadKg (charge par pas de 0,5 ; la charge habituelle de l'exercice si omis, 0 = au poids du corps).")] RoutineLineRequest[] lines,
        [Description("Jours de la semaine, 1 (lundi) à 7 (dimanche) ; tous les jours si omis.")] int[]? days = null,
        [Description("Jours prévus manqués tolérés par semaine sans casser la série (0 à 2).")] int jokersPerWeek = 0,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, [Description(MomentHelp)] string? moment = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await routines.CreateAsync(household.HouseholdId,
            AssistantRequest.Validated(new RoutineRequest(profileId, name, days, jokersPerWeek, lines, moment)), ct);
    }

    [McpServerTool(Name = "update_routine", Idempotent = true, Title = "Modifier une routine")]
    [Description("Remplace toute une routine : nom, jours, jokers et liste complète des exercices avec leurs cibles. Les " +
        "changements valent à partir d'aujourd'hui ; les jours passés restent jugés avec la routine d'alors.")]
    public static async Task<RoutineReportDto> UpdateRoutine(IHttpContextAccessor accessor, RoutineLibrary routines,
        Guid routineId, string name,
        [Description("Liste complète des exercices dans l'ordre : exerciseId, sets, target, loadKg.")] RoutineLineRequest[] lines,
        [Description("Jours de la semaine, 1 (lundi) à 7 (dimanche) ; tous les jours si omis.")] int[]? days = null,
        int jokersPerWeek = 0, [Description(MomentHelp)] string? moment = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new RoutineRequest(null, name, days, jokersPerWeek, lines, moment));
        return (await routines.UpdateAsync(household.HouseholdId, routineId, request, ct)).OrNotFound("Routine");
    }

    [McpServerTool(Name = "delete_routine", Destructive = true, Title = "Supprimer une routine")]
    [Description("Supprime une routine avec ses passages, sa série et son calendrier. Les exercices faits restent dans " +
        "l'historique de chaque exercice (get_exercise_progress). Irréversible : demandez confirmation avant.")]
    public static async Task<string> DeleteRoutine(IHttpContextAccessor accessor, RoutineLibrary routines,
        Guid routineId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        if (!await routines.DeleteAsync(household.HouseholdId, routineId, ct)) throw AssistantRequest.NotFound("Routine");
        return "Routine supprimée ; l'historique des exercices est gardé.";
    }

    [McpServerTool(Name = "log_exercise", Title = "Noter un exercice fait seul")]
    [Description("Note un exercice fait hors de toute routine (« j'ai essayé la planche, 2 × 40 s »). Il compte dans la " +
        "progression de l'exercice, pas dans une routine. " + MeasureHelp)]
    public static async Task<ExerciseCompletionDto> LogExercise(IHttpContextAccessor accessor, ExerciseLibrary exercises,
        Guid exerciseId,
        [Description("Séries faites (1 à 20).")] int setsDone,
        [Description("Secondes ou répétitions par série (par côté pour un exercice par côté).")] int value,
        [Description("Charge en kg ; la charge habituelle de l'exercice si omis, 0 = au poids du corps.")] decimal? loadKg = null,
        [Description("Jour (aaaa-MM-jj) ; aujourd'hui si omis, jamais dans le futur.")] DateOnly? date = null,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new ExerciseLogRequest(setsDone, value, loadKg, date, profileId));
        return (await exercises.LogAsync(household.HouseholdId, exerciseId, request, ct)).OrNotFound("Exercice");
    }

    [McpServerTool(Name = "delete_exercise_log", Destructive = true, Idempotent = true, Title = "Supprimer un exercice noté")]
    [Description("Supprime un exercice noté hors routine, ou resté après la suppression de sa routine (recent de " +
        "get_exercise_progress, sans sessionId). Une coche dans un passage se retire par uncomplete_exercise.")]
    public static async Task<string> DeleteExerciseLog(IHttpContextAccessor accessor, ExerciseLibrary exercises,
        Guid exerciseId, Guid completionId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        if (!await exercises.DeleteLogAsync(household.HouseholdId, exerciseId, completionId, ct)) throw AssistantRequest.NotFound("Exercice noté");
        return "Exercice noté supprimé.";
    }

    [McpServerTool(Name = "complete_exercise", Idempotent = true, Title = "Cocher un exercice")]
    [Description("Coche un exercice d'une routine (« j'ai fait la chaise, 4 séries de 45 s ») dans le passage en cours du jour, " +
        "ou dans un nouveau passage s'il n'y en a pas, et renvoie l'état de la routine. Corrige aussi ce qui a été noté dans un " +
        "passage (sessionId). Sans valeur, la cible du jour est enregistrée. " + PassHelp)]
    public static async Task<RoutineReportDto> CompleteExercise(IHttpContextAccessor accessor, RoutineLibrary routines,
        Guid routineId, Guid exerciseId,
        [Description("Séries faites ; toutes les séries de la cible si omis.")] int? setsDone = null,
        [Description("Secondes ou répétitions par série réellement faites ; la cible si omis.")] int? value = null,
        [Description("Charge réellement utilisée en kg ; celle de la cible si omis, 0 = au poids du corps.")] decimal? loadKg = null,
        [Description("Jour (aaaa-MM-jj) ; aujourd'hui si omis, jamais dans le futur, seulement un jour prévu.")] DateOnly? date = null,
        [Description("Passage visé (todaySessions de list_routines) ; le passage en cours du jour si omis.")] Guid? sessionId = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new ExerciseCompletionRequest(exerciseId, setsDone, value, loadKg, date, sessionId));
        return (await routines.CompleteAsync(household.HouseholdId, routineId, request, ct)).OrNotFound("Routine");
    }

    [McpServerTool(Name = "uncomplete_exercise", Destructive = true, Idempotent = true, Title = "Décocher un exercice")]
    [Description("Décoche un exercice dans un passage en cours (par défaut le dernier passage du jour où il est coché) et renvoie " +
        "l'état de la routine. Refusé dans un passage terminé : supprimez le passage (delete_routine_session).")]
    public static async Task<RoutineReportDto> UncompleteExercise(IHttpContextAccessor accessor, RoutineLibrary routines,
        Guid routineId, Guid exerciseId, Guid? sessionId = null, DateOnly? date = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await routines.UncompleteAsync(household.HouseholdId, routineId, exerciseId, sessionId, date, ct)).OrNotFound("Routine");
    }

    [McpServerTool(Name = "log_routine_session", Title = "Enregistrer un passage")]
    [Description("Enregistre un passage entier d'une routine en un appel (« j'ai fait ma routine Boulot à 10 h ») : chaque exercice " +
        "fait avec ses séries, et en option sa valeur et sa charge. Les exercices omis ne sont pas cochés. " + PassHelp)]
    public static async Task<RoutineReportDto> LogRoutineSession(IHttpContextAccessor accessor, RoutineLibrary routines,
        Guid routineId,
        [Description("Exercices faits : exerciseId, setsDone (toutes les séries si omis), value, loadKg (0 = au poids du corps).")] SessionExerciseRequest[] exercises,
        [Description("Jour (aaaa-MM-jj) ; aujourd'hui si omis.")] DateOnly? date = null,
        [Description("Heure de début (HH:mm, heure de Paris) ; maintenant, ou midi pour un jour passé, si omise.")] TimeOnly? time = null,
        [Description("Commentaire du passage (1000 caractères maximum).")] string? comment = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new RoutineSessionLogRequest(date, time, comment, exercises));
        return (await routines.LogSessionAsync(household.HouseholdId, routineId, request, ct)).OrNotFound("Routine");
    }

    [McpServerTool(Name = "comment_routine_session", Idempotent = true, Title = "Commenter un passage")]
    [Description("Note, remplace ou efface (texte vide) le commentaire d'un passage d'une routine, terminé ou non " +
        "(todaySessions de list_routines).")]
    public static async Task<RoutineReportDto> CommentRoutineSession(IHttpContextAccessor accessor, RoutineLibrary routines,
        Guid routineId, Guid sessionId,
        [Description("Commentaire du passage (1000 caractères maximum) ; vide pour l'effacer.")] string? comment = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new RoutineSessionCommentRequest(comment));
        return (await routines.SetCommentAsync(household.HouseholdId, routineId, sessionId, request.Comment, ct)).OrNotFound("Routine");
    }

    [McpServerTool(Name = "delete_routine_session", Destructive = true, Title = "Supprimer un passage")]
    [Description("Supprime un passage d'une routine avec toutes ses coches, par exemple pour refaire un passage terminé par erreur. " +
        "Demandez confirmation avant.")]
    public static async Task<RoutineReportDto> DeleteRoutineSession(IHttpContextAccessor accessor, RoutineLibrary routines,
        Guid routineId, [Description("Passage (todaySessions de list_routines).")] Guid sessionId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await routines.DeleteSessionAsync(household.HouseholdId, routineId, sessionId, ct)).OrNotFound("Passage");
    }
}
