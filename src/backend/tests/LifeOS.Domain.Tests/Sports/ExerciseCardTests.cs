using LifeOS.Domain.Sports;

namespace LifeOS.Domain.Tests.Sports;

/// <summary>ADR 0028: the physiotherapist's card of an exercise and its ordered photos.</summary>
public sealed class ExerciseCardTests
{
    private static Exercise Plank() => Exercise.Create(Guid.NewGuid(), "Planche", null, "hold", null);

    [Fact]
    public void Muscles_are_fixed_codes_with_a_primary_one_and_never_in_both_lists()
    {
        var plank = Plank();
        plank.Describe(new ExerciseDescription("core", "isometric", "beginner", PrimaryMuscles: ["abs-upper", "abs-upper", "abs-lower"],
            SecondaryMuscles: ["shoulder-front"], Equipment: ["mat"]));
        Assert.Equal(["abs-upper", "abs-lower"], plank.PrimaryMuscles);

        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(PrimaryMuscles: ["abs-upper"], SecondaryMuscles: ["abs-upper"])));
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(SecondaryMuscles: ["abs-upper"])));
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(PrimaryMuscles: ["psoas"])));
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(Kind: "cardio")));
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(Equipment: ["trx"])));
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(AtHome: false, AtGym: false)));
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(VideoUrl: "javascript:alert(1)")));
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(EasierExerciseId: plank.Id)));
        var other = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(EasierExerciseId: other, HarderExerciseId: other)));
    }

    [Fact]
    public void Every_muscle_belongs_to_a_known_zone()
    {
        Assert.Equal(36, ExerciseCatalog.Muscles.Count);
        Assert.Equal(16, ExerciseCatalog.Zones.Count);
        Assert.All(ExerciseCatalog.MuscleZones.Values, m => Assert.True(ExerciseCatalog.Zones.ContainsKey(m.Zone)));
        Assert.All(ExerciseCatalog.Zones.Keys, z => Assert.Contains(ExerciseCatalog.MuscleZones.Values, m => m.Zone == z));
    }

    [Fact]
    public void Photos_keep_their_order_and_the_first_is_the_thumbnail()
    {
        var plank = Plank();
        var start = plank.AddPhoto("a.jpg", "image/jpeg", "Départ");
        var end = plank.AddPhoto("b.jpg", "image/jpeg", "Arrivée");
        var side = plank.AddPhoto("c.jpg", "image/jpeg", null);
        Assert.Equal(start.Id, plank.Thumbnail!.Id);

        plank.ReorderPhotos([side.Id, start.Id, end.Id]);
        Assert.Equal([side.Id, start.Id, end.Id], plank.OrderedPhotos.Select(p => p.Id));
        Assert.Throws<ArgumentException>(() => plank.ReorderPhotos([side.Id, start.Id]));

        Assert.Equal("c.jpg", plank.RemovePhoto(side.Id));
        Assert.Null(plank.RemovePhoto(side.Id));
        Assert.Equal([0, 1], plank.OrderedPhotos.Select(p => p.Position));
        Assert.Equal(start.Id, plank.Thumbnail!.Id);

        for (var i = plank.Photos.Count; i < Exercise.MaxPhotos; i++) plank.AddPhoto($"{i}.jpg", "image/jpeg", null);
        Assert.Throws<ArgumentException>(() => plank.AddPhoto("x.jpg", "image/jpeg", null));
    }
}
