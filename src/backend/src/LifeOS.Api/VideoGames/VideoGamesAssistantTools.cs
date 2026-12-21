using System.ComponentModel;
using LifeOS.Api.Assistant;
using ModelContextProtocol.Server;

namespace LifeOS.Api.VideoGames;

/// <summary>
/// Video games tools for the assistant (ADR 0011, ADR 0042): the household's video game library, states, play time, ratings per
/// profile, covers and suggestions, through the same library as the endpoints. Advising what to play next is the assistant's job,
/// from these reads, and writes nothing; the API only asks IGDB for its ratings, the card's empty fields and a cover.
/// </summary>
[McpServerToolType]
public sealed class VideoGamesAssistantTools
{
    public const string StateHelp = "États : toplay (à jouer : dans la bibliothèque, pas commencé), playing (en cours), done (terminé), " +
        "dropped (abandonné, le jeu garde son temps de jeu et ses notes), wanted (envie : on aimerait l'avoir ; veryWanted le met en tête), " +
        "suggested (suggéré par Claude, en attente de réponse), notwanted (pas envie : écarté exprès, à ne plus proposer ; tenir compte de sa raison).";
    public const string PlatformsHelp = "Codes de plateformes : pc, switch, ps5, ps4, xbox-series, xbox-one, mobile, other.";
    public const string ModesHelp = "Codes de modes : solo, coop-local, coop-online, versus-local, versus-online.";
    public const string GenresHelp = "Genres libres du foyer (Aventure, RPG, Course, Plateforme…), 10 au plus ; réutilisez l'orthographe de list_video_game_genres.";
    public const string DuplicateHelp = "Avant de créer ou de suggérer un jeu, cherchez-le avec search_video_games (state = any) : s'il existe " +
        "déjà, ne le recréez pas ; en cas de doute sur un doublon, demandez à l'utilisateur.";
    public const string CoverHelp = "Adresse https de la jaquette (JPEG, PNG ou WebP, 10 Mo maximum) ; l'image elle-même, pas la page qui la contient.";
    public const string CardHelp = "Les champs vides sont remplis par IGDB quand il trouve le jeu (année, développeur, éditeur, genres, " +
        "plateformes, joueurs, modes, description, jaquette ; jamais le PEGI) ; une valeur donnée n'est jamais remplacée.";

    [McpServerTool(Name = "search_video_games", ReadOnly = true, Title = "Chercher des jeux vidéo")]
    [Description("Cherche dans la bibliothèque de jeux vidéo du foyer (titre, développeur, éditeur et genres, sans tenir compte des accents ni " +
        "des majuscules ; chaque mot doit être trouvé). Chaque jeu vient avec ses infos, son temps de jeu et son avancement, sa note et son " +
        "commentaire par profil du foyer (avec l'id et le nom du profil), la moyenne du foyer, « aimé de tous » (chaque profil l'a noté 7 ou plus) " +
        "et les notes IGDB (sur 100, ce ne sont pas les notes du foyer). Pour conseiller à quoi jouer, cherchez parmi state = toplay " +
        "avec platform, mode (coop) et pegi, puis choisissez d'après les notes. " + StateHelp + " " + PlatformsHelp)]
    public static async Task<List<VideoGameDto>> SearchVideoGames(IHttpContextAccessor accessor, VideoGameLibrary library,
        [Description("Texte cherché ; vide = tous.")] string? query = null,
        [Description("toplay (par défaut), playing, wanted, suggested, done, dropped, notwanted, ou any (tous les jeux).")] string? state = null,
        [Description("Code de plateforme : seulement les jeux disponibles dessus.")] string? platform = null,
        [Description("Un genre exact.")] string? genre = null,
        [Description("coop (coop local ou en ligne) ou un code de mode.")] string? mode = null,
        [Description("Jouable par un joueur de cet âge : PEGI de ce nombre au plus.")] int? pegi = null,
        [Description("true : seulement les jeux aimés de tous.")] bool loved = false,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.SearchAsync(household.HouseholdId, state, query, platform, genre, mode, pegi, loved, ct);
    }

