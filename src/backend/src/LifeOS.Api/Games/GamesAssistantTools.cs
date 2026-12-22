using System.ComponentModel;
using LifeOS.Api.Assistant;
using ModelContextProtocol.Server;

namespace LifeOS.Api.Games;

/// <summary>
/// Board games tools for the assistant (ADR 0011, ADR 0029): the household's game library, extensions, states, ratings per
/// profile, boxes and suggestions, through the same library as the endpoints. Advising what to play tonight is the assistant's
/// job, from these reads, and writes nothing; the API only asks BoardGameGeek for its rating, the card's empty fields and a box.
/// </summary>
[McpServerToolType]
public sealed class GamesAssistantTools
{
    public const string StateHelp = "États : home (à la maison), wanted (envie : on aimerait l'avoir ; veryWanted le met en tête), " +
        "suggested (suggéré par Claude, en attente de réponse), gone (plus à la maison : vendu, donné ou perdu, le jeu garde ses notes), " +
        "notwanted (pas envie : écarté exprès, à ne plus proposer ; tenir compte de sa raison).";
    public const string CategoriesHelp = "Catégories libres du foyer (Coopératif, Ambiance, Stratégie, Cartes…), 10 au plus ; réutilisez " +
        "l'orthographe de list_board_game_categories.";
    public const string DuplicateHelp = "Avant de créer ou de suggérer un jeu, cherchez-le avec search_board_games (state = any) : s'il " +
        "existe déjà, ne le recréez pas ; en cas de doute sur un doublon, demandez à l'utilisateur.";
    public const string BoxHelp = "Adresse https de la photo de la boîte (JPEG, PNG ou WebP, 10 Mo maximum) ; l'image elle-même, pas la page qui la contient.";
    public const string CardHelp = "Les champs vides sont remplis par BoardGameGeek quand il trouve le jeu (joueurs, durée, âge, année, " +
        "auteurs, éditeur, boîte) ; une valeur donnée n'est jamais remplacée.";
    public const string DescriptionHelp = "Description du jeu : thème, but et déroulement d'une partie, en quelques phrases en français " +
        "(distincte des notes du foyer).";

    [McpServerTool(Name = "search_board_games", ReadOnly = true, Title = "Chercher des jeux de société")]
    [Description("Cherche dans la ludothèque du foyer (nom, auteurs, catégories et noms des extensions, sans tenir compte des accents ni " +
        "des majuscules ; chaque mot doit être trouvé). Chaque jeu vient avec ses infos, sa note et son commentaire par profil du foyer " +
        "(avec l'id et le nom du profil), la moyenne du foyer, « aimé de tous » (chaque profil l'a noté 7 ou plus), la note BoardGameGeek " +
        "et ses extensions. Une extension du même état que son jeu de base est seulement dans la liste de son jeu de base. Pour conseiller " +
        "quoi sortir ce soir, cherchez parmi state = home avec players, maxMinutes et age, puis choisissez d'après les notes. " + StateHelp)]
    public static async Task<List<BoardGameDto>> SearchBoardGames(IHttpContextAccessor accessor, GameLibrary library,
        [Description("Texte cherché ; vide = tous.")] string? query = null,
        [Description("home (par défaut), wanted, suggested, gone, notwanted, ou any (tous les jeux et toutes les extensions).")] string? state = null,
        [Description("Jouable à ce nombre de joueurs (6 = 6 et plus).")] int? players = null,
        [Description("Partie de cette durée en minutes au plus.")] int? maxMinutes = null,
        [Description("Jouable dès cet âge (âge minimum du jeu au plus celui-là).")] int? age = null,
        string? category = null,
        [Description("true : seulement les jeux aimés de tous.")] bool loved = false,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.SearchAsync(household.HouseholdId, state, query, players, maxMinutes, age, category, loved, ct);
    }

    [McpServerTool(Name = "get_board_game", ReadOnly = true, Title = "Jeu de société")]
    [Description("Un jeu de la ludothèque avec ses infos, ses notes par profil, sa note BoardGameGeek, son jeu de base s'il est une " +
        "extension, et ses extensions.")]
    public static async Task<BoardGameDto> GetBoardGame(IHttpContextAccessor accessor, GameLibrary library, Guid gameId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.GetAsync(household.HouseholdId, gameId, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "list_board_game_categories", ReadOnly = true, Title = "Catégories des jeux de société")]
    [Description("Les catégories déjà utilisées par les jeux du foyer.")]
    public static async Task<List<string>> ListBoardGameCategories(IHttpContextAccessor accessor, GameLibrary library, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await library.CategoriesAsync(household.HouseholdId, ct);
    }

