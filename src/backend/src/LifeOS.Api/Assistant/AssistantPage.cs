namespace LifeOS.Api.Assistant;

/// <summary>
/// One page of a list read by the assistant: the list tools answer light rows by default and page them, so that Claude can walk
/// a whole library without filling its context (the full detail is one <c>get_*</c> call away).
/// </summary>
/// <param name="Total">Items matching the filters, all pages together.</param>
/// <param name="NextOffset">The offset of the next page; null on the last one.</param>
public sealed record AssistantPage<T>(int Total, int Offset, int Limit, int? NextOffset, List<T> Items);

public static class AssistantPage
{
    public const string PagingHelp = "La réponse est une page : total (tous les résultats), offset, limit, nextOffset (à redonner en " +
        "offset pour la page suivante ; vide = dernière page) et items.";

    /// <summary>The page of <paramref name="items"/> starting at <paramref name="offset"/>, <paramref name="limit"/> clamped to 1..<paramref name="maxLimit"/>.</summary>
    public static AssistantPage<T> Of<T>(IEnumerable<T> items, int offset, int limit, int maxLimit)
    {
        if (offset < 0) throw new ArgumentException("offset : 0 ou plus.");
        var all = items as IReadOnlyCollection<T> ?? items.ToList();
        var size = Math.Clamp(limit, 1, maxLimit);
        var page = all.Skip(offset).Take(size).ToList();
        var next = offset + page.Count < all.Count ? offset + page.Count : (int?)null;
        return new AssistantPage<T>(all.Count, offset, size, next, page);
    }

    /// <summary>true for <c>full</c>, false for the light level (<paramref name="light"/> or empty); anything else is refused.</summary>
    public static bool WantsFull(string? detail, string light)
    {
        var code = detail?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(code) || code == light) return false;
        if (code == "full") return true;
        throw new ArgumentException($"detail : {light} (par défaut) ou full.");
    }
}
