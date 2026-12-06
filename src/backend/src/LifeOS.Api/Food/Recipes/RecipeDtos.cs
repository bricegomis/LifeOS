using System.ComponentModel.DataAnnotations;
using LifeOS.Domain.Food.Recipes;

namespace LifeOS.Api.Food.Recipes;

public sealed record RecipeDto(
    Guid Id,
    string Name,
    int Servings,
    int DurationMinutes,
    List<string> Tags,
    List<RecipeIngredientDto> Ingredients,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool IsArchived,
    string? Instructions,
    bool HasImage,
    string State,
    RecipeSuggestionDto? Suggestion)
{
    /// <param name="profileNames">The household's profiles by id, to name who a suggestion is for.</param>
    public static RecipeDto From(Recipe recipe, IReadOnlyDictionary<Guid, string>? profileNames = null) => new(
        recipe.Id, recipe.Name, recipe.Servings, recipe.DurationMinutes, recipe.Tags,
        recipe.Ingredients.Select(i => new RecipeIngredientDto(i.Id, i.FoodItemId, i.Quantity, i.Unit)).ToList(),
        recipe.CreatedAt, recipe.UpdatedAt, recipe.IsArchived, recipe.Instructions, recipe.HasImage, recipe.State,
        RecipeSuggestionDto.From(recipe, profileNames));
}

/// <summary>Claude's suggestion (ADR 0030): its reason and day, who it is for, and the reject reason; kept once accepted.</summary>
public sealed record RecipeSuggestionDto(string Reason, DateOnly? SuggestedOn, List<RecipeProfileDto> For, string? RejectReason,
    DateOnly? RejectedOn)
{
    public static RecipeSuggestionDto? From(Recipe recipe, IReadOnlyDictionary<Guid, string>? profileNames) =>
        recipe.SuggestionReason is null ? null : new(recipe.SuggestionReason, recipe.SuggestedOn,
            recipe.SuggestedFor.Where(id => profileNames?.ContainsKey(id) ?? false).Select(id => new RecipeProfileDto(id, profileNames![id])).ToList(),
            recipe.RejectReason, recipe.RejectedOn);
}

public sealed record RecipeProfileDto(Guid Id, string Name);

public sealed record RejectRecipeRequest([property: StringLength(Recipe.MaxRejectReasonLength)] string? Reason = null);

public sealed record RecipeIngredientDto(Guid Id, Guid FoodItemId, decimal Quantity, string Unit);

public sealed record CreateRecipeRequest(
    [property: Required, StringLength(Recipe.MaxNameLength)] string Name,
    [property: Range(1, int.MaxValue)] int Servings,
    [property: Range(0, int.MaxValue)] int DurationMinutes,
    List<string>? Tags = null,
    [property: StringLength(Recipe.MaxInstructionsLength)] string? Instructions = null);

/// <summary>Partial update: an omitted field is left unchanged.</summary>
public sealed record UpdateRecipeRequest(
    [property: StringLength(Recipe.MaxNameLength, MinimumLength = 1)] string? Name = null,
    [property: Range(1, int.MaxValue)] int? Servings = null,
    [property: Range(0, int.MaxValue)] int? DurationMinutes = null,
    List<string>? Tags = null,
    [property: StringLength(Recipe.MaxInstructionsLength)] string? Instructions = null);

public sealed record AddRecipeIngredientRequest(
    Guid FoodItemId,
    decimal Quantity,
    [property: Required, StringLength(RecipeIngredient.MaxUnitLength)] string Unit);

public sealed record UpdateRecipeIngredientRequest(
    decimal Quantity,
    [property: Required, StringLength(RecipeIngredient.MaxUnitLength)] string Unit);
