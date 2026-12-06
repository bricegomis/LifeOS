using LifeOS.Domain.Food.Recipes;

namespace LifeOS.Domain.Tests.Food.Recipes;

public sealed class RecipeSuggestionTests
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly DateOnly Day = new(2026, 12, 6);

    private static Recipe Dhal()
    {
        var recipe = Recipe.Create(Household, "Dhal", 2, 30);
        recipe.AddIngredient(Guid.NewGuid(), 80, "g");
        return recipe;
    }

    [Fact]
    public void A_suggestion_has_ingredients_and_a_reason_and_waits_for_an_answer()
    {
        Assert.Throws<ArgumentException>(() => Recipe.Create(Household, "Vide", 2, 10).Suggest("raison", null, Day));
        Assert.Throws<ArgumentException>(() => Dhal().Suggest(" ", null, Day));
        var profile = Guid.NewGuid();
        var dhal = Dhal();
        dhal.Suggest(" Sans gluten ; 40 g de lentilles par portion. ", [profile, profile, Guid.Empty], Day);
        Assert.Equal((Recipe.SuggestedState, "Sans gluten ; 40 g de lentilles par portion.", Day), (dhal.State, dhal.SuggestionReason, dhal.SuggestedOn));
        Assert.Equal([profile], dhal.SuggestedFor);
        Assert.False(dhal.IsInLibrary);
        Assert.Throws<ArgumentException>(() => dhal.Archive());
    }

    [Fact]
    public void Rejecting_keeps_a_reason_and_accepting_puts_the_recipe_in_the_library_with_its_suggestion()
    {
        var dhal = Dhal();
        Assert.Throws<ArgumentException>(() => dhal.Reject("non", Day));
        Assert.Throws<ArgumentException>(() => dhal.Accept());
        dhal.Suggest("Pour toi", null, Day);
        dhal.Reject(" trop long ", Day.AddDays(1));
        Assert.Equal((Recipe.RejectedState, "trop long", Day.AddDays(1)), (dhal.State, dhal.RejectReason, dhal.RejectedOn));
        Assert.Throws<ArgumentException>(() => dhal.Reject(null, Day));

        dhal.Accept();
        Assert.Equal((Recipe.LibraryState, (string?)null, "Pour toi", Day), (dhal.State, dhal.RejectReason, dhal.SuggestionReason, dhal.SuggestedOn));
        dhal.Archive();
        Assert.True(dhal.IsArchived);
    }
}
