using LifeOS.Api.Files;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Infrastructure.VideoGames;

namespace LifeOS.Api.VideoGames;

public static class VideoGamesModule
{
    /// <summary>Management code shared by the Video games endpoints and the assistant tools (ADR 0042).</summary>
    public static IServiceCollection AddVideoGameLibraries(this IServiceCollection services) => services.AddScoped<VideoGameLibrary>().AddHostedService<IgdbRefresher>();

    public static IEndpointRouteBuilder MapVideoGamesEndpoints(this IEndpointRouteBuilder app)
    {
        var games = app.MapGroup("/api/video-games/games").RequireAuthorization().WithTags("Jeux vidéo").AddRequestValidation();
        games.MapGet("/", async (string? state, string? q, string? platform, string? genre, string? mode, int? pegi, bool? loved,
                HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            Results.Ok(await library.SearchAsync(household.HouseholdId, state, q, platform, genre, mode, pegi, loved == true, ct)))
            .Produces<List<VideoGameDto>>().ProducesValidationProblem();
        app.MapGet("/api/video-games/genres", async (HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            Results.Ok(await library.GenresAsync(household.HouseholdId, ct)))
            .RequireAuthorization().WithTags("Jeux vidéo").Produces<List<string>>();
        games.MapGet("/{id:guid}", async (Guid id, HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.GetAsync(household.HouseholdId, id, ct)))
            .Produces<VideoGameDto>().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/", async (VideoGameCreateRequest request, HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
        {
            var game = await library.CreateAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/video-games/games/{game.Id}", game);
        }).Produces<VideoGameDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        games.MapPut("/{id:guid}", async (Guid id, VideoGameRequest request, HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.UpdateAsync(household.HouseholdId, id, request, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            await library.DeleteAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);

        // States
        games.MapPost("/{id:guid}/wanted", async (Guid id, HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.MarkWantedAsync(household.HouseholdId, id, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/to-play", async (Guid id, HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.MarkToPlayAsync(household.HouseholdId, id, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/start", async (Guid id, HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.StartAsync(household.HouseholdId, id, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/finish", async (Guid id, HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.FinishAsync(household.HouseholdId, id, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/drop", async (Guid id, VideoGameReasonRequest request, HouseholdContext household, VideoGameLibrary library,
                CancellationToken ct) =>
            Found(await library.DropAsync(household.HouseholdId, id, request.Reason, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/not-wanted", async (Guid id, VideoGameReasonRequest request, HouseholdContext household,
                VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.MarkNotWantedAsync(household.HouseholdId, id, request.Reason, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPut("/{id:guid}/very-wanted", async (Guid id, VideoGameVeryWantedRequest request, HouseholdContext household,
                VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.SetVeryWantedAsync(household.HouseholdId, id, request.VeryWanted, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/suggestion", async (Guid id, VideoGameSuggestionRequest request, HouseholdContext household,
                VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.SuggestAsync(household.HouseholdId, id, request.Reason, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapPost("/{id:guid}/accept", async (Guid id, HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.AcceptSuggestionAsync(household.HouseholdId, id, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Play time and progress
        games.MapPut("/{id:guid}/progress", async (Guid id, VideoGameProgressRequest request, HouseholdContext household,
                VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.UpdateProgressAsync(household.HouseholdId, id, request, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // IGDB: ask again, with the right page when the game was matched with another one
        games.MapPost("/{id:guid}/igdb", async (Guid id, VideoGameIgdbRequest request, HouseholdContext household, VideoGameLibrary library,
                CancellationToken ct) =>
            Found(await library.RefreshIgdbAsync(household.HouseholdId, id, request.Igdb, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Household ratings
        games.MapPut("/{id:guid}/ratings/{profileId:guid}", async (Guid id, Guid profileId, VideoGameRatingRequest request,
                HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            Found(await library.RateAsync(household.HouseholdId, id, profileId, request.Rating, request.Comment, ct)))
            .Produces<VideoGameDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Cover
        games.MapGet("/{id:guid}/image", async (Guid id, HouseholdContext household, HttpContext context, VideoGameLibrary library,
            VideoGameImageStorage storage, CancellationToken ct) =>
        {
            var (path, contentType) = await library.ImageAsync(household.HouseholdId, id, ct);
            return storage.Serve(context, path, contentType);
        });
        games.MapPut("/{id:guid}/image", async (Guid id, HttpRequest request, HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
        {
            var file = await request.ReadFileAsync("image", "Sélectionnez une image.", ct);
            await using var content = file.OpenReadStream();
            return Found(await library.ReplaceImageAsync(household.HouseholdId, id, content, file.Length, file.ContentType, ct));
        }).WithUploadLimit().Produces<VideoGameDto>().ProducesProblem(StatusCodes.Status404NotFound);
        games.MapDelete("/{id:guid}/image", async (Guid id, HouseholdContext household, VideoGameLibrary library, CancellationToken ct) =>
            await library.RemoveImageAsync(household.HouseholdId, id, ct) is null ? Results.NotFound() : Results.NoContent())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }

    private static IResult Found<T>(T? value) where T : class => value is null ? Results.NotFound() : Results.Ok(value);
}
