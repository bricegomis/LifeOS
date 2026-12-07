using LifeOS.Api.Files;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Infrastructure.Games;

namespace LifeOS.Api.Games;

public static class GamesModule
{
    /// <summary>Management code shared by the Board games endpoints and the assistant tools (ADR 0029).</summary>
    public static IServiceCollection AddGameLibraries(this IServiceCollection services) => services
        .AddScoped<GameLibrary>()
        .AddHostedService<BggRefresher>();

    public static IEndpointRouteBuilder MapGamesEndpoints(this IEndpointRouteBuilder app)
    {
        var games = app.MapGroup("/api/games/board-games").RequireAuthorization().WithTags("Jeux de société").AddRequestValidation();
        games.MapGet("/", async (string? state, string? q, int? players, int? maxMinutes, int? age, string? category, bool? loved,
                HouseholdContext household, GameLibrary library, CancellationToken ct) =>
            Results.Ok(await library.SearchAsync(household.HouseholdId, state, q, players, maxMinutes, age, category, loved == true, ct)))
            .Produces<List<BoardGameDto>>().ProducesValidationProblem();
        app.MapGet("/api/games/categories", async (HouseholdContext household, GameLibrary library, CancellationToken ct) =>
            Results.Ok(await library.CategoriesAsync(household.HouseholdId, ct)))
            .RequireAuthorization().WithTags("Jeux de société").Produces<List<string>>();
        games.MapGet("/{id:guid}", async (Guid id, HouseholdContext household, GameLibrary library, CancellationToken ct) =>
            Found(await library.GetAsync(household.HouseholdId, id, ct)))
            .Produces<BoardGameDto>().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/", async (BoardGameCreateRequest request, HouseholdContext household, GameLibrary library, CancellationToken ct) =>
        {
            var game = await library.CreateAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/games/board-games/{game.Id}", game);
        }).Produces<BoardGameDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        games.MapPut("/{id:guid}", async (Guid id, BoardGameRequest request, HouseholdContext household, GameLibrary library, CancellationToken ct) =>
            Found(await library.UpdateAsync(household.HouseholdId, id, request, ct)))
            .Produces<BoardGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, GameLibrary library, CancellationToken ct) =>
            await library.DeleteAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);

        // States
        games.MapPost("/{id:guid}/home", async (Guid id, HouseholdContext household, GameLibrary library, CancellationToken ct) =>
            Found(await library.MarkHomeAsync(household.HouseholdId, id, ct)))
            .Produces<BoardGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/wanted", async (Guid id, HouseholdContext household, GameLibrary library, CancellationToken ct) =>
            Found(await library.MarkWantedAsync(household.HouseholdId, id, ct)))
            .Produces<BoardGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPut("/{id:guid}/very-wanted", async (Guid id, BoardGameVeryWantedRequest request, HouseholdContext household,
                GameLibrary library, CancellationToken ct) =>
            Found(await library.SetVeryWantedAsync(household.HouseholdId, id, request.VeryWanted, ct)))
            .Produces<BoardGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/gone", async (Guid id, BoardGameGoneRequest request, HouseholdContext household, GameLibrary library,
                CancellationToken ct) =>
            Found(await library.MarkGoneAsync(household.HouseholdId, id, request, ct)))
            .Produces<BoardGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/not-wanted", async (Guid id, BoardGameReasonRequest request, HouseholdContext household,
                GameLibrary library, CancellationToken ct) =>
            Found(await library.MarkNotWantedAsync(household.HouseholdId, id, request.Reason, ct)))
            .Produces<BoardGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/suggestion", async (Guid id, BoardGameSuggestionRequest request, HouseholdContext household,
                GameLibrary library, CancellationToken ct) =>
            Found(await library.SuggestAsync(household.HouseholdId, id, request.Reason, ct)))
            .Produces<BoardGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/accept", async (Guid id, HouseholdContext household, GameLibrary library, CancellationToken ct) =>
            Found(await library.AcceptSuggestionAsync(household.HouseholdId, id, ct)))
            .Produces<BoardGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Household ratings
        games.MapPut("/{id:guid}/ratings/{profileId:guid}", async (Guid id, Guid profileId, BoardGameRatingRequest request,
                HouseholdContext household, GameLibrary library, CancellationToken ct) =>
            Found(await library.RateAsync(household.HouseholdId, id, profileId, request.Rating, request.Comment, ct)))
            .Produces<BoardGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // BoardGameGeek
        games.MapPost("/{id:guid}/bgg", async (Guid id, BoardGameBggRequest request, HouseholdContext household, GameLibrary library,
                CancellationToken ct) =>
            Found(await library.RefreshBggAsync(household.HouseholdId, id, request.Bgg, ct)))
            .Produces<BoardGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Box
        games.MapGet("/{id:guid}/image", async (Guid id, HouseholdContext household, HttpContext context, GameLibrary library,
            GameImageStorage storage, CancellationToken ct) =>
        {
            var (path, contentType) = await library.ImageAsync(household.HouseholdId, id, ct);
            return storage.Serve(context, path, contentType);
        });
        games.MapPut("/{id:guid}/image", async (Guid id, HttpRequest request, HouseholdContext household, GameLibrary library, CancellationToken ct) =>
        {
            var file = await request.ReadFileAsync("image", "Sélectionnez une image.", ct);
            await using var content = file.OpenReadStream();
            return Found(await library.ReplaceImageAsync(household.HouseholdId, id, content, file.Length, file.ContentType, ct));
        }).WithUploadLimit().Produces<BoardGameDto>().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapDelete("/{id:guid}/image", async (Guid id, HouseholdContext household, GameLibrary library, CancellationToken ct) =>
            await library.RemoveImageAsync(household.HouseholdId, id, ct) is null ? Results.NotFound() : Results.NoContent())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }

    private static IResult Found<T>(T? value) where T : class => value is null ? Results.NotFound() : Results.Ok(value);
}
