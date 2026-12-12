using System.ComponentModel;
using LifeOS.Api.Assistant;
using ModelContextProtocol.Server;

namespace LifeOS.Api.Screen;

/// <summary>
/// Films and series tools for the assistant (ADR 0011, ADR 0025): titles, seasons and episodes, ticks, viewings and
/// suggestions, through the same library as the endpoints. Finding what to watch next is the assistant's job, from these
/// reads; the API only asks rating sites for the public ratings and a missing poster (ADR 0027).
/// </summary>
[McpServerToolType]
public sealed class ScreenAssistantTools
{
    public const string ProfilesHelp = "La bibliothèque est celle du foyer : « à voir », « pas pour moi » et « suggéré » valent pour tout " +
        "le foyer, mais chaque visionnage dit quels profils l'ont vu (memberProfileId, ids de get_household ; le premier profil est " +
        "l'utilisateur), chacun avec sa note et son avis. L'état d'un titre (state, lastRating, watchCount) est celui de l'utilisateur ; " +
        "profiles donne l'état, le « vu » et la dernière note de chaque profil. Une série se suit pour l'utilisateur seulement.";
    public const string ViewersHelp = "Qui l'a vu, chacun avec sa note de 0 à 10 et son avis facultatifs (memberProfileId parmi les " +
        "profils de get_household) ; vide = l'utilisateur seul, avec rating et review.";
    public const string StateHelp = "États : suggested (suggéré par Claude, en attente de réponse), towatch (à voir), watching (en cours), " +
        "uptodate (série à jour : tous les épisodes connus sont vus, la série est en production), watched (vu), abandoned (l'utilisateur a " +
        "arrêté de regarder), notwanted (pas pour moi : connu et écarté exprès, à ne plus proposer). L'état se déduit des visionnages : " +
        "le dernier décide.";
    public const string ProductionHelp = "Statut de production d'une série : running (en production, d'autres saisons peuvent venir ; par " +
        "défaut), ended (terminée, avec une vraie fin) ou cancelled (annulée : arrêtée par la production sans vraie fin). Ne pas confondre " +
        "avec abandoned, qui parle de l'utilisateur.";
    public const string GenresHelp = "Genres libres du foyer (SF, Thriller, Comédie…), 10 au plus ; réutilisez l'orthographe de list_screen_genres.";
    public const string DuplicateHelp = "Avant de créer ou de suggérer un titre, cherchez-le avec search_screen_titles (state = any) : s'il " +
        "existe déjà, ne le recréez pas ; en cas de doute sur un doublon, demandez à l'utilisateur.";
    public const string RatingHelp = "Note entière de 0 à 10 (0 est une note) ; vide = non noté.";
    public const string SummaryHelp = "Résumé de l'intrigue en français, sans divulgâcher la fin. LifeOS le prend sur TMDB quand TMDB " +
        "en a un en français (summaryFromTmdb) ; ne l'écrivez que s'il manque ou se trompe de titre : un résumé écrit n'est plus remplacé par TMDB.";
    public const string PosterHelp = "Adresse https de l'affiche (JPEG, PNG ou WebP, 10 Mo maximum) ; l'image elle-même, pas la page qui la contient.";

    [McpServerTool(Name = "search_screen_titles", ReadOnly = true, Title = "Chercher des films et séries")]
    [Description("Cherche dans la bibliothèque de films et de séries du foyer (titre et genres, sans tenir compte des accents ni des " +
        "majuscules ; chaque mot doit être trouvé). Chaque titre vient avec ses visionnages (dates, profils, notes et avis de chacun, notes " +
        "de saison), l'état de chaque profil, ses saisons (épisodes vus sur le total) et l'épisode suivant. " + StateHelp + " " + ProfilesHelp)]
    public static async Task<List<ScreenTitleDto>> SearchScreenTitles(IHttpContextAccessor accessor, ScreenLibrary library,
        [Description("Texte cherché ; vide = tous.")] string? query = null,
        [Description("État de l'utilisateur : all (par défaut : tous sauf suggérés et pas pour moi), any (tous), inprogress (en cours et " +
            "à jour), ou un état ; kids = les films que les autres profils (les enfants) n'ont pas encore vus, même si l'utilisateur les a vus.")]
        string? state = null,
        [Description("film ou series ; vide = les deux.")] string? kind = null,
        string? genre = null,
        [Description(ProductionHelp)] string? production = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.SearchAsync(household.HouseholdId, state, query, kind, genre, production, ct);
    }

