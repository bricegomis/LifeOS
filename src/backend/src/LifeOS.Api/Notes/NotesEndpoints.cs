using LifeOS.Api.Households;
using LifeOS.Api.Validation;

namespace LifeOS.Api.Notes;

/// <summary>The account's notes (ADR 0046), private to it.</summary>
public static class NotesEndpoints
{
    public static IEndpointRouteBuilder MapNoteEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/notes").RequireAuthorization().WithTags("Notes").AddRequestValidation();
        g.MapGet("/pages", async (string? query, string? tag, Guid? projectId, string? state, HouseholdContext owner, NoteLibrary notes, CancellationToken ct) =>
            Results.Ok(await notes.ListAsync(owner, query, tag, projectId, state, ct)))
            .Produces<List<NoteSummaryDto>>().ProducesValidationProblem();
        g.MapGet("/tags", async (HouseholdContext owner, NoteLibrary notes, CancellationToken ct) => Results.Ok(await notes.TagsAsync(owner, ct)))
            .Produces<List<string>>();
        g.MapGet("/pages/{id:guid}", async (Guid id, HouseholdContext owner, NoteLibrary notes, CancellationToken ct) =>
            Found(await notes.GetAsync(owner, id, ct))).Produces<NoteDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/pages", async (NoteCreateRequest request, HouseholdContext owner, NoteLibrary notes, CancellationToken ct) =>
        {
            var note = await notes.CreateAsync(owner, request, ct);
            return Results.Created($"/api/notes/pages/{note.Id}", note);
        }).Produces<NoteDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        g.MapPut("/pages/{id:guid}", async (Guid id, NoteWriteRequest request, HouseholdContext owner, NoteLibrary notes, CancellationToken ct) =>
            Found(await notes.WriteAsync(owner, id, request, ct)))
            .Produces<NoteDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        g.MapPost("/pages/{id:guid}/move", async (Guid id, NoteMoveRequest request, HouseholdContext owner, NoteLibrary notes, CancellationToken ct) =>
            Found(await notes.MoveAsync(owner, id, request.ParentId, ct)))
            .Produces<NoteDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/pages/{id:guid}/favorite", async (Guid id, NoteFavoriteRequest request, HouseholdContext owner, NoteLibrary notes, CancellationToken ct) =>
            Found(await notes.SetFavoriteAsync(owner, id, request.Favorite, ct)))
            .Produces<NoteDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/pages/{id:guid}/project", async (Guid id, NoteProjectRequest request, HouseholdContext owner, NoteLibrary notes, CancellationToken ct) =>
            Found(await notes.SetProjectAsync(owner, id, request.ProjectId, ct)))
            .Produces<NoteDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/pages/{id:guid}/archive", async (Guid id, HouseholdContext owner, NoteLibrary notes, CancellationToken ct) =>
            Found(await notes.ArchiveAsync(owner, id, ct))).Produces<NoteDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/pages/{id:guid}/restore", async (Guid id, HouseholdContext owner, NoteLibrary notes, CancellationToken ct) =>
            Found(await notes.RestoreAsync(owner, id, ct))).Produces<NoteDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/pages/{id:guid}", async (Guid id, HouseholdContext owner, NoteLibrary notes, CancellationToken ct) =>
            await notes.DeleteAsync(owner, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }

    private static IResult Found(NoteDto? note) => note is null ? Results.NotFound() : Results.Ok(note);
}
