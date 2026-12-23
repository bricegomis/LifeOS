using LifeOS.Domain.Food.Costs;
using LifeOS.Domain.Food.Meals;
using LifeOS.Domain.Food.Products;

namespace LifeOS.Domain.Tests.Food.Costs;

/// <summary>ADR 0047: the price of what is eaten, at the food's reference price.</summary>
public sealed class MealCostCalculatorTests
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Biocoop = Guid.NewGuid();
    private static readonly Guid Leclerc = Guid.NewGuid();
    private static readonly Guid Sardines = Guid.NewGuid();
    private static readonly DateOnly Day = new(2026, 12, 1);
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    private static Product Priced(Guid food, decimal quantity, string unit, decimal price, Guid store, int day = 0)
    {
        var product = Product.Create(Household, food, "Produit", quantity, unit, now: Now);
        product.RecordPrice(store, price, Day.AddDays(day), Now);
        return product;
    }

    private static MealElementPrice Compute(IEnumerable<Product> products, params MealCostLine[] lines) =>
        MealCostCalculator.Compute(lines, products.ToLookup(p => p.FoodItemId));

    [Fact]
    public void The_latest_price_counts_until_the_user_marks_what_they_usually_buy()
    {
        var organic = Priced(Sardines, 135, "g", 3.36m, Biocoop);
        var cheap = Priced(Sardines, 135, "g", 1.35m, Leclerc, day: 5);
        var line = new MealCostLine(Sardines, "Sardines", 135, "g");

        var latest = Compute([organic, cheap], line);
        Assert.Equal((1.35m, false), (latest.Amount, latest.IsUsual));

        organic.MarkUsual(Biocoop, Now);
        var usual = Compute([organic, cheap], line);
        Assert.Equal((3.36m, true, Biocoop), (usual.Amount, usual.IsUsual, usual.Price!.StoreId));

        organic.Archive();
        Assert.Null(organic.ReferenceStoreId);
        Assert.Equal(1.35m, Compute([organic, cheap], line).Amount);
    }

    [Fact]
    public void Units_are_never_converted_and_a_missing_price_leaves_the_whole_element_unknown()
    {
        var eggs = Guid.NewGuid();
        var products = new[] { Priced(eggs, 6, "pièce", 2.76m, Biocoop), Priced(Sardines, 1, "kg", 20m, Biocoop) };

        Assert.Equal(1.38m, Compute(products, new MealCostLine(eggs, "Œufs", 3, "pièce")).Amount);
        var mixed = Compute(products, new MealCostLine(Sardines, "Sardines", 100, "g"), new MealCostLine(eggs, "Œufs", 120, "g"));
        Assert.Null(mixed.Amount);
        Assert.Equal(["Œufs"], mixed.Missing);
        Assert.Null(Compute(products).Amount);
    }

    [Fact]
    public void The_usual_mark_needs_a_price_in_the_store_and_leaves_with_it()
    {
        var product = Priced(Sardines, 135, "g", 3.36m, Biocoop);
        Assert.Throws<ArgumentException>(() => product.MarkUsual(Leclerc, Now));
        product.MarkUsual(Biocoop, Now);
        product.RemovePrice(product.Prices.Single().Id);
        Assert.Null(product.ReferenceStoreId);
    }

    [Fact]
    public void A_food_is_measured_in_its_unit_a_dish_by_its_share_and_a_text_only_estimated()
    {
        var food = MealElement.OfFood(Sardines, "Sardines", null, false, null);
        Assert.Throws<ArgumentException>(() => food.Measured(1, "boîte", null, null));
        Assert.Throws<ArgumentException>(() => food.Measured(0, "g", null, null));
        Assert.Equal((135m, "g"), (food.Measured(135, "g", null, null).Quantity, food.Unit));

        var dish = MealElement.OfDish(Guid.NewGuid(), 0.5m, null, false, null);
        Assert.Throws<ArgumentException>(() => dish.Measured(1, "g", null, null));
        Assert.Equal((0.5m, (decimal?)null), (dish.Share, dish.Quantity));
        Assert.Throws<ArgumentException>(() => MealElement.OfDish(Guid.NewGuid(), 0, null, false, null));
        Assert.Throws<ArgumentException>(() => MealElement.OfDish(Guid.NewGuid(), 1.01m, null, false, null));

        var text = MealElement.OfText("Riz", null, false, null);
        Assert.Throws<ArgumentException>(() => text.Measured(80, "g", null, null));
        Assert.Throws<ArgumentException>(() => text.Measured(null, null, -1, null));
        text.Measured(null, null, 0.354m, "environ 80 g cru");
        Assert.Equal((0.35m, "environ 80 g cru"), (text.EstimatedCost, text.EstimateNote));
    }
}
