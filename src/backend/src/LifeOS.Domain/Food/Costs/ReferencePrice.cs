using LifeOS.Domain.Food.Products;

namespace LifeOS.Domain.Food.Costs;

/// <summary>
/// The one price a planned meal counts for a food (ADR 0047): the product and store the user marked as usual, else the latest
/// price typed. Only prices on the asked dimension count: mass, volume and pieces are never converted into each other, so a
/// usual product priced per piece says nothing of a quantity in grams.
/// </summary>
public static class ReferencePrice
{
    /// <param name="products">The products of one food.</param>
    public static (PriceCandidate Price, bool IsUsual)? Of(IEnumerable<Product> products, Dimension dimension) => products
        .Where(product => !product.IsArchived)
        .SelectMany(product => product.LatestPricePerStore()
            .Where(price => price.Basis.Dimension == dimension)
            .Select(price => (Price: price, Usual: product.ReferenceStoreId == price.StoreId,
                Candidate: new PriceCandidate(product.Id, product.Name, price.StoreId, price.Price, price.UnitPrice, dimension, price.ObservedOn))))
        .OrderByDescending(entry => entry.Usual).ThenByDescending(entry => entry.Price.ObservedOn)
        .ThenByDescending(entry => entry.Price.CreatedAt).ThenBy(entry => entry.Price.Id)
        .Select(entry => ((PriceCandidate, bool)?)(entry.Candidate, entry.Usual))
        .FirstOrDefault();
}
