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
    public const string GenresHelp = "Genres libres du foyer (SF, Thriller, Comédie…), 10 au plus ; réutilisez l'orthographe de list_screen_title_genres.";
    public const string DuplicateHelp = "Avant de créer ou de suggérer un titre, cherchez-le avec search_screen_titles (state = any) : s'il " +
        "existe déjà, ne le recréez pas ; en cas de doute sur un doublon, demandez à l'utilisateur.";
    public const string RatingHelp = "Note entière de 0 à 10 (0 est une note) ; vide = non noté.";
    public const string SummaryHelp = "Résumé de l'intrigue en français, sans divulgâcher la fin. LifeOS le prend sur TMDB quand TMDB " +
        "en a un en français (summaryFromTmdb) ; ne l'écrivez que s'il manque ou se trompe de titre : un résumé écrit n'est plus remplacé par TMDB.";
    public const string DetailHelp = "Réponse : compact (par défaut) = id, kind, title, year, state, production, summaryFromTmdb, " +
        "hasSummary, publicRatings (tmdbId, tmdb), episodesTotal, episodesSeen et changed (les champs de la fiche que l'appel a changés) ; " +
        "full = la fiche complète avec saisons, épisodes, visionnages et profils (lourde pour une longue série : seulement si besoin).";
    public const string PosterHelp = "Adresse https de l'affiche (JPEG, PNG ou WebP, 10 Mo maximum) ; l'image elle-même, pas la page qui la contient.";

    [McpServerTool(Name = "search_screen_titles", ReadOnly = true, Title = "Chercher des films et séries")]
    [Description("Cherche dans la bibliothèque de films et de séries du foyer (titre et genres, sans tenir compte des accents ni des " +
        "majuscules ; chaque mot doit être trouvé). Par défaut (detail = list), une ligne légère par titre : id, kind, title, year, state, " +
        "genres, production, hasSummary, summaryFromTmdb, tmdbId, episodesSeen et episodesTotal ; la fiche complète d'un titre se lit " +
        "avec get_screen_title. detail = full renvoie aussi visionnages, profils et saisons (sans les épisodes), 50 titres au plus par page. " +
        AssistantPage.PagingHelp + " " + StateHelp + " " + ProfilesHelp)]
    public static async Task<object> SearchScreenTitles(IHttpContextAccessor accessor, ScreenLibrary library,
        [Description("Texte cherché ; vide = tous.")] string? query = null,
        [Description("État de l'utilisateur : all (par défaut : tous sauf suggérés et pas pour moi), any (tous), inprogress (en cours et " +
            "à jour), ou un état ; kids = les films que les autres profils (les enfants) n'ont pas encore vus, même si l'utilisateur les a vus.")]
        string? state = null,
        [Description("film ou series ; vide = les deux.")] string? kind = null,
        string? genre = null,
        [Description(ProductionHelp)] string? production = null,
        [Description("true : seulement les titres sans résumé ; false : seulement ceux qui en ont un ; vide = tous.")] bool? missingSummary = null,
        [Description("true : seulement les titres que TMDB n'a pas rapprochés (pas de tmdbId) ; false : seulement ceux qui en ont un.")]
        bool? missingTmdbId = null,
        [Description("list (par défaut, lignes légères) ou full (fiches sans épisodes).")] string? detail = null,
        [Description("Titres par page : 100 par défaut, 500 au plus en list, 50 en full.")] int limit = 100,
        [Description("Rang du premier titre de la page (0 par défaut) : le nextOffset de la page précédente.")] int offset = 0,
        CancellationToken ct = default)
    {
        var full = AssistantPage.WantsFull(detail, "list");
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var found = (await library.SearchAsync(household.HouseholdId, state, query, kind, genre, production, ct))
            .Where(t => missingSummary is not { } summary || string.IsNullOrWhiteSpace(t.Summary) == summary)
            .Where(t => missingTmdbId is not { } tmdb || (t.PublicRatings.TmdbId is null) == tmdb);
        return full
            ? AssistantPage.Of(found, offset, limit, MaxFullPage)
            : AssistantPage.Of(found.Select(ScreenTitleListItemDto.From), offset, limit, MaxListPage);
    }

    [McpServerTool(Name = "get_screen_title", ReadOnly = true, Title = "Film ou série")]
    [Description("Un film ou une série : sa fiche (résumé, notes du public, état, épisode suivant), ses visionnages et l'état de chaque " +
        "profil. detail = summary (par défaut) : sans les saisons ; seasons : avec chaque saison (épisodes vus sur le total, note) sans les " +
        "épisodes ; full : avec tous les épisodes (id, titre, date de diffusion, vu ou non dans le visionnage en cours, sinon le dernier), " +
        "lourd pour une longue série. season = N ne renvoie que la saison N, avec ses épisodes.")]
    public static async Task<ScreenTitleDto> GetScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("summary (par défaut), seasons ou full.")] string? detail = null,
        [Description("Numéro d'une saison : seulement celle-ci, avec ses épisodes.")] int? season = null,
        CancellationToken ct = default)
    {
        var code = string.IsNullOrWhiteSpace(detail) ? "summary" : detail.Trim().ToLowerInvariant();
        if (code is not ("summary" or "seasons" or "full")) throw new ArgumentException("detail : summary (par défaut), seasons ou full.");
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var title = (await library.GetAsync(household.HouseholdId, titleId, ct)).OrNotFound("Titre");
        var seasons = title.Seasons ?? [];
        if (season is { } number)
            return title with
            {
                Seasons = [seasons.SingleOrDefault(s => s.Number == number) ?? throw new ArgumentException($"Saison {number} introuvable.")],
            };
        return code switch
        {
            "summary" => title with { Seasons = null },
            "seasons" => title with { Seasons = seasons.Select(s => s with { Episodes = null }).ToList() },
            _ => title,
        };
    }

    [McpServerTool(Name = "list_screen_title_genres", ReadOnly = true, Title = "Genres des films et séries")]
    [Description("Les genres déjà utilisés par les films et séries du foyer.")]
    public static async Task<List<string>> ListScreenTitleGenres(IHttpContextAccessor accessor, ScreenLibrary library, CancellationToken ct = default)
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
        "suggest_screen_title. " + DuplicateHelp + " " + DetailHelp)]
    public static async Task<object> CreateScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library,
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
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default)
    {
        var full = AssistantPage.WantsFull(detail, "compact");
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var code = string.IsNullOrWhiteSpace(state) ? "towatch" : state.Trim();
        if (code == "suggested") throw new ArgumentException("Pour proposer un titre, utilisez suggest_screen_title.");
        var pastWatched = code == "watched";
        var created = await library.CreateAsync(household.HouseholdId, AssistantRequest.Validated(new ScreenTitleCreateRequest(
            kind, title, year, durationMinutes, production, genres, notes, pastWatched ? "towatch" : code, Summary: summary)), ct);
        if (pastWatched)
            created = (await library.AddPastViewingAsync(household.HouseholdId, created.Id, AssistantRequest.Validated(
                new ScreenPastViewingRequest("watched", null, finishedOn, rating, review, null, false, Validated(viewers))), ct)).OrNotFound("Titre");
        if (!string.IsNullOrWhiteSpace(posterUrl))
            created = (await library.ReplaceImageFromUrlAsync(household.HouseholdId, created.Id, posterUrl, ct)).OrNotFound("Titre");
        return full ? created : ScreenTitleBriefDto.From(created, ["created"]);
    }

    [McpServerTool(Name = "suggest_screen_title", Title = "Suggérer un film ou une série")]
    [Description("Range une suggestion dans la liste « Suggérés » de l'appli, avec sa raison, que l'utilisateur accepte (le titre passe " +
        "à voir) ou refuse (pas pour moi). Lisez d'abord la bibliothèque (notes par visionnage et par saison, avis, titres « pas pour " +
        "moi » et abandonnés, séries annulées) : ne suggérez jamais un titre déjà présent, ni un titre écarté. Dites pour qui est la " +
        "suggestion (forProfileIds : l'utilisateur, les enfants…) ; pour les enfants, un film qu'ils n'ont pas vu et de leur âge. Donnez " +
        "titleId pour suggérer un titre déjà dans la bibliothèque, jamais commencé (à voir) ; sinon kind et title créent le titre suggéré. " +
        DuplicateHelp + " " + DetailHelp)]
    public static async Task<object> SuggestScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library,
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
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default)
    {
        var full = AssistantPage.WantsFull(detail, "compact");
        var household = await AssistantRequest.HouseholdAsync(accessor);
        ScreenTitleDto suggested;
        List<string> changed = ["created"];
        if (titleId is { } id)
        {
            var before = (await library.GetAsync(household.HouseholdId, id, ct)).OrNotFound("Titre");
            suggested = (await library.SuggestAsync(household.HouseholdId, id,
                AssistantRequest.Validated(new ScreenSuggestionRequest(reason, forProfileIds)), ct)).OrNotFound("Titre");
            changed = ScreenTitleBriefDto.Changes(before, suggested);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(kind) || string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Donnez titleId, ou kind et title pour créer le titre suggéré.");
            suggested = await library.CreateAsync(household.HouseholdId, AssistantRequest.Validated(new ScreenTitleCreateRequest(
                kind, title, year, durationMinutes, production, genres, null, "suggested", reason, forProfileIds)), ct);
        }
        if (!string.IsNullOrWhiteSpace(posterUrl))
        {
            suggested = (await library.ReplaceImageFromUrlAsync(household.HouseholdId, suggested.Id, posterUrl, ct)).OrNotFound("Titre");
            if (!changed.Contains("created") && !changed.Contains("hasImage")) changed.Add("hasImage");
        }
        return full ? suggested : ScreenTitleBriefDto.From(suggested, changed);
    }

    [McpServerTool(Name = "accept_screen_title_suggestion", Title = "Accepter une suggestion")]
    [Description("Accepte une suggestion en attente quand l'utilisateur le demande : le titre passe à voir (la raison reste sur la fiche).")]
    public static Task<object> AcceptScreenTitleSuggestion(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) => library.AcceptSuggestionAsync(h, titleId, ct), ct);

    [McpServerTool(Name = "update_screen_title", Idempotent = true, Title = "Modifier un film ou une série")]
    [Description("Modifie la fiche d'un titre, champ par champ : un champ omis reste tel quel (titre, année, durée, statut de production, " +
        "genres, notes, résumé). Pour vider un champ, nommez-le dans clear (year, durationMinutes, production, genres, notes) ; une chaîne " +
        "vide vide aussi notes. Le type, les épisodes et les visionnages ne changent pas ; un nouveau titre ou une nouvelle année fait " +
        "rapprocher le titre à nouveau sur TMDB. " + ProductionHelp + " " + DetailHelp)]
    public static Task<object> UpdateScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("Nouveau titre ; omis = inchangé.")] string? title = null,
        [Description("Omis = inchangé.")] int? year = null,
        [Description("Pour un film : durée en minutes ; omis = inchangé.")] int? durationMinutes = null,
        [Description(ProductionHelp + " Omis = inchangé.")] string? production = null,
        [Description(GenresHelp + " La liste remplace la précédente ; omis = inchangé.")] List<string>? genres = null,
        [Description("Omis = inchangé ; une chaîne vide les retire.")] string? notes = null,
        [Description(SummaryHelp + " Omis = inchangé ; une chaîne vide retire le résumé écrit et reprend celui de TMDB.")] string? summary = null,
        [Description("Champs à vider : year, durationMinutes, production (une série redevient running), genres, notes.")] List<string>? clear = null,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, before) =>
        {
            var cleared = (clear ?? []).Select(c => c.Trim().ToLowerInvariant()).ToHashSet();
            if (cleared.Except(["year", "durationminutes", "production", "genres", "notes"]).FirstOrDefault() is { } unknown)
                throw new ArgumentException($"clear : year, durationMinutes, production, genres ou notes (pas « {unknown} »).");
            var request = AssistantRequest.Validated(new ScreenTitleRequest(
                title ?? before.Title,
                cleared.Contains("year") ? null : year ?? before.Year,
                cleared.Contains("durationminutes") ? null : durationMinutes ?? before.DurationMinutes,
                cleared.Contains("production") ? null : production ?? before.Production,
                cleared.Contains("genres") ? [] : genres ?? before.Genres,
                cleared.Contains("notes") ? null : notes ?? before.Notes,
                summary));
            return library.UpdateAsync(h, titleId, request, ct);
        }, ct);

    [McpServerTool(Name = "set_screen_episodes", Idempotent = true, Title = "Épisodes d'une saison")]
    [Description("Crée ou complète les épisodes d'une saison d'une série : un épisode déjà là (même numéro) prend le titre et la date " +
        "donnés, les autres sont ajoutés ; les épisodes non listés restent. Sert à ajouter une saison entière en une fois (numéros 1 à N). " +
        "Ne donnez que des épisodes dont vous êtes sûr ; titres et dates sont facultatifs.")]
    public static Task<object> SetScreenEpisodes(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("Numéro de la saison (1, 2…).")] int season,
        [Description("Les épisodes : numéro (1 à 200), titre et date de diffusion (aaaa-mm-jj) facultatifs.")] List<ScreenEpisodeInfoRequest> episodes,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) => library.UpsertEpisodesAsync(h, titleId, season,
            AssistantRequest.Validated(new ScreenEpisodesRequest(episodes.Select(AssistantRequest.Validated).ToList())), ct), ct);

    [McpServerTool(Name = "remove_screen_season", Destructive = true, Title = "Retirer une saison")]
    [Description("Retire une saison d'une série (une erreur de saisie) : ses épisodes, leurs coches et ses notes dans tous les visionnages.")]
    public static Task<object> RemoveScreenSeason(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId, int season,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) => library.RemoveSeasonAsync(h, titleId, season, ct), ct);

    [McpServerTool(Name = "tick_screen_episode", Title = "Cocher un épisode")]
    [Description("Coche un épisode vu (« j'ai vu S2E5 »), ou avec upTo = true cet épisode et tous ceux d'avant (« j'en suis à S2E5 »). " +
        "Sans visionnage en cours, la première coche en commence un. Un titre vu se revoit d'abord avec rewatch_screen_title, un " +
        "visionnage abandonné se reprend avec resume_screen_title.")]
    public static Task<object> TickScreenEpisode(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        int season, int episode,
        [Description("true : coche aussi tous les épisodes d'avant.")] bool upTo = false,
        [Description("Jour vu (aaaa-mm-jj) ; aujourd'hui par défaut, jamais dans le futur.")] DateOnly? day = null,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, before) =>
            library.TickAsync(h, titleId, EpisodeId(before, season, episode), new ScreenTickRequest(day, upTo), ct), ct);

    [McpServerTool(Name = "untick_screen_episode", Title = "Décocher un épisode")]
    [Description("Retire la coche d'un épisode dans le visionnage en cours (une erreur).")]
    public static Task<object> UntickScreenEpisode(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        int season, int episode,
        [Description(DetailHelp)] string? detail = null, CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, before) => library.UntickAsync(h, titleId, EpisodeId(before, season, episode), ct), ct);

    [McpServerTool(Name = "rate_screen_season", Idempotent = true, Title = "Noter une saison")]
    [Description("Note une saison dans le visionnage en cours (sinon le dernier) ; rating vide retire la note. " + RatingHelp)]
    public static Task<object> RateScreenSeason(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId, int season,
        [Description(RatingHelp)] int? rating = null,
        [Description(DetailHelp)] string? detail = null, CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) =>
        {
            AssistantRequest.Validated(new ScreenSeasonRatingRequest(rating));
            return library.RateSeasonAsync(h, titleId, season, rating, ct);
        }, ct);

    [McpServerTool(Name = "finish_screen_title", Title = "Vu en entier")]
    [Description("Marque un titre vu en entier, avec une note et un avis facultatifs : un film reçoit un visionnage de ce jour (vu " +
        "ensemble : un seul visionnage avec tous les profils, chacun sa note), une série termine son visionnage en cours. " + RatingHelp)]
    public static Task<object> FinishScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("Jour vu ; aujourd'hui par défaut.")] DateOnly? day = null,
        [Description("Note de l'utilisateur quand viewers est vide. " + RatingHelp)] int? rating = null, string? review = null,
        [Description(ViewersHelp)] List<ScreenViewerRequest>? viewers = null,
        [Description(DetailHelp)] string? detail = null, CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) =>
            library.FinishAsync(h, titleId, AssistantRequest.Validated(new ScreenFinishRequest(day, rating, review, Validated(viewers))), ct), ct);

    [McpServerTool(Name = "abandon_screen_title", Title = "Abandonner un film ou une série")]
    [Description("L'utilisateur arrête de regarder (abandonné), avec une raison facultative : une série clôt son visionnage en cours (il " +
        "pourra être repris), un film reçoit un visionnage abandonné.")]
    public static Task<object> AbandonScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        DateOnly? day = null, string? reason = null,
        [Description("Pour un film : les profils qui ont arrêté ; vide = l'utilisateur.")] List<Guid>? profileIds = null,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) =>
            library.AbandonAsync(h, titleId, AssistantRequest.Validated(new ScreenAbandonRequest(day, reason, profileIds)), ct), ct);

    [McpServerTool(Name = "resume_screen_title", Title = "Reprendre une série")]
    [Description("Reprend le visionnage abandonné d'une série, avec ses épisodes cochés et ses notes de saison.")]
    public static Task<object> ResumeScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) => library.ResumeAsync(h, titleId, ct), ct);

    [McpServerTool(Name = "rewatch_screen_title", Title = "Revoir une série")]
    [Description("Commence un nouveau visionnage d'une série : les coches et les notes de saison repartent de zéro, les visionnages " +
        "précédents restent. Pour un film revu, utilisez finish_screen_title.")]
    public static Task<object> RewatchScreenTitle(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("Jour de début ; aujourd'hui par défaut.")] DateOnly? day = null,
        [Description(DetailHelp)] string? detail = null, CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) => library.RewatchAsync(h, titleId, day, ct), ct);

    [McpServerTool(Name = "add_screen_viewing", Title = "Ajouter un visionnage passé")]
    [Description("Ajoute un visionnage déjà fini (watched) ou abandonné (abandoned), après les autres ; dates facultatives. Pour une série " +
        "vue en entier, allEpisodes = true coche tous ses épisodes connus. Refusé tant qu'un visionnage est en cours. " + RatingHelp)]
    public static Task<object> AddScreenViewing(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("watched ou abandoned.")] string outcome, DateOnly? startedOn = null, DateOnly? finishedOn = null,
        [Description(RatingHelp)] int? rating = null, string? review = null,
        [Description("Pour abandoned : la raison.")] string? reason = null,
        [Description("Pour une série : cocher tous les épisodes connus.")] bool allEpisodes = false,
        [Description(ViewersHelp + " Un visionnage abandonné n'a ni note ni avis.")] List<ScreenViewerRequest>? viewers = null,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) =>
            library.AddPastViewingAsync(h, titleId, AssistantRequest.Validated(new ScreenPastViewingRequest(outcome, startedOn, finishedOn,
                rating, review, reason, allEpisodes, Validated(viewers))), ct), ct);

    [McpServerTool(Name = "update_screen_viewing", Idempotent = true, Title = "Corriger un visionnage")]
    [Description("Corrige les dates ou la raison d'un visionnage (un champ omis devient vide) et, si viewers est donné, qui l'a vu avec " +
        "les notes et avis de chacun (la liste remplace la précédente : redonnez chaque profil) ; son issue ne change pas.")]
    public static Task<object> UpdateScreenViewing(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId, Guid viewingId,
        DateOnly? startedOn = null, DateOnly? finishedOn = null, string? reason = null,
        [Description("Qui l'a vu, chacun avec sa note de 0 à 10 et son avis ; vide = inchangé.")] List<ScreenViewerRequest>? viewers = null,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) =>
            library.UpdateViewingAsync(h, titleId, viewingId, AssistantRequest.Validated(new ScreenViewingUpdateRequest(startedOn, finishedOn,
                reason, viewers is { Count: > 0 } ? Validated(viewers) : null)), ct), ct);

    [McpServerTool(Name = "remove_screen_viewing", Destructive = true, Title = "Retirer un visionnage")]
    [Description("Retire un visionnage (une erreur de saisie), avec ses coches et ses notes de saison ; l'état suit le nouveau dernier visionnage.")]
    public static Task<object> RemoveScreenViewing(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId, Guid viewingId,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) => library.RemoveViewingAsync(h, titleId, viewingId, ct), ct);

    [McpServerTool(Name = "set_screen_not_wanted", Title = "Pas pour moi")]
    [Description("Range un titre jamais commencé dans « Pas pour moi » (connu et écarté exprès ; refuse aussi une suggestion), avec une " +
        "raison facultative, ou l'en retire (notWanted = false : il revient à voir). Ne proposez plus un titre « pas pour moi ».")]
    public static Task<object> SetScreenNotWanted(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        bool notWanted = true, string? reason = null,
        [Description(DetailHelp)] string? detail = null, CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) => notWanted
            ? library.MarkNotWantedAsync(h, titleId, AssistantRequest.Validated(new ScreenReasonRequest(reason)).Reason, ct)
            : library.ClearNotWantedAsync(h, titleId, ct), ct);

    [McpServerTool(Name = "set_screen_title_image_from_url", Title = "Affiche d'un film ou d'une série")]
    [Description("Télécharge l'affiche d'un titre et remplace l'ancienne. " + PosterHelp)]
    public static Task<object> SetScreenTitleImageFromUrl(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId, string url,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) => library.ReplaceImageFromUrlAsync(h, titleId, url, ct), ct);

    [McpServerTool(Name = "refresh_screen_title_ratings", Title = "Notes du public d'un film ou d'une série")]
    [Description("Les notes du public (TMDB et IMDb sur 10, Rotten Tomatoes et Metacritic sur 100) sont récupérées par LifeOS à l'ajout " +
        "d'un titre, puis rafraîchies tous les mois ; elles sont dans publicRatings. Cet outil les redemande tout de suite. Si le titre a " +
        "été rapproché d'un autre film ou d'une autre série (tmdbId de publicRatings qui ne correspond pas), donnez le bon identifiant " +
        "TMDB (le nombre dans l'adresse themoviedb.org/movie/<id> ou /tv/<id>).")]
    public static Task<object> RefreshScreenTitleRatings(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description("Le bon identifiant TMDB ; vide = rechercher à nouveau avec le titre, l'année et le type.")] int? tmdbId = null,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) =>
            library.RefreshRatingsAsync(h, titleId, AssistantRequest.Validated(new ScreenRatingsRefreshRequest(tmdbId)).TmdbId, ct), ct);

    [McpServerTool(Name = "refresh_screen_titles_batch", Title = "Notes du public de plusieurs titres")]
    [Description("Comme refresh_screen_title_ratings, pour 50 titres au plus en un appel : redemande les notes du public et le résumé français " +
        "de TMDB, et renvoie une ligne par titre (id, title, status ok / skipped / error / notfound, message, summaryUpdated, tmdbIdUsed). " +
        "Un titre vérifié il y a moins de 24 h est sauté sauf avec force = true. Sans titleIds, LifeOS prend lui-même jusqu'à 50 titres " +
        "du foyer à rafraîchir, les moins récemment vérifiés d'abord : rappelez l'outil tant qu'il renvoie des lignes. Avec " +
        "onlyMissingSummary = true, seuls les titres sans résumé sont traités (pour les autres, search_screen_titles avec missingSummary). " +
        "Un titre que TMDB rapproche mal se corrige un par un avec refresh_screen_title_ratings et le bon tmdbId.")]
    public static async Task<List<ScreenRefreshResultDto>> RefreshScreenTitlesBatch(IHttpContextAccessor accessor, ScreenLibrary library,
        [Description("Les titres à rafraîchir (50 au plus) ; vide = LifeOS choisit.")] List<Guid>? titleIds = null,
        [Description("true : redemande aussi les titres vérifiés il y a moins de 24 h.")] bool force = false,
        [Description("true : seulement les titres sans résumé.")] bool onlyMissingSummary = false,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.RefreshRatingsBatchAsync(household.HouseholdId, titleIds, force, onlyMissingSummary, ct);
    }

    [McpServerTool(Name = "remove_screen_title_image", Destructive = true, Title = "Retirer une affiche")]
    [Description("Retire l'affiche d'un titre.")]
    public static Task<object> RemoveScreenTitleImage(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId,
        [Description(DetailHelp)] string? detail = null,
        CancellationToken ct = default) =>
        WriteAsync(accessor, library, titleId, detail, (h, _) => library.RemoveImageAsync(h, titleId, ct), ct);

    private static List<ScreenViewerRequest>? Validated(List<ScreenViewerRequest>? viewers) =>
        viewers?.Select(AssistantRequest.Validated).ToList();

    private const int MaxListPage = 500;
    private const int MaxFullPage = 50;

    /// <summary>
    /// Runs a change on a title and answers the compact title with the fields that changed (or the full sheet for detail = full).
    /// The change receives the household and the sheet read before it.
    /// </summary>
    private static async Task<object> WriteAsync(IHttpContextAccessor accessor, ScreenLibrary library, Guid titleId, string? detail,
        Func<Guid, ScreenTitleDto, Task<ScreenTitleDto?>> change, CancellationToken ct)
    {
        var full = AssistantPage.WantsFull(detail, "compact");
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var before = (await library.GetAsync(household.HouseholdId, titleId, ct)).OrNotFound("Titre");
        var after = (await change(household.HouseholdId, before)).OrNotFound("Titre");
        return full ? after : ScreenTitleBriefDto.From(after, ScreenTitleBriefDto.Changes(before, after));
    }

    private static Guid EpisodeId(ScreenTitleDto title, int season, int episode) =>
        title.Seasons?.SingleOrDefault(s => s.Number == season)?.Episodes?.SingleOrDefault(e => e.Number == episode)?.Id
        ?? throw new ArgumentException($"Épisode S{season}E{episode} introuvable : ajoutez-le d'abord avec set_screen_episodes.");
}
