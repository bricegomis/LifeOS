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
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(Kind: "yoga")));
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(Equipment: ["trx"])));
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(AtHome: false, AtGym: false)));
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(VideoUrl: "javascript:alert(1)")));
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(EasierExerciseId: plank.Id)));
        var other = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => plank.Describe(new ExerciseDescription(EasierExerciseId: other, HarderExerciseId: other)));
    }

    [Fact]
    public void A_crossfit_movement_keeps_its_acronyms_standard_and_scaling()
    {
        var t2b = Exercise.Create(Guid.NewGuid(), "Toes to bar", null, "reps", null);
        t2b.Describe(new ExerciseDescription("crossfit", Equipment: ["pullup_bar"], AtHome: false, AtGym: true,
            Aliases: [" T2B ", "TTB", "t2b"], RxStandard: "Orteils à la barre", Scaling: "Genoux à la poitrine"));
        Assert.Equal(["T2B", "TTB"], t2b.Aliases);
        Assert.Equal(("Orteils à la barre", "Genoux à la poitrine"), (t2b.RxStandard, t2b.Scaling));

        Assert.Throws<ArgumentException>(() => t2b.Describe(new ExerciseDescription(Aliases: Enumerable.Range(0, 9).Select(i => $"A{i}").ToList())));
        Assert.Throws<ArgumentException>(() => t2b.Describe(new ExerciseDescription(Aliases: [new string('x', 31)])));
        Assert.Throws<ArgumentException>(() => t2b.Describe(new ExerciseDescription(Scaling: new string('x', 501))));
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

    [Fact]
    public void A_shared_exercise_follows_the_catalogue_keeps_its_measure_and_is_read_only()
    {
        var source = new CatalogExercise("Plank", "Planche", "Sur les avant-bras.", "core", "isometric", "beginner", true, false,
            ["bodyweight"], ["abs-upper"], ["obliques"], 2);
        var shared = Exercise.Shared(source);
        Assert.Equal((CatalogExercise.ExerciseIdOf("Plank"), (Guid?)null, true, "hold"), (shared.Id, shared.HouseholdId, shared.IsShared, shared.Measure));
        Assert.Equal(CatalogExercise.ExerciseIdOf("Plank"), Exercise.Shared(source).Id);
        Assert.Equal(["catalog/Plank_0.jpg", "catalog/Plank_1.jpg"], shared.OrderedPhotos.Select(p => p.ImagePath));
        Assert.Equal(["Départ", "Arrivée"], shared.OrderedPhotos.Select(p => p.Caption));
        var photoIds = shared.OrderedPhotos.Select(p => p.Id).ToList();

        shared.SyncFrom(source with { Name = "Gainage ventral", Contraction = "concentric_eccentric", PrimaryMuscles = ["abs-lower"] });
        Assert.Equal(("Gainage ventral", "hold", "abs-lower"), (shared.Name, shared.Measure, shared.PrimaryMuscles.Single()));
        Assert.Equal(photoIds, shared.OrderedPhotos.Select(p => p.Id));

        Assert.True(shared.IsVisibleTo(Guid.NewGuid()));
        Assert.Throws<ArgumentException>(shared.CheckEditable);
        Assert.Throws<ArgumentException>(shared.Archive);
        Assert.Throws<InvalidOperationException>(() => Plank().SyncFrom(source));

        var household = Guid.NewGuid();
        var routine = Routine.Create(household, Guid.NewGuid(), "Gainage", Routine.EveryDay, 0, [new RoutineLineInput(shared, 3, 30, null)],
            new DateOnly(2026, 12, 7));
        Assert.Equal(shared.Id, routine.Versions.Single().Lines.Single().ExerciseId);
        var own = Exercise.Create(Guid.NewGuid(), "Pompes", null, "reps", null);
        Assert.False(own.IsVisibleTo(household));
        Assert.Throws<ArgumentException>(() => Routine.Create(household, Guid.NewGuid(), "x", Routine.EveryDay, 0,
            [new RoutineLineInput(own, 1, 10, null)], new DateOnly(2026, 12, 7)));
    }
}
