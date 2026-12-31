using LifeOS.Domain.Households;

namespace LifeOS.Domain.Tests.Households;

/// <summary>ADR 0044: the domains an account switches off.</summary>
public sealed class UsagesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 8, 0, 0, TimeSpan.Zero);
    private static UserAccount Account() => UserAccount.Create("sub", "a@b.fr", null, Now);

    [Fact]
    public void A_new_account_has_everything_on_and_has_not_chosen()
    {
        var account = Account();
        Assert.Empty(account.DisabledUsages);
        Assert.Null(account.UsagesChosenAt);
    }

    [Fact]
    public void Choosing_keeps_each_code_once_and_remembers_the_choice()
    {
        var account = Account();
        account.ChooseUsages([Usages.Screen, Usages.Sport, Usages.Screen], Now);
        Assert.Equal([Usages.Sport, Usages.Screen], account.DisabledUsages);
        Assert.Equal(Now, account.UsagesChosenAt);
    }

    [Fact]
    public void Unknown_codes_and_an_empty_app_are_refused()
    {
        Assert.Throws<ArgumentException>(() => Account().ChooseUsages(["weather"], Now));
        Assert.Throws<ArgumentException>(() => Account().ChooseUsages(Usages.All, Now));
        // The planner goes with Food, Sport and Tasks, so keeping only it keeps nothing.
        Assert.Throws<ArgumentException>(() => Account().ChooseUsages(Usages.All.Where(u => u != Usages.Planning), Now));
    }

    [Fact]
    public void The_planner_is_off_only_when_everything_it_holds_is()
    {
        Assert.DoesNotContain(Usages.Planning, Usages.Effective([Usages.Food, Usages.Sport]));
        Assert.Contains(Usages.Planning, Usages.Effective([Usages.Food, Usages.Sport, Usages.Tasks]));
    }
}
