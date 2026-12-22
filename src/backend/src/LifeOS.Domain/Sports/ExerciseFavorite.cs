namespace LifeOS.Domain.Sports;

/// <summary>An exercise the household keeps at hand, its own or a shared one (which it cannot change, hence a row apart).</summary>
public sealed class ExerciseFavorite
{
    public Guid HouseholdId { get; private set; }
    public Guid ExerciseId { get; private set; }

    private ExerciseFavorite() { }

    public static ExerciseFavorite Create(Guid householdId, Guid exerciseId)
    {
        if (householdId == Guid.Empty || exerciseId == Guid.Empty) throw new ArgumentException("Foyer et exercice obligatoires.");
        return new ExerciseFavorite { HouseholdId = householdId, ExerciseId = exerciseId };
    }
}
