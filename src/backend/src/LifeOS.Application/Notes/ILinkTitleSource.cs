namespace LifeOS.Application.Notes;

/// <summary>Reads the title of a web page whose link was pasted alone in a note (ADR 0046).</summary>
public interface ILinkTitleSource
{
    /// <summary>The title, or null when the page has none, cannot be read, or its address is refused.</summary>
    Task<string?> ReadAsync(Uri link, CancellationToken ct);
}
