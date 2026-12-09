namespace LifeOS.Application.Budget.Contracts;

/// <summary>Reads the Budget read contract needs; implemented by Infrastructure on the budget tables.</summary>
public interface IBudgetReadData
{
    /// <summary>For each bank account of the account (owner), the day of its last operation imported from a statement.</summary>
    Task<IReadOnlyDictionary<string, DateOnly>> LastImportedDaysAsync(Guid householdId, Guid ownerUserId, CancellationToken ct);
}

/// <summary>
/// Published read contract of the Budget module (ADR 0020), private to its account: only the synthesis module Reminders
/// reads it, for « À traiter » (ADR 0034). No domain module reads Budget.
/// </summary>
public sealed class BudgetReadContract(IBudgetReadData data, TimeProvider clock)
{
    /// <summary>The day of the month from which last month's statement is awaited.</summary>
    public const int StatementDueDay = 5;

    /// <summary>The bank accounts whose statement of last month is missing (from the 5th), by name.</summary>
    public async Task<IReadOnlyList<string>> MissingStatementsAsync(Guid householdId, Guid ownerUserId, CancellationToken ct) =>
        MissingStatements(await data.LastImportedDaysAsync(householdId, ownerUserId, ct), BudgetClock.Today(clock));

    /// <summary>
    /// From the 5th of the month, an account imported from a statement whose last operation is older than the first day of
    /// last month misses last month's statement; an account silent for more than three months is taken as closed.
    /// </summary>
    public static IReadOnlyList<string> MissingStatements(IReadOnlyDictionary<string, DateOnly> lastImported, DateOnly today)
    {
        if (today.Day < StatementDueDay) return [];
        var lastMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        var closedBefore = lastMonth.AddMonths(-3);
        return lastImported.Where(a => a.Value < lastMonth && a.Value >= closedBefore)
            .Select(a => a.Key).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}
