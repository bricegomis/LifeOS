using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Validation;
using LifeOS.Application.Common;
using LifeOS.Application.Households;
using LifeOS.Domain.Households;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Households;

/// <param name="Sex">homme or femme, optional (health ranges, ADR 0033).</param>
/// <param name="BirthDate">Optional (health ranges and screening by age, ADR 0033).</param>
public sealed record CreateMemberProfileRequest(
    [property: Required, StringLength(200, MinimumLength = 1)] string DisplayName,
    [property: Range(typeof(decimal), "0.01", "100")] decimal PortionCoefficient = 1,
    [property: StringLength(10)] string? Sex = null,
    DateOnly? BirthDate = null);
/// <param name="Sex">homme or femme; null clears it.</param>
/// <param name="BirthDate">Null clears it.</param>
public sealed record UpdateMemberProfileRequest(
    [property: Required, StringLength(200, MinimumLength = 1)] string DisplayName,
    [property: Range(typeof(decimal), "0.01", "100")] decimal PortionCoefficient = 1,
    [property: StringLength(10)] string? Sex = null,
    DateOnly? BirthDate = null);

/// <summary>
/// Household profiles (core). Deleting a profile still used by a module (reviews) is refused by
/// the database foreign key and surfaces as 409 through the global exception handler.
/// </summary>
public static class ProfilesEndpoints
{
    public static IEndpointRouteBuilder MapProfilesEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/households/profiles").RequireAuthorization().WithTags("Profils").AddRequestValidation();
        g.MapPost("/", Create);
        g.MapPut("/{id:guid}", Update);
        g.MapDelete("/{id:guid}", Delete);
        return app;
    }

    private static MemberProfileDto Dto(MemberProfile p) => new(p.Id, p.DisplayName, p.PortionCoefficient, p.CreatedAt, p.UpdatedAt, p.Sex, p.BirthDate);

    private static Task<MemberProfile?> Find(LifeOSDbContext db, HouseholdContext household, Guid id, CancellationToken ct) =>
        db.MemberProfiles.SingleOrDefaultAsync(p => p.Id == id && p.HouseholdId == household.HouseholdId, ct);

    private static async Task<IResult> Create(CreateMemberProfileRequest request, HouseholdContext household, LifeOSDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var profile = MemberProfile.Create(household.HouseholdId, request.DisplayName, request.PortionCoefficient);
        profile.SetFacts(request.Sex, request.BirthDate, ParisTime.Today(clock));
        db.MemberProfiles.Add(profile);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/households/profiles/{profile.Id}", Dto(profile));
    }

    private static async Task<IResult> Update(Guid id, UpdateMemberProfileRequest request, HouseholdContext household, LifeOSDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var profile = await Find(db, household, id, ct);
        if (profile is null) return Results.NotFound();
        profile.UpdateDetails(request.DisplayName, request.PortionCoefficient);
        profile.SetFacts(request.Sex, request.BirthDate, ParisTime.Today(clock));
        await db.SaveChangesAsync(ct);
        return Results.Ok(Dto(profile));
    }

    private static async Task<IResult> Delete(Guid id, HouseholdContext household, LifeOSDbContext db, CancellationToken ct)
    {
        var profile = await Find(db, household, id, ct);
        if (profile is null) return Results.NotFound();
        db.MemberProfiles.Remove(profile);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }
}
