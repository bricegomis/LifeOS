using LifeOS.Domain.Common;

namespace LifeOS.Domain.Planning;

/// <summary>
/// What is written about one week (ADR 0048): the account's own note (« Mon ressenti ») and Claude's comment. Private to its
/// account, since the comment speaks of its sleep. The figures of the week are never stored: they are computed on read.
/// </summary>
public sealed class WeekReview : Entity
{
    public const int MaxNoteLength = 2000;
    public const int MaxCommentLength = 4000;

    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public DateOnly Monday { get; private set; }
    public string Note { get; private set; } = "";
    public string Comment { get; private set; } = "";
    public DateTimeOffset? CommentedAt { get; private set; }

    private WeekReview() { }

    public static WeekReview Create(Guid householdId, Guid ownerUserId, DateOnly monday)
    {
        if (householdId == Guid.Empty || ownerUserId == Guid.Empty) throw new ArgumentException("Foyer et compte obligatoires.");
        if (monday.DayOfWeek != DayOfWeek.Monday) throw new ArgumentException("La semaine se désigne par son lundi.");
        return new WeekReview { Id = Guid.NewGuid(), HouseholdId = householdId, OwnerUserId = ownerUserId, Monday = monday };
    }

    public void SetNote(string? note) => Note = Text(note, MaxNoteLength, "Ressenti");

    /// <summary>Replaces Claude's comment; an empty one removes it.</summary>
    public void SetComment(string? comment, DateTimeOffset now)
    {
        Comment = Text(comment, MaxCommentLength, "Commentaire");
        CommentedAt = Comment.Length == 0 ? null : now;
    }

    private static string Text(string? value, int max, string what)
    {
        var text = value?.Trim() ?? "";
        return text.Length <= max ? text : throw new ArgumentException($"{what} : {max} caractères au plus.");
    }
}
