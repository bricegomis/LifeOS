using LifeOS.Application.Households;

namespace LifeOS.Api.Households;

public sealed record HouseholdMembersResponse(
    Guid Id,
    IReadOnlyList<HouseholdMemberDto> Members,
    IReadOnlyList<MemberProfileDto> MemberProfiles);

/// <summary>The domains to switch off (ADR 0044), codes of <c>Usages</c>.</summary>
public sealed record UsagesRequest(IReadOnlyList<string>? Disabled);

public static class HouseholdEndpoints
{
    public static IEndpointRouteBuilder MapHouseholdEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/households").WithTags("Foyer").RequireAuthorization();
        group.MapGet("/current", GetCurrent).WithName("GetCurrentHousehold").Produces<HouseholdDto>();
        group.MapGet("/members", GetMembers).WithName("GetHouseholdMembers").Produces<HouseholdMembersResponse>();
        group.MapGet("/usages", async (HouseholdContext household, AccountUsages usages, CancellationToken ct) =>
            Results.Ok(await usages.GetAsync(household.UserId, ct))).WithName("GetUsages").Produces<UsagesDto>();
        group.MapPut("/usages", async (UsagesRequest request, HouseholdContext household, AccountUsages usages, CancellationToken ct) =>
            Results.Ok(await usages.ChooseAsync(household.UserId, request.Disabled ?? [], ct))).WithName("ChooseUsages").Produces<UsagesDto>();
        return app;
    }

    private static async Task<IResult> GetCurrent(HouseholdContext household, GetCurrentHouseholdQuery query, CancellationToken ct) =>
        Results.Ok(await query.ExecuteAsync(household.HouseholdId, ct));

    private static async Task<IResult> GetMembers(HouseholdContext household, GetCurrentHouseholdQuery query, CancellationToken ct)
    {
        var current = await query.ExecuteAsync(household.HouseholdId, ct);
        return Results.Ok(new HouseholdMembersResponse(current.Id, current.Members, current.MemberProfiles));
    }
}
