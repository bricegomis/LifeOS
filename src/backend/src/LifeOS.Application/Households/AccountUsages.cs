using LifeOS.Application.Common.Interfaces;
using LifeOS.Domain.Households;

namespace LifeOS.Application.Households;

/// <param name="Disabled">Domains switched off by the account.</param>
/// <param name="Chosen">False until the account has chosen: the app then asks.</param>
public sealed record UsagesDto(IReadOnlyList<string> Disabled, bool Chosen);

/// <summary>
/// The domains an account uses (ADR 0044). Domain modules never read it: the screens, the reminders, the
/// calendar outputs and the assistant apply it at their edge.
/// </summary>
public sealed class AccountUsages(IUserAccountRepository accounts, TimeProvider clock)
{
    public async Task<UsagesDto> GetAsync(Guid userId, CancellationToken ct = default)
    {
        var account = await accounts.FindByIdAsync(userId, ct) ?? throw new UnauthorizedAccessException("Compte introuvable.");
        return new UsagesDto(account.DisabledUsages, account.UsagesChosenAt is not null);
    }

    public async Task<UsagesDto> ChooseAsync(Guid userId, IEnumerable<string> disabled, CancellationToken ct = default)
    {
        var account = await accounts.FindForUpdateAsync(userId, ct) ?? throw new UnauthorizedAccessException("Compte introuvable.");
        account.ChooseUsages(disabled, clock.GetUtcNow());
        await accounts.SaveAsync(account, false, ct);
        return new UsagesDto(account.DisabledUsages, true);
    }

    /// <summary>What is off for this account, the planner included when Food and Sport both are.</summary>
    public async Task<IReadOnlySet<string>> OffAsync(Guid userId, CancellationToken ct = default) =>
        Usages.Effective((await accounts.FindByIdAsync(userId, ct))?.DisabledUsages ?? []);

    /// <summary>What is off for the household's shared outputs (calendar feed, Outlook): its owner's choice.</summary>
    public async Task<IReadOnlySet<string>> HouseholdOffAsync(Guid householdId, CancellationToken ct = default) =>
        Usages.Effective(await accounts.DisabledUsagesOfOwnerAsync(householdId, ct));
}
