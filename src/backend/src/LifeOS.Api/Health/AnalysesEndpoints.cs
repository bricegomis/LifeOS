using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Application.Health;
using LifeOS.Application.Health.Contracts;
using LifeOS.Domain.Health;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Health;

/// <param name="FrequencyMonths">Months between two measures, 0 = once.</param>
/// <param name="Panels">Panel names, e.g. "Bilan fer".</param>
/// <param name="Description">What it measures and what it is used for.</param>
/// <param name="WhenLow">What a value below the range can mean.</param>
/// <param name="WhenHigh">What a value above the range can mean.</param>
public sealed record MarkerRequest(
    [property: Required, StringLength(100)] string Name,
    [property: Required, StringLength(30)] string Unit,
    decimal? LabMin, decimal? LabMax, decimal? TargetMin, decimal? TargetMax,
    [property: Range(0, 120)] int FrequencyMonths,
    IReadOnlyList<string>? Panels,
    [property: StringLength(Marker.MaxTextLength)] string? Description = null,
    [property: StringLength(Marker.MaxTextLength)] string? WhenLow = null,
    [property: StringLength(Marker.MaxTextLength)] string? WhenHigh = null);

/// <param name="TargetMin">Personal target replacing the catalogue's; both empty = the catalogue's.</param>
/// <param name="TargetReason">Why ("cible de mon cardiologue").</param>
/// <param name="FrequencyMonths">Months between two measures (0 = once); null = the catalogue's.</param>
public sealed record MarkerSettingsRequest(decimal? TargetMin, decimal? TargetMax,
    [property: StringLength(Marker.MaxReasonLength)] string? TargetReason, [property: Range(0, 120)] int? FrequencyMonths);

/// <param name="CatalogKey">The catalogue entry the own marker becomes (ADR 0033).</param>
public sealed record MarkerLinkRequest([property: Required, StringLength(80)] string CatalogKey);

/// <param name="Value">As written on the report.</param>
/// <param name="Unit">As written on the report; the marker's unit when omitted. Another accepted unit is converted on read.</param>
/// <param name="LabMin">The range printed on the report (in <paramref name="Unit"/>), optional.</param>
public sealed record AnalysisValueRequest(Guid MarkerId, decimal Value, [property: StringLength(30)] string? Unit = null,
    decimal? LabMin = null, decimal? LabMax = null);

/// <param name="Day">Day of the sample; today when omitted.</param>
/// <param name="DocumentId">The report it was read from (a health document); none when omitted.</param>
public sealed record AnalysisRequest(DateOnly? Day, [property: StringLength(100)] string? Laboratory, [property: StringLength(Analysis.MaxNotesLength)] string? Notes,
    Guid? DocumentId, [property: Required] IReadOnlyList<AnalysisValueRequest> Values);

/// <param name="TargetMin">Optional personal target; leave both empty for what does not change (height…).</param>
/// <param name="Source">Garmin value to follow (garmin_resting_heart_rate); null for a measure typed by hand only.</param>
public sealed record MeasureTypeRequest([property: Required, StringLength(100)] string Name, [property: Required, StringLength(30)] string Unit,
    decimal? TargetMin = null, decimal? TargetMax = null, [property: StringLength(40)] string? Source = null);

/// <param name="Day">Today when omitted.</param>
public sealed record MeasurementRequest(Guid MeasureTypeId, DateOnly? Day, decimal Value, [property: StringLength(500)] string? Note);

public static class AnalysesEndpoints
{
    public static IEndpointRouteBuilder MapAnalysesEndpoints(this IEndpointRouteBuilder app)
    {
        var markers = app.MapGroup("/api/health/markers").RequireAuthorization().WithTags("Santé").AddRequestValidation();
        markers.MapGet("/", async (bool? includeArchived, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.MarkersAsync(household, includeArchived ?? false, ct))).Produces<MarkerListDto>();
        markers.MapGet("/{id:guid}", async (Guid id, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.MarkerAsync(household, id, ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesProblem(StatusCodes.Status404NotFound);
        markers.MapPost("/", async (MarkerRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.CreateMarkerAsync(household, request, ct))).Produces<MarkerDto>().ProducesValidationProblem();
        markers.MapPut("/{id:guid}", async (Guid id, MarkerRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.UpdateMarkerAsync(household, id, request, null, ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        markers.MapPost("/{id:guid}/archive", async (Guid id, bool? restore, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.UpdateMarkerAsync(household, id, null, !(restore ?? false), ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesProblem(StatusCodes.Status404NotFound);
        markers.MapPut("/{id:guid}/settings", async (Guid id, MarkerSettingsRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.SettingsAsync(household, id, request, ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        markers.MapPost("/{id:guid}/follow", async (Guid id, bool? stop, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.FollowAsync(household, id, !(stop ?? false), ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesProblem(StatusCodes.Status404NotFound);
        markers.MapPost("/{id:guid}/link", async (Guid id, MarkerLinkRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.LinkAsync(household, id, request.CatalogKey, ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        var analyses = app.MapGroup("/api/health/analyses").RequireAuthorization().WithTags("Santé").AddRequestValidation();
        analyses.MapGet("/", async (HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.AnalysesAsync(household, ct))).Produces<List<AnalysisDto>>();
        analyses.MapGet("/{id:guid}", async (Guid id, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.AnalysisAsync(household, id, ct) is { } analysis ? Results.Ok(analysis) : Results.NotFound())
            .Produces<AnalysisDto>().ProducesProblem(StatusCodes.Status404NotFound);
        analyses.MapPost("/", async (AnalysisRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.CreateAnalysisAsync(household, request, ct))).Produces<AnalysisDto>().ProducesValidationProblem();
        analyses.MapPut("/{id:guid}", async (Guid id, AnalysisRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.UpdateAnalysisAsync(household, id, request, ct) is { } analysis ? Results.Ok(analysis) : Results.NotFound())
            .Produces<AnalysisDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        analyses.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.RemoveAnalysisAsync(household, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);

        var measures = app.MapGroup("/api/health/measures").RequireAuthorization().WithTags("Santé").AddRequestValidation();
        measures.MapGet("/", async (HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.MeasuresAsync(household, ct))).Produces<List<MeasureTypeDto>>();
        measures.MapPost("/types", async (MeasureTypeRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.CreateMeasureTypeAsync(household, request, ct))).Produces<MeasureTypeDto>().ProducesValidationProblem();
        measures.MapPut("/types/{id:guid}", async (Guid id, MeasureTypeRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.UpdateMeasureTypeAsync(household, id, request, ct) is { } type ? Results.Ok(type) : Results.NotFound())
            .Produces<MeasureTypeDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        measures.MapPost("/types/{id:guid}/archive", async (Guid id, bool? restore, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.ArchiveMeasureTypeAsync(household, id, !(restore ?? false), ct) is { } type ? Results.Ok(type) : Results.NotFound())
            .Produces<MeasureTypeDto>().ProducesProblem(StatusCodes.Status404NotFound);
        measures.MapPost("/values", async (MeasurementRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.AddMeasurementAsync(household, request, ct))).Produces<MeasureTypeDto>().ProducesValidationProblem();
        measures.MapDelete("/values/{id:guid}", async (Guid id, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.RemoveMeasurementAsync(household, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}