    [McpServerTool(Name = "create_board_game", Title = "Ajouter un jeu de société")]
    [Description("Ajoute un jeu à la ludothèque, à la maison par défaut, ou une extension (baseGameId : le jeu de base, qui n'est pas " +
        "lui-même une extension). Pour une photo d'étagère ou une liste de noms, appelez cet outil une fois par jeu, avec ses catégories. " +
        "Pour proposer un jeu, utilisez plutôt suggest_board_game. " + CardHelp + " " + DuplicateHelp)]
    public static async Task<BoardGameDto> CreateBoardGame(IHttpContextAccessor accessor, GameLibrary library,
        [Description("Le nom du jeu tel qu'il est vendu en France (« Les Aventuriers du Rail : Europe »).")] string name,
        [Description("home (par défaut), wanted ou notwanted.")] string? state = null,
        [Description("Pour une extension : l'id du jeu de base.")] Guid? baseGameId = null,
        int? minPlayers = null, int? maxPlayers = null,
        [Description("Durée d'une partie en minutes ; une seule valeur : minMinutes = maxMinutes.")] int? minMinutes = null,
        int? maxMinutes = null,
        [Description("Âge minimum.")] int? minAge = null,
        int? year = null,
        [Description("Auteurs, séparés par des virgules.")] string? authors = null,
        string? publisher = null,
        [Description(CategoriesHelp)] List<string>? categories = null,
        [Description("Notes libres (règles maison, pièces manquantes…).")] string? notes = null,
        [Description(DescriptionHelp)] string? description = null,
        [Description("Pour state = wanted : « Très envie ».")] bool veryWanted = false,
        [Description(BoxHelp)] string? boxUrl = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var code = string.IsNullOrWhiteSpace(state) ? "home" : state.Trim();
        if (code == "suggested") throw new ArgumentException("Pour proposer un jeu, utilisez suggest_board_game.");
        var created = await library.CreateAsync(household.HouseholdId, AssistantRequest.Validated(new BoardGameCreateRequest(
            name, code, baseGameId, minPlayers, maxPlayers, minMinutes, maxMinutes, minAge, year, authors, publisher, categories, notes,
            Description: description, VeryWanted: veryWanted)), ct);
        if (string.IsNullOrWhiteSpace(boxUrl)) return created;
        return (await library.ReplaceImageFromUrlAsync(household.HouseholdId, created.Id, boxUrl, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "update_board_game", Idempotent = true, Title = "Modifier un jeu de société")]
    [Description("Remplace la fiche d'un jeu (un champ omis devient vide ; l'état et les notes ne changent pas). Changer le nom fait " +
        "rechercher le jeu à nouveau sur BoardGameGeek. baseGameId vide fait d'une extension un jeu de base ; un jeu qui a des extensions " +
        "reste un jeu de base.")]
    public static async Task<BoardGameDto> UpdateBoardGame(IHttpContextAccessor accessor, GameLibrary library, Guid gameId, string name,
        [Description("Pour une extension : l'id du jeu de base.")] Guid? baseGameId = null,
        int? minPlayers = null, int? maxPlayers = null, int? minMinutes = null, int? maxMinutes = null, int? minAge = null, int? year = null,
        string? authors = null, string? publisher = null, [Description(CategoriesHelp)] List<string>? categories = null, string? notes = null,
        [Description(DescriptionHelp)] string? description = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new BoardGameRequest(name, minPlayers, maxPlayers, minMinutes, maxMinutes, minAge, year,
            authors, publisher, categories, notes, description, baseGameId));
        return (await library.UpdateAsync(household.HouseholdId, gameId, request, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "set_board_game_state", Title = "Changer l'état d'un jeu de société")]
    [Description("Change l'état d'un jeu quand l'utilisateur le dit : home (« je l'ai », depuis envie, plus à la maison ou pas envie), " +
        "wanted (envie, depuis plus à la maison, pas envie ou suggéré ; pas depuis la maison), gone (plus à la maison, seulement depuis la " +
        "maison, avec jour et raison facultatifs), notwanted (pas envie, raison facultative ; pas depuis la maison). veryWanted règle " +
        "« Très envie » d'un jeu en envie. " + StateHelp)]
    public static async Task<BoardGameDto> SetBoardGameState(IHttpContextAccessor accessor, GameLibrary library, Guid gameId,
        [Description("home, wanted, gone ou notwanted.")] string state,
        [Description("Pour gone : le jour (aaaa-mm-jj), jamais dans le futur.")] DateOnly? day = null,
        [Description("Pour gone ou notwanted : la raison.")] string? reason = null,
        [Description("Pour wanted : « Très envie ».")] bool? veryWanted = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var id = household.HouseholdId;
        var game = (await library.GetAsync(id, gameId, ct)).OrNotFound("Jeu");
        var code = state.Trim();
        if (game.State != code)
        {
            game = code switch
            {
                "home" => await library.MarkHomeAsync(id, gameId, ct),
                "wanted" => await library.MarkWantedAsync(id, gameId, ct),
                "gone" => await library.MarkGoneAsync(id, gameId, AssistantRequest.Validated(new BoardGameGoneRequest(day, reason)), ct),
                "notwanted" => await library.MarkNotWantedAsync(id, gameId,
                    AssistantRequest.Validated(new BoardGameReasonRequest(reason)).Reason, ct),
                _ => throw new ArgumentException("État : home, wanted, gone ou notwanted ; une suggestion passe par suggest_board_game."),
            };
        }
        if (veryWanted is { } very) game = await library.SetVeryWantedAsync(id, gameId, very, ct);
        return game.OrNotFound("Jeu");
    }

    [McpServerTool(Name = "rate_board_game", Idempotent = true, Title = "Noter un jeu de société")]
    [Description("Enregistre la note actuelle (entier de 0 à 10 ; 0 est une note) et le commentaire d'un profil du foyer pour un jeu, " +
        "en remplaçant les précédents ; les deux vides retirent la note. L'utilisateur note pour lui et pour ses enfants : les profils " +
        "(id et nom) sont dans les notes de chaque jeu. Pas sur un jeu suggéré.")]
    public static async Task<BoardGameDto> RateBoardGame(IHttpContextAccessor accessor, GameLibrary library, Guid gameId,
        [Description("L'id du profil du foyer.")] Guid memberProfileId,
        int? rating = null, string? comment = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new BoardGameRatingRequest(rating, comment));
        return (await library.RateAsync(household.HouseholdId, gameId, memberProfileId, request.Rating, request.Comment, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "set_board_game_image_from_url", Idempotent = true, Title = "Boîte d'un jeu par URL")]
    [Description("Télécharge la photo de la boîte d'un jeu et remplace la précédente.")]
    public static async Task<BoardGameDto> SetBoardGameImageFromUrl(IHttpContextAccessor accessor, GameLibrary library, Guid gameId,
        [Description(BoxHelp)] string url, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.ReplaceImageFromUrlAsync(household.HouseholdId, gameId, url, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "refresh_board_game_bgg", Title = "Redemander la note BoardGameGeek")]
    [Description("Redemande tout de suite la note BoardGameGeek d'un jeu. Si BGG a trouvé un autre jeu, donnez l'adresse de la bonne page " +
        "(https://boardgamegeek.com/boardgame/13/catan) ou son numéro. Les champs vides de la fiche et la boîte manquante sont remplis.")]
    public static async Task<BoardGameDto> RefreshBoardGameBgg(IHttpContextAccessor accessor, GameLibrary library, Guid gameId,
        [Description("Adresse de la page BGG ou numéro ; vide = chercher à nouveau.")] string? bgg = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.RefreshBggAsync(household.HouseholdId, gameId, bgg, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "suggest_board_game", Title = "Suggérer un jeu de société")]
    [Description("Range une suggestion dans la liste « Suggérés » de la ludothèque, avec sa raison, que l'utilisateur accepte (le jeu passe " +
        "en envie) ou refuse (pas envie). Lisez d'abord la ludothèque (notes et commentaires de chaque profil, jeux « pas envie » et leur " +
        "raison) : ne suggérez jamais un jeu déjà présent, ni un jeu écarté. Donnez gameId pour suggérer un jeu déjà en envie ; sinon name " +
        "crée le jeu suggéré. " + DuplicateHelp)]
    public static async Task<BoardGameDto> SuggestBoardGame(IHttpContextAccessor accessor, GameLibrary library,
        [Description("Pourquoi ce jeu, en une ou deux phrases adressées à l'utilisateur (tutoiement), à partir des notes de chacun.")] string reason,
        [Description("Un jeu en envie de la ludothèque ; vide = créer le jeu suggéré.")] Guid? gameId = null,
        [Description("Le nom (création).")] string? name = null,
        int? minPlayers = null, int? maxPlayers = null, int? minMinutes = null, int? maxMinutes = null, int? minAge = null,
        [Description(CategoriesHelp)] List<string>? categories = null,
        [Description(DescriptionHelp)] string? description = null,
        [Description(BoxHelp)] string? boxUrl = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        BoardGameDto suggested;
        if (gameId is { } id)
        {
            suggested = (await library.SuggestAsync(household.HouseholdId, id,
                AssistantRequest.Validated(new BoardGameSuggestionRequest(reason)).Reason, ct)).OrNotFound("Jeu");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Donnez gameId, ou name pour créer le jeu suggéré.");
            suggested = await library.CreateAsync(household.HouseholdId, AssistantRequest.Validated(new BoardGameCreateRequest(
                name, "suggested", null, minPlayers, maxPlayers, minMinutes, maxMinutes, minAge, Categories: categories,
                Description: description, SuggestionReason: reason)), ct);
        }
        if (string.IsNullOrWhiteSpace(boxUrl)) return suggested;
        return (await library.ReplaceImageFromUrlAsync(household.HouseholdId, suggested.Id, boxUrl, ct)).OrNotFound("Jeu");
    }

    [McpServerTool(Name = "accept_board_game_suggestion", Title = "Accepter une suggestion de jeu")]
    [Description("Accepte une suggestion en attente quand l'utilisateur le demande : le jeu passe en envie (la raison reste sur la fiche).")]
    public static async Task<BoardGameDto> AcceptBoardGameSuggestion(IHttpContextAccessor accessor, GameLibrary library, Guid gameId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await library.AcceptSuggestionAsync(household.HouseholdId, gameId, ct)).OrNotFound("Jeu");
    }
}
