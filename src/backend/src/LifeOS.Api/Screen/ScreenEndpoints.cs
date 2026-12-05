using LifeOS.Api.Files;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Infrastructure.Persistence;
using LifeOS.Infrastructure.Screen;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Screen;

public static class ScreenModule
{
    /// <summary>Management code shared by the Films and series endpoints and the assistant tools (ADR 0025).</summary>
    public static IServiceCollection AddScreenLibraries(this IServiceCollection services) => services
        .AddScoped<ScreenProfiles>()
        .AddScoped<ScreenLibrary>()
        .AddHostedService<PublicRatingsRefresher>();

    public static IEndpointRouteBuilder MapScreenEndpoints(this IEndpointRouteBuilder app)
    {
        var titles = app.MapGroup("/api/screen/titles").RequireAuthorization().WithTags("Films et séries").AddRequestValidation();
        titles.MapGet("/", async (string? state, string? q, string? kind, string? genre, string? production, HouseholdContext household,
                ScreenLibrary library, CancellationToken ct) =>
            Results.Ok(await library.SearchAsync(household.HouseholdId, state, q, kind, genre, production, ct)))
            .Produces<List<ScreenTitleDto>>().ProducesValidationProblem();
        titles.MapGet("/genres", async (HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            Results.Ok(await library.GenresAsync(household.HouseholdId, ct))).Produces<List<string>>();
        titles.MapGet("/{id:guid}", async (Guid id, HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            Found(await library.GetAsync(household.HouseholdId, id, ct)))
            .Produces<ScreenTitleDto>().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPost("/", async (ScreenTitleCreateRequest request, HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
        {
            var title = await library.CreateAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/screen/titles/{title.Id}", title);
        }).Produces<ScreenTitleDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        titles.MapPut("/{id:guid}", async (Guid id, ScreenTitleRequest request, HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            Found(await library.UpdateAsync(household.HouseholdId, id, request, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            await library.DeleteAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);

        // Seasons and episodes
        titles.MapPost("/{id:guid}/seasons", async (Guid id, ScreenSeasonCreateRequest request, HouseholdContext household,
                ScreenLibrary library, CancellationToken ct) =>
            Found(await library.AddSeasonAsync(household.HouseholdId, id, request.EpisodeCount, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPut("/{id:guid}/seasons/{season:int}/episodes", async (Guid id, int season, ScreenEpisodesRequest request,
                HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            Found(await library.UpsertEpisodesAsync(household.HouseholdId, id, season, request, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPut("/{id:guid}/seasons/{season:int}/rating", async (Guid id, int season, ScreenSeasonRatingRequest request,
                HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            Found(await library.RateSeasonAsync(household.HouseholdId, id, season, request.Rating, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapDelete("/{id:guid}/seasons/{season:int}", async (Guid id, int season, HouseholdContext household, ScreenLibrary library,
                CancellationToken ct) =>
            Found(await library.RemoveSeasonAsync(household.HouseholdId, id, season, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPut("/{id:guid}/episodes/{episodeId:guid}", async (Guid id, Guid episodeId, ScreenEpisodeRequest request,
                HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            Found(await library.UpdateEpisodeAsync(household.HouseholdId, id, episodeId, request, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapDelete("/{id:guid}/episodes/{episodeId:guid}", async (Guid id, Guid episodeId, HouseholdContext household,
                ScreenLibrary library, CancellationToken ct) =>
            Found(await library.RemoveEpisodeAsync(household.HouseholdId, id, episodeId, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPost("/{id:guid}/episodes/{episodeId:guid}/tick", async (Guid id, Guid episodeId, ScreenTickRequest request,
                HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            Found(await library.TickAsync(household.HouseholdId, id, episodeId, request, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapDelete("/{id:guid}/episodes/{episodeId:guid}/tick", async (Guid id, Guid episodeId, HouseholdContext household,
                ScreenLibrary library, CancellationToken ct) =>
            Found(await library.UntickAsync(household.HouseholdId, id, episodeId, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Viewings
        titles.MapPost("/{id:guid}/finish", async (Guid id, ScreenFinishRequest request, HouseholdContext household, ScreenLibrary library,
                CancellationToken ct) =>
            Found(await library.FinishAsync(household.HouseholdId, id, request, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPost("/{id:guid}/abandon", async (Guid id, ScreenAbandonRequest request, HouseholdContext household, ScreenLibrary library,
                CancellationToken ct) =>
            Found(await library.AbandonAsync(household.HouseholdId, id, request, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPost("/{id:guid}/seen", async (Guid id, ScreenProfilesRequest request, HouseholdContext household, ScreenLibrary library,
                CancellationToken ct) =>
            Found(await library.MarkSeenAsync(household.HouseholdId, id, request.ProfileIds, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPost("/{id:guid}/unseen", async (Guid id, ScreenProfilesRequest request, HouseholdContext household, ScreenLibrary library,
                CancellationToken ct) =>
            Found(await library.UnmarkSeenAsync(household.HouseholdId, id, request.ProfileIds, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPost("/{id:guid}/resume", async (Guid id, HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            Found(await library.ResumeAsync(household.HouseholdId, id, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPost("/{id:guid}/rewatch", async (Guid id, ScreenDayRequest request, HouseholdContext household, ScreenLibrary library,
                CancellationToken ct) =>
            Found(await library.RewatchAsync(household.HouseholdId, id, request.Day, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPost("/{id:guid}/viewings", async (Guid id, ScreenPastViewingRequest request, HouseholdContext household,
                ScreenLibrary library, CancellationToken ct) =>
            Found(await library.AddPastViewingAsync(household.HouseholdId, id, request, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPut("/{id:guid}/viewings/{viewingId:guid}", async (Guid id, Guid viewingId, ScreenViewingUpdateRequest request,
                HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            Found(await library.UpdateViewingAsync(household.HouseholdId, id, viewingId, request, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapDelete("/{id:guid}/viewings/{viewingId:guid}", async (Guid id, Guid viewingId, HouseholdContext household,
                ScreenLibrary library, CancellationToken ct) =>
            Found(await library.RemoveViewingAsync(household.HouseholdId, id, viewingId, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Marks and suggestions
        titles.MapPost("/{id:guid}/not-wanted", async (Guid id, ScreenReasonRequest request, HouseholdContext household, ScreenLibrary library,
                CancellationToken ct) =>
            Found(await library.MarkNotWantedAsync(household.HouseholdId, id, request.Reason, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapDelete("/{id:guid}/not-wanted", async (Guid id, HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            Found(await library.ClearNotWantedAsync(household.HouseholdId, id, ct)))
            .Produces<ScreenTitleDto>().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPost("/{id:guid}/suggestion", async (Guid id, ScreenSuggestionRequest request, HouseholdContext household,
                ScreenLibrary library, CancellationToken ct) =>
            Found(await library.SuggestAsync(household.HouseholdId, id, request, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapPost("/{id:guid}/accept", async (Guid id, HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            Found(await library.AcceptSuggestionAsync(household.HouseholdId, id, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Public ratings (ADR 0027)
        titles.MapPost("/{id:guid}/ratings", async (Guid id, ScreenRatingsRefreshRequest request, HouseholdContext household,
                ScreenLibrary library, CancellationToken ct) =>
            Found(await library.RefreshRatingsAsync(household.HouseholdId, id, request.TmdbId, ct)))
            .Produces<ScreenTitleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Poster
        titles.MapGet("/{id:guid}/image", async (Guid id, HouseholdContext household, HttpContext context, ScreenLibrary library,
            ScreenImageStorage storage, CancellationToken ct) =>
        {
            var (path, contentType) = await library.ImageAsync(household.HouseholdId, id, ct);
            return storage.Serve(context, path, contentType);
        });
        titles.MapPut("/{id:guid}/image", async (Guid id, HttpRequest request, HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
        {
            var file = await request.ReadFileAsync("image", "Sélectionnez une image.", ct);
            await using var content = file.OpenReadStream();
            return Found(await library.ReplaceImageAsync(household.HouseholdId, id, content, file.Length, file.ContentType, ct));
        }).WithUploadLimit().Produces<ScreenTitleDto>().ProducesProblem(StatusCodes.Status404NotFound);
        titles.MapDelete("/{id:guid}/image", async (Guid id, HouseholdContext household, ScreenLibrary library, CancellationToken ct) =>
            await library.RemoveImageAsync(household.HouseholdId, id, ct) is null ? Results.NotFound() : Results.NoContent())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }

    private static IResult Found<T>(T? value) where T : class => value is null ? Results.NotFound() : Results.Ok(value);
}

/// <summary>
/// Who watches. A title belongs to the household (ADR 0025); its viewings name the profiles who saw them. The main profile
/// (the household's first one) is the user's: the library's states are theirs, and a series is followed by them.
/// </summary>
public sealed class ScreenProfiles(LifeOSDbContext db)
{
    public async Task<HouseholdProfiles> AllAsync(Guid householdId, CancellationToken ct)
    {
        var all = await db.MemberProfiles.Where(p => p.HouseholdId == householdId)
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).Select(p => new { p.Id, p.DisplayName }).ToListAsync(ct);
        return new HouseholdProfiles(all.Select(p => p.Id).ToList(), all.ToDictionary(p => p.Id, p => p.DisplayName));
    }
}

/// <summary>The household's profiles, the main one first, with their names.</summary>
public sealed record HouseholdProfiles(List<Guid> Ids, IReadOnlyDictionary<Guid, string> Names)
{
    public Guid Main => Ids.Count > 0 ? Ids[0] : throw new ArgumentException("Aucun profil dans ton foyer.");

    public IEnumerable<Guid> Others => Ids.Skip(1);

    /// <summary>The profiles given, each of the household; none = the main profile.</summary>
    public List<Guid> Pick(IEnumerable<Guid>? ids)
    {
        var list = ids?.Distinct().ToList() ?? [];
        if (list.Count == 0) return [Main];
        if (list.Any(id => !Ids.Contains(id))) throw new ArgumentException("Profil introuvable dans ton foyer.");
        return list;
    }
}