    [McpServerTool(Name = "get_video_game", ReadOnly = true, Title = "Jeu vidéo")]
    [Description("Un jeu vidéo de la bibliothèque avec ses infos, son temps de jeu, ses notes par profil et ses données IGDB.")]
    public static async Task<VideoGameDto> GetVideoGame(IHttpContextAccessor accessor, VideoGameLibrary library, Guid gameId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.GetAsync(household.HouseholdId, gameId, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "list_video_game_genres", ReadOnly = true, Title = "Genres des jeux vidéo")]
    [Description("Les genres déjà utilisés par les jeux vidéo du foyer.")]
    public static async Task<List<string>> ListVideoGameGenres(IHttpContextAccessor accessor, VideoGameLibrary library, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.GenresAsync(household.HouseholdId, ct);
    }

    [McpServerTool(Name = "create_video_game", Title = "Ajouter un jeu vidéo")]
    [Description("Ajoute un jeu vidéo à la bibliothèque, à jouer par défaut. Pour une liste de titres ou une plateforme (« mes jeux Switch »), " +
        "appelez cet outil une fois par jeu, avec ses plateformes. Pour proposer un jeu, utilisez plutôt suggest_video_game. " +
        CardHelp + " " + PlatformsHelp + " " + ModesHelp + " " + DuplicateHelp)]
    public static async Task<VideoGameDto> CreateVideoGame(IHttpContextAccessor accessor, VideoGameLibrary library,
        [Description("Le titre du jeu (« The Legend of Zelda : Breath of the Wild »).")] string title,
        [Description("toplay (par défaut), wanted ou notwanted.")] string? state = null,
        int? year = null, string? developer = null, string? publisher = null,
        [Description(PlatformsHelp)] List<string>? platforms = null,
        [Description(GenresHelp)] List<string>? genres = null,
        int? minPlayers = null, int? maxPlayers = null,
        [Description(ModesHelp)] List<string>? modes = null,
        [Description("PEGI : 3, 7, 12, 16 ou 18.")] int? pegi = null,
        [Description("Description du jeu : univers et principe, en quelques phrases en français.")] string? description = null,
        [Description("Notes libres (où en est le foyer, astuces, DLC…).")] string? notes = null,
        [Description("Pour state = wanted : « Très envie ».")] bool veryWanted = false,
        [Description(CoverHelp)] string? coverUrl = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var code = string.IsNullOrWhiteSpace(state) ? "toplay" : state.Trim();
        if (code == "suggested") throw new ArgumentException("Pour proposer un jeu, utilisez suggest_video_game.");
        var created = await library.CreateAsync(household.HouseholdId, AssistantRequest.Validated(new VideoGameCreateRequest(
            title, code, year, developer, publisher, platforms, genres, minPlayers, maxPlayers, modes, pegi, description, notes,
            VeryWanted: veryWanted)), ct);
        if (string.IsNullOrWhiteSpace(coverUrl)) return created;
        return (await library.ReplaceImageFromUrlAsync(household.HouseholdId, created.Id, coverUrl, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "update_video_game", Idempotent = true, Title = "Modifier un jeu vidéo")]
    [Description("Remplace la fiche d'un jeu (un champ omis devient vide ; l'état, le temps de jeu et les notes du foyer ne changent pas). " +
        "Changer le titre fait rechercher le jeu à nouveau sur IGDB. " + PlatformsHelp + " " + ModesHelp)]
    public static async Task<VideoGameDto> UpdateVideoGame(IHttpContextAccessor accessor, VideoGameLibrary library, Guid gameId, string title,
        int? year = null, string? developer = null, string? publisher = null,
        [Description(PlatformsHelp)] List<string>? platforms = null, [Description(GenresHelp)] List<string>? genres = null,
        int? minPlayers = null, int? maxPlayers = null, [Description(ModesHelp)] List<string>? modes = null, int? pegi = null,
        string? description = null, string? notes = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new VideoGameRequest(title, year, developer, publisher, platforms, genres, minPlayers,
            maxPlayers, modes, pegi, description, notes));
        return (await library.UpdateAsync(household.HouseholdId, gameId, request, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "set_video_game_state", Title = "Changer l'état d'un jeu vidéo")]
    [Description("Change l'état d'un jeu quand l'utilisateur le dit : toplay (« je l'ai » depuis envie, ou remis à jouer), playing (commencé ou " +
        "repris ; un jeu terminé qu'on rejoue repart de 0 %), done (terminé : avancement 100 % et la date du jour s'ajoute), dropped (abandonné, " +
        "seulement depuis en cours, raison facultative), wanted (envie, pas depuis la bibliothèque), notwanted (pas envie, raison facultative ; " +
        "pas depuis la bibliothèque). veryWanted règle « Très envie » d'un jeu en envie. hours, progress et lastPlayedOn mettent à jour le " +
        "temps de jeu quand l'utilisateur le donne (jeu de la bibliothèque seulement). " + StateHelp)]
    public static async Task<VideoGameDto> SetVideoGameState(IHttpContextAccessor accessor, VideoGameLibrary library, Guid gameId,
        [Description("toplay, playing, done, dropped, wanted ou notwanted ; vide = ne pas changer l'état.")] string? state = null,
        [Description("Pour dropped ou notwanted : la raison.")] string? reason = null,
        [Description("Pour wanted : « Très envie ».")] bool? veryWanted = null,
        [Description("Heures jouées au total (une décimale).")] decimal? hours = null,
        [Description("Avancement de 0 à 100.")] int? progress = null,
        [Description("Dernière partie (aaaa-mm-jj), jamais dans le futur.")] DateOnly? lastPlayedOn = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var id = household.HouseholdId;
        var game = (await library.GetAsync(id, gameId, ct)).OrNotFound("Jeu");
        var code = string.IsNullOrWhiteSpace(state) ? game.State : state.Trim();
        if (game.State != code)
        {
            game = code switch
            {
                "toplay" => await library.MarkToPlayAsync(id, gameId, ct),
                "playing" => await library.StartAsync(id, gameId, ct),
                "done" => await library.FinishAsync(id, gameId, ct),
                "dropped" => await library.DropAsync(id, gameId, AssistantRequest.Validated(new VideoGameReasonRequest(reason)).Reason, ct),
                "wanted" => await library.MarkWantedAsync(id, gameId, ct),
                "notwanted" => await library.MarkNotWantedAsync(id, gameId, AssistantRequest.Validated(new VideoGameReasonRequest(reason)).Reason, ct),
                _ => throw new ArgumentException("État : toplay, playing, done, dropped, wanted ou notwanted ; une suggestion passe par suggest_video_game."),
            };
        }
        if (veryWanted is { } very) game = await library.SetVeryWantedAsync(id, gameId, very, ct);
        if (hours is not null || progress is not null || lastPlayedOn is not null)
            game = await library.UpdateProgressAsync(id, gameId, AssistantRequest.Validated(new VideoGameProgressRequest(
                hours ?? game.OrNotFound("Jeu").HoursPlayed, progress ?? game.OrNotFound("Jeu").Progress,
                lastPlayedOn ?? game.OrNotFound("Jeu").LastPlayedOn)), ct);
        return game.OrNotFound("Jeu");
    }

    [McpServerTool(Name = "rate_video_game", Idempotent = true, Title = "Noter un jeu vidéo")]
    [Description("Enregistre la note actuelle (entier de 0 à 10 ; 0 est une note) et le commentaire d'un profil du foyer pour un jeu, " +
        "en remplaçant les précédents ; les deux vides retirent la note. L'utilisateur note pour lui et pour ses enfants : les profils " +
        "(id et nom) sont dans les notes de chaque jeu. Pas sur un jeu suggéré.")]
    public static async Task<VideoGameDto> RateVideoGame(IHttpContextAccessor accessor, VideoGameLibrary library, Guid gameId,
        [Description("L'id du profil du foyer.")] Guid memberProfileId,
        int? rating = null, string? comment = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new VideoGameRatingRequest(rating, comment));
        return (await library.RateAsync(household.HouseholdId, gameId, memberProfileId, request.Rating, request.Comment, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "set_video_game_image_from_url", Idempotent = true, Title = "Jaquette d'un jeu vidéo par URL")]
    [Description("Télécharge la jaquette d'un jeu et remplace la précédente.")]
    public static async Task<VideoGameDto> SetVideoGameImageFromUrl(IHttpContextAccessor accessor, VideoGameLibrary library, Guid gameId,
        [Description(CoverHelp)] string url, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.ReplaceImageFromUrlAsync(household.HouseholdId, gameId, url, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "refresh_video_game_igdb", Title = "Redemander les données IGDB")]
    [Description("Redemande tout de suite les données IGDB d'un jeu (note des joueurs et de la presse sur 100). Si IGDB a trouvé un autre jeu, " +
        "donnez l'adresse de la bonne page (https://www.igdb.com/games/hades) ou son numéro. Les champs vides de la fiche et la jaquette manquante sont remplis.")]
    public static async Task<VideoGameDto> RefreshVideoGameIgdb(IHttpContextAccessor accessor, VideoGameLibrary library, Guid gameId,
        [Description("Adresse de la page IGDB ou numéro ; vide = chercher à nouveau.")] string? igdb = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.RefreshIgdbAsync(household.HouseholdId, gameId, igdb, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "suggest_video_game", Title = "Suggérer un jeu vidéo")]
    [Description("Range une suggestion dans la liste « Suggérés » de la bibliothèque, avec sa raison, que l'utilisateur accepte (le jeu passe " +
        "en envie) ou refuse (pas envie). Lisez d'abord la bibliothèque (notes et commentaires de chaque profil, jeux « pas envie » et leur " +
        "raison) : ne suggérez jamais un jeu déjà présent, ni un jeu écarté, et seulement des jeux jouables sur une plateforme du foyer. " +
        "Donnez gameId pour suggérer un jeu déjà en envie ; sinon title crée le jeu suggéré. " + PlatformsHelp + " " + DuplicateHelp)]
    public static async Task<VideoGameDto> SuggestVideoGame(IHttpContextAccessor accessor, VideoGameLibrary library,
        [Description("Pourquoi ce jeu, en une ou deux phrases adressées à l'utilisateur (tutoiement), à partir des notes de chacun.")] string reason,
        [Description("Un jeu en envie de la bibliothèque ; vide = créer le jeu suggéré.")] Guid? gameId = null,
        [Description("Le titre (création).")] string? title = null,
        [Description(PlatformsHelp)] List<string>? platforms = null, [Description(GenresHelp)] List<string>? genres = null,
        int? minPlayers = null, int? maxPlayers = null, [Description(ModesHelp)] List<string>? modes = null, int? pegi = null,
        string? description = null,
        [Description(CoverHelp)] string? coverUrl = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        VideoGameDto suggested;
        if (gameId is { } id)
        {
            suggested = (await library.SuggestAsync(household.HouseholdId, id,
                AssistantRequest.Validated(new VideoGameSuggestionRequest(reason)).Reason, ct)).OrNotFound("Jeu");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Donnez gameId, ou title pour créer le jeu suggéré.");
            suggested = await library.CreateAsync(household.HouseholdId, AssistantRequest.Validated(new VideoGameCreateRequest(
                title, "suggested", Platforms: platforms, Genres: genres, MinPlayers: minPlayers, MaxPlayers: maxPlayers, Modes: modes,
                Pegi: pegi, Description: description, SuggestionReason: reason)), ct);
        }
        if (string.IsNullOrWhiteSpace(coverUrl)) return suggested;
        return (await library.ReplaceImageFromUrlAsync(household.HouseholdId, suggested.Id, coverUrl, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "accept_video_game_suggestion", Title = "Accepter une suggestion de jeu vidéo")]
    [Description("Accepte une suggestion en attente quand l'utilisateur le demande : le jeu passe en envie (la raison reste sur la fiche).")]
    public static async Task<VideoGameDto> AcceptVideoGameSuggestion(IHttpContextAccessor accessor, VideoGameLibrary library, Guid gameId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.AcceptSuggestionAsync(household.HouseholdId, gameId, ct)).OrNotFound("Jeu");
    }
}