    [McpServerTool(Name = "get_screen_title", ReadOnly = true, Title = "Film ou série")]
    [Description("Un film ou une série avec ses saisons et épisodes (id, titre, date de diffusion, vu ou non dans le visionnage en cours, " +
        "sinon le dernier), ses visionnages et ses notes.")]
    public static async Task<ScreenTitleDto> GetScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.GetAsync(household.HouseholdId, titleId, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "list_screen_genres", ReadOnly = true, Title = "Genres des films et séries")]
    [Description("Les genres déjà utilisés par les films et séries du foyer.")]
    public static async Task<List<string>> ListScreenGenres(IHttpContextAccessor accessor, ScreenLibrary library, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.GenresAsync(household.HouseholdId, ct);
    }

    [McpServerTool(Name = "create_screen_title", Title = "Ajouter un film ou une série")]
    [Description("Ajoute un film ou une série à la bibliothèque du foyer, à voir par défaut. Pour un titre déjà vu, donnez " +
        "state = watched avec, si vous les connaissez, finishedOn, rating et review (« vu en 2020, 8/10 » : finishedOn = 2020-01-01), " +
        "et viewers si d'autres profils l'ont vu. " +
        "Pour une série, ajoutez ensuite ses saisons avec set_screen_episodes. Pour importer une liste collée par l'utilisateur " +
        "(Letterboxd, SensCritique, TV Time…), appelez cet outil une fois par titre. Pour proposer un titre, utilisez plutôt " +
        "suggest_screen_title. " + DuplicateHelp)]
    public static async Task<ScreenTitleDto> CreateScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library,
        [Description("film ou series.")] string kind,
        string title,
        [Description("Année de sortie (première saison pour une série).")] int? year = null,
        [Description("Pour un film : durée en minutes.")] int? durationMinutes = null,
        [Description(ProductionHelp)] string? production = null,
        [Description(GenresHelp)] List<string>? genres = null,
        string? notes = null,
        [Description("towatch (par défaut), watched (déjà vu) ou notwanted (pas pour moi).")] string? state = null,
        [Description("Pour state = watched : jour de fin (aaaa-mm-jj), jamais dans le futur.")] DateOnly? finishedOn = null,
        [Description("Pour state = watched : " + RatingHelp)] int? rating = null,
        [Description("Pour state = watched : l'avis de l'utilisateur.")] string? review = null,
        [Description("Pour state = watched : " + ViewersHelp)] List<ScreenViewerRequest>? viewers = null,
        [Description(PosterHelp)] string? posterUrl = null,
        [Description(SummaryHelp + " Vide = celui de TMDB.")] string? summary = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var code = string.IsNullOrWhiteSpace(state) ? "towatch" : state.Trim();
        if (code == "suggested") throw new ArgumentException("Pour proposer un titre, utilisez suggest_screen_title.");
        var pastWatched = code == "watched";
        var created = await library.CreateAsync(household.HouseholdId, AssistantRequest.Validated(new ScreenTitleCreateRequest(
            kind, title, year, durationMinutes, production, genres, notes, pastWatched ? "towatch" : code, Summary: summary)), ct);
        if (pastWatched)
            created = (await library.AddPastViewingAsync(household.HouseholdId, created.Id, AssistantRequest.Validated(
                new ScreenPastViewingRequest("watched", null, finishedOn, rating, review, null, false, Validated(viewers))), ct)).OrNotFound("Titre");
        if (string.IsNullOrWhiteSpace(posterUrl)) return created;
        return (await library.ReplaceImageFromUrlAsync(household.HouseholdId, created.Id, posterUrl, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "suggest_screen_title", Title = "Suggérer un film ou une série")]
    [Description("Range une suggestion dans la liste « Suggérés » de l'appli, avec sa raison, que l'utilisateur accepte (le titre passe " +
        "à voir) ou refuse (pas pour moi). Lisez d'abord la bibliothèque (notes par visionnage et par saison, avis, titres « pas pour " +
        "moi » et abandonnés, séries annulées) : ne suggérez jamais un titre déjà présent, ni un titre écarté. Dites pour qui est la " +
        "suggestion (forProfileIds : l'utilisateur, les enfants…) ; pour les enfants, un film qu'ils n'ont pas vu et de leur âge. Donnez " +
        "titleId pour suggérer un titre déjà dans la bibliothèque, jamais commencé (à voir) ; sinon kind et title créent le titre suggéré. " +
        DuplicateHelp)]
    public static async Task<ScreenTitleDto> SuggestScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library,
        [Description("Pourquoi ce titre, en une ou deux phrases adressées à l'utilisateur (tutoiement), à partir de ses goûts.")] string reason,
        [Description("Les profils pour qui est la suggestion (ids de get_household) ; vide = l'utilisateur.")] List<Guid>? forProfileIds = null,
        [Description("Un titre de la bibliothèque à voir ; vide = créer le titre suggéré.")] Guid? titleId = null,
        [Description("film ou series (création).")] string? kind = null,
        [Description("Le titre (création).")] string? title = null,
        int? year = null,
        [Description("Pour un film : durée en minutes.")] int? durationMinutes = null,
        [Description(ProductionHelp)] string? production = null,
        [Description(GenresHelp)] List<string>? genres = null,
        [Description(PosterHelp)] string? posterUrl = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        ScreenTitleDto suggested;
        if (titleId is { } id)
        {
            suggested = (await library.SuggestAsync(household.HouseholdId, id,
                AssistantRequest.Validated(new ScreenSuggestionRequest(reason, forProfileIds)), ct)).OrNotFound("Titre");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(kind) || string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Donnez titleId, ou kind et title pour créer le titre suggéré.");
            suggested = await library.CreateAsync(household.HouseholdId, AssistantRequest.Validated(new ScreenTitleCreateRequest(
                kind, title, year, durationMinutes, production, genres, null, "suggested", reason, forProfileIds)), ct);
        }
        if (string.IsNullOrWhiteSpace(posterUrl)) return suggested;
        return (await library.ReplaceImageFromUrlAsync(household.HouseholdId, suggested.Id, posterUrl, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "accept_screen_suggestion", Title = "Accepter une suggestion")]
    [Description("Accepte une suggestion en attente quand l'utilisateur le demande : le titre passe à voir (la raison reste sur la fiche).")]
    public static async Task<ScreenTitleDto> AcceptScreenSuggestion(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.AcceptSuggestionAsync(household.HouseholdId, titleId, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "update_screen_title", Idempotent = true, Title = "Modifier un film ou une série")]
    [Description("Remplace la fiche d'un titre (un champ omis devient vide ; le statut de production omis d'une série redevient running ; " +
        "le type, les épisodes et les visionnages ne changent pas ; le résumé omis reste tel quel). " + ProductionHelp)]
    public static async Task<ScreenTitleDto> UpdateScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library,
        Guid titleId, string title, int? year = null, [Description("Pour un film : durée en minutes.")] int? durationMinutes = null,
        [Description(ProductionHelp)] string? production = null, [Description(GenresHelp)] List<string>? genres = null,
        string? notes = null,
        [Description(SummaryHelp + " Omis = inchangé ; une chaîne vide le retire (TMDB peut alors le remplir à nouveau).")] string? summary = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new ScreenTitleRequest(title, year, durationMinutes, production, genres, notes, summary));
        return (await library.UpdateAsync(household.HouseholdId, titleId, request, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "set_screen_episodes", Idempotent = true, Title = "Épisodes d'une saison")]
    [Description("Crée ou complète les épisodes d'une saison d'une série : un épisode déjà là (même numéro) prend le titre et la date " +
        "donnés, les autres sont ajoutés ; les épisodes non listés restent. Sert à ajouter une saison entière en une fois (numéros 1 à N). " +
        "Ne donnez que des épisodes dont vous êtes sûr ; titres et dates sont facultatifs.")]
    public static async Task<ScreenTitleDto> SetScreenEpisodes(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("Numéro de la saison (1, 2…).")] int season,
        [Description("Les épisodes : numéro (1 à 200), titre et date de diffusion (aaaa-mm-jj) facultatifs.")] List<ScreenEpisodeInfoRequest> episodes,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new ScreenEpisodesRequest(episodes.Select(AssistantRequest.Validated).ToList()));
        return (await library.UpsertEpisodesAsync(household.HouseholdId, titleId, season, request, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "remove_screen_season", Destructive = true, Title = "Retirer une saison")]
    [Description("Retire une saison d'une série (une erreur de saisie) : ses épisodes, leurs coches et ses notes dans tous les visionnages.")]
    public static async Task<ScreenTitleDto> RemoveScreenSeason(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId, int season,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.RemoveSeasonAsync(household.HouseholdId, titleId, season, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "tick_screen_episode", Title = "Cocher un épisode")]
    [Description("Coche un épisode vu (« j'ai vu S2E5 »), ou avec upTo = true cet épisode et tous ceux d'avant (« j'en suis à S2E5 »). " +
        "Sans visionnage en cours, la première coche en commence un. Un titre vu se revoit d'abord avec rewatch_screen_title, un " +
        "visionnage abandonné se reprend avec resume_screen_title.")]
    public static async Task<ScreenTitleDto> TickScreenEpisode(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        int season, int episode,
        [Description("true : coche aussi tous les épisodes d'avant.")] bool upTo = false,
        [Description("Jour vu (aaaa-mm-jj) ; aujourd'hui par défaut, jamais dans le futur.")] DateOnly? day = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var episodeId = await EpisodeIdAsync(library, household.HouseholdId, titleId, season, episode, ct);
        return (await library.TickAsync(household.HouseholdId, titleId, episodeId, new ScreenTickRequest(day, upTo), ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "untick_screen_episode", Title = "Décocher un épisode")]
    [Description("Retire la coche d'un épisode dans le visionnage en cours (une erreur).")]
    public static async Task<ScreenTitleDto> UntickScreenEpisode(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        int season, int episode, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var episodeId = await EpisodeIdAsync(library, household.HouseholdId, titleId, season, episode, ct);
        return (await library.UntickAsync(household.HouseholdId, titleId, episodeId, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "rate_screen_season", Idempotent = true, Title = "Noter une saison")]
    [Description("Note une saison dans le visionnage en cours (sinon le dernier) ; rating vide retire la note. " + RatingHelp)]
    public static async Task<ScreenTitleDto> RateScreenSeason(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId, int season,
        [Description(RatingHelp)] int? rating = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        AssistantRequest.Validated(new ScreenSeasonRatingRequest(rating));
        return (await library.RateSeasonAsync(household.HouseholdId, titleId, season, rating, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "finish_screen_title", Title = "Vu en entier")]
    [Description("Marque un titre vu en entier, avec une note et un avis facultatifs : un film reçoit un visionnage de ce jour (vu " +
        "ensemble : un seul visionnage avec tous les profils, chacun sa note), une série termine son visionnage en cours. " + RatingHelp)]
    public static async Task<ScreenTitleDto> FinishScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("Jour vu ; aujourd'hui par défaut.")] DateOnly? day = null,
        [Description("Note de l'utilisateur quand viewers est vide. " + RatingHelp)] int? rating = null, string? review = null,
        [Description(ViewersHelp)] List<ScreenViewerRequest>? viewers = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.FinishAsync(household.HouseholdId, titleId,
            AssistantRequest.Validated(new ScreenFinishRequest(day, rating, review, Validated(viewers))), ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "abandon_screen_title", Title = "Abandonner un film ou une série")]
    [Description("L'utilisateur arrête de regarder (abandonné), avec une raison facultative : une série clôt son visionnage en cours (il " +
        "pourra être repris), un film reçoit un visionnage abandonné.")]
    public static async Task<ScreenTitleDto> AbandonScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        DateOnly? day = null, string? reason = null,
        [Description("Pour un film : les profils qui ont arrêté ; vide = l'utilisateur.")] List<Guid>? profileIds = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.AbandonAsync(household.HouseholdId, titleId,
            AssistantRequest.Validated(new ScreenAbandonRequest(day, reason, profileIds)), ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "resume_screen_title", Title = "Reprendre une série")]
    [Description("Reprend le visionnage abandonné d'une série, avec ses épisodes cochés et ses notes de saison.")]
    public static async Task<ScreenTitleDto> ResumeScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.ResumeAsync(household.HouseholdId, titleId, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "rewatch_screen_title", Title = "Revoir une série")]
    [Description("Commence un nouveau visionnage d'une série : les coches et les notes de saison repartent de zéro, les visionnages " +
        "précédents restent. Pour un film revu, utilisez finish_screen_title.")]
    public static async Task<ScreenTitleDto> RewatchScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("Jour de début ; aujourd'hui par défaut.")] DateOnly? day = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.RewatchAsync(household.HouseholdId, titleId, day, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "add_screen_viewing", Title = "Ajouter un visionnage passé")]
    [Description("Ajoute un visionnage déjà fini (watched) ou abandonné (abandoned), après les autres ; dates facultatives. Pour une série " +
        "vue en entier, allEpisodes = true coche tous ses épisodes connus. Refusé tant qu'un visionnage est en cours. " + RatingHelp)]
    public static async Task<ScreenTitleDto> AddScreenViewing(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("watched ou abandoned.")] string outcome, DateOnly? startedOn = null, DateOnly? finishedOn = null,
        [Description(RatingHelp)] int? rating = null, string? review = null,
        [Description("Pour abandoned : la raison.")] string? reason = null,
        [Description("Pour une série : cocher tous les épisodes connus.")] bool allEpisodes = false,
        [Description(ViewersHelp + " Un visionnage abandonné n'a ni note ni avis.")] List<ScreenViewerRequest>? viewers = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new ScreenPastViewingRequest(outcome, startedOn, finishedOn, rating, review, reason, allEpisodes,
            Validated(viewers)));
        return (await library.AddPastViewingAsync(household.HouseholdId, titleId, request, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "update_screen_viewing", Idempotent = true, Title = "Corriger un visionnage")]
    [Description("Corrige les dates ou la raison d'un visionnage (un champ omis devient vide) et, si viewers est donné, qui l'a vu avec " +
        "les notes et avis de chacun (la liste remplace la précédente : redonnez chaque profil) ; son issue ne change pas.")]
    public static async Task<ScreenTitleDto> UpdateScreenViewing(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId, Guid viewingId,
        DateOnly? startedOn = null, DateOnly? finishedOn = null, string? reason = null,
        [Description("Qui l'a vu, chacun avec sa note de 0 à 10 et son avis ; vide = inchangé.")] List<ScreenViewerRequest>? viewers = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new ScreenViewingUpdateRequest(startedOn, finishedOn, reason,
            viewers is { Count: > 0 } ? Validated(viewers) : null));
        return (await library.UpdateViewingAsync(household.HouseholdId, titleId, viewingId, request, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "remove_screen_viewing", Destructive = true, Title = "Retirer un visionnage")]
    [Description("Retire un visionnage (une erreur de saisie), avec ses coches et ses notes de saison ; l'état suit le nouveau dernier visionnage.")]
    public static async Task<ScreenTitleDto> RemoveScreenViewing(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId, Guid viewingId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.RemoveViewingAsync(household.HouseholdId, titleId, viewingId, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "set_screen_not_wanted", Title = "Pas pour moi")]
    [Description("Range un titre jamais commencé dans « Pas pour moi » (connu et écarté exprès ; refuse aussi une suggestion), avec une " +
        "raison facultative, ou l'en retire (notWanted = false : il revient à voir). Ne proposez plus un titre « pas pour moi ».")]
    public static async Task<ScreenTitleDto> SetScreenNotWanted(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        bool notWanted = true, string? reason = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var title = notWanted
            ? await library.MarkNotWantedAsync(household.HouseholdId, titleId, AssistantRequest.Validated(new ScreenReasonRequest(reason)).Reason, ct)
            : await library.ClearNotWantedAsync(household.HouseholdId, titleId, ct);
        return title.OrNotFound("Titre");
    }

    [McpServerTool(Name = "set_screen_poster_from_url", Title = "Affiche d'un film ou d'une série")]
    [Description("Télécharge l'affiche d'un titre et remplace l'ancienne. " + PosterHelp)]
    public static async Task<ScreenTitleDto> SetScreenPosterFromUrl(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId, string url,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.ReplaceImageFromUrlAsync(household.HouseholdId, titleId, url, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "refresh_screen_ratings", Title = "Notes du public d'un film ou d'une série")]
    [Description("Les notes du public (TMDB et IMDb sur 10, Rotten Tomatoes et Metacritic sur 100) sont récupérées par LifeOS à l'ajout " +
        "d'un titre, puis rafraîchies tous les mois ; elles sont dans publicRatings. Cet outil les redemande tout de suite. Si le titre a " +
        "été rapproché d'un autre film ou d'une autre série (tmdbId de publicRatings qui ne correspond pas), donnez le bon identifiant " +
        "TMDB (le nombre dans l'adresse themoviedb.org/movie/<id> ou /tv/<id>).")]
    public static async Task<ScreenTitleDto> RefreshScreenRatings(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("Le bon identifiant TMDB ; vide = rechercher à nouveau avec le titre, l'année et le type.")] int? tmdbId = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new ScreenRatingsRefreshRequest(tmdbId));
        return (await library.RefreshRatingsAsync(household.HouseholdId, titleId, request.TmdbId, ct)).OrNotFound("Titre");
    }

    [McpServerTool(Name = "remove_screen_poster", Destructive = true, Title = "Retirer une affiche")]
    [Description("Retire l'affiche d'un titre.")]
    public static async Task<ScreenTitleDto> RemoveScreenPoster(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.RemoveImageAsync(household.HouseholdId, titleId, ct)).OrNotFound("Titre");
    }

    private static List<ScreenViewerRequest>? Validated(List<ScreenViewerRequest>? viewers) =>
        viewers?.Select(AssistantRequest.Validated).ToList();

    private static async Task<Guid> EpisodeIdAsync(ScreenLibrary library, Guid householdId, Guid titleId, int season, int episode, CancellationToken ct)
    {
        var title = (await library.GetAsync(householdId, titleId, ct)).OrNotFound("Titre");
        return title.Seasons.SingleOrDefault(s => s.Number == season)?.Episodes?.SingleOrDefault(e => e.Number == episode)?.Id
            ?? throw new ArgumentException($"Épisode S{season}E{episode} introuvable : ajoutez-le d'abord avec set_screen_episodes.");
    }
}
