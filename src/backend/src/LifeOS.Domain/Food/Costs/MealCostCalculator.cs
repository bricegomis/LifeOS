using LifeOS.Domain.Food.Products;

namespace LifeOS.Domain.Food.Costs;

/// <summary>A quantity of a food eaten in a meal: the food itself, or one ingredient of a recipe for the portions eaten.</summary>
public sealed record MealCostLine(Guid FoodItemId, string FoodName, decimal Quantity, string Unit);

/// <summary>
/// The computed price of a meal element (ADR 0047). <see cref="Amount"/> is null while a food has no price on its unit
/// (<see cref="Missing"/> names them): a partial sum would pass for the price. <see cref="Price"/> is given for a single food.
/// </summary>
public sealed record MealElementPrice(decimal? Amount, PriceCandidate? Price, bool IsUsual, IReadOnlyList<string> Missing);

/// <summary>Prices what is eaten of each food at its reference price, on read; nothing is stored.</summary>
public static class MealCostCalculator
{
    public static MealElementPrice Compute(IReadOnlyList<MealCostLine> lines, ILookup<Guid, Product> productsByFood)
    {
        var missing = new List<string>();
        decimal total = 0;
        (PriceCandidate Price, bool IsUsual)? last = null;
        foreach (var line in lines)
        {
            var quantity = Measures.ToBase(line.Quantity, line.Unit);
            last = quantity is { } q ? ReferencePrice.Of(productsByFood[line.FoodItemId], q.Dimension) : null;
            if (last is { } found) total += quantity!.Value.Amount * found.Price.UnitPrice;
            else missing.Add(line.FoodName);
        }
        var known = lines.Count > 0 && missing.Count == 0;
        return new MealElementPrice(known ? decimal.Round(total, 2, MidpointRounding.AwayFromZero) : null,
            lines.Count == 1 ? last?.Price : null, lines.Count == 1 && last?.IsUsual == true, missing.Distinct().ToList());
    }
}
