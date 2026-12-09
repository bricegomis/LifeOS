using LifeOS.Domain.Households;
using LifeOS.Domain.Health;

namespace LifeOS.Domain.Tests.Health;

public sealed class MarkerCatalogTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly ProfileFacts Man40 = new("homme", new DateOnly(1986, 3, 1));
    private static readonly ProfileFacts Woman40 = new("femme", new DateOnly(1986, 3, 1));

    private static CatalogMarker Ferritin(int frequency = 12, IReadOnlyList<CatalogScreening>? screening = null) => new(
        "ferritine", "Ferritine", ["Ferritinémie"], "ng/mL", [new CatalogUnit("µg/L", 1, null)], ["Bilan martial"], "Réserves de fer.", null, null,
        [
            new CatalogRange("homme", 18, null, 15, 275, null, null),
            new CatalogRange("femme", 18, null, 10, 150, null, null),
            new CatalogRange("tous", 18, null, null, null, 80, 150),
            new CatalogRange("homme", 18, 50, null, null, 90, 140),
        ],
        frequency, screening, [new CatalogSource("Labo", null, "laboratoire", ["plage"], null)], null);

    private static CatalogMarker Glucose() => new(
        "glycemie-a-jeun", "Glycémie à jeun", null, "g/L", [new CatalogUnit("mmol/L", 0.18016m, null)], null, null, null, null,
        [new CatalogRange("tous", null, null, 0.7m, 1.1m, 0.7m, 0.85m)], 12, null, null, null);

    private static CatalogMarker HbA1c() => new(
        "hba1c", "HbA1c", null, "%", [new CatalogUnit("mmol/mol", null, CatalogUnit.IfccToNgsp)], null, null, null, null, null, 12, null, null, null);

    private static Marker Row(CatalogMarker entry, Guid? owner = null) => Marker.Follow(Guid.NewGuid(), owner ?? Guid.NewGuid(), Guid.NewGuid(), entry);

    private static MarkerValueInput Value(DateOnly day, decimal value, string unit, decimal? labMin = null, decimal? labMax = null) =>
        new(Guid.NewGuid(), day, value, unit, labMin, labMax);

    [Fact]
    public void A_value_converts_by_its_declared_factor_and_an_unknown_unit_is_refused()
    {
        var glucose = Glucose();
        Assert.Equal(1.04m, glucose.ToReference(1.04m, "g/L"));
        Assert.Equal(0.9008m, glucose.ToReference(5, "mmol/L"));
        Assert.Equal(0.9008m, glucose.ToReference(5, " MMOL/l "));
        Assert.Null(glucose.ToReference(90, "mg/dL"));
        Assert.Equal("mmol/L", glucose.AcceptedUnit("mmol/l"));
        Assert.Null(glucose.AcceptedUnit("mg/dL"));
        Assert.Equal(1m, Ferritin().ToReference(1, "μg/L")); // Greek mu and micro sign are the same unit.
    }

    [Fact]
    public void HbA1c_in_mmol_per_mol_uses_the_published_formula()
    {
        Assert.Equal(5.4910m, HbA1c().ToReference(36.5m, "mmol/mol"));
        Assert.Equal(5.5m, HbA1c().ToReference(5.5m, "%"));
    }

    [Fact]
    public void The_most_specific_band_for_the_profile_sex_and_age_applies()
    {
        var ferritin = Ferritin();
        var (lab, target) = ferritin.RangesFor(Man40, Today);
        Assert.Equal((15m, 275m), (lab!.LabMin, lab.LabMax));
        Assert.Equal((90m, 140m), (target!.TargetMin, target.TargetMax)); // the man's 18-50 band before everyone's
        Assert.Equal("homme, 18-50 ans", target.Label);

        var (womanLab, womanTarget) = ferritin.RangesFor(Woman40, Today);
        Assert.Equal(150m, womanLab!.LabMax);
        Assert.Equal((80m, 150m), (womanTarget!.TargetMin, womanTarget.TargetMax));

        var older = ferritin.RangesFor(Man40, new DateOnly(2037, 1, 1)).Target!; // 50 and over
        Assert.Equal("tout le monde, dès 18 ans", older.Label);
    }

    [Fact]
    public void Without_sex_or_birth_date_only_the_bands_that_need_none_apply()
    {
        var ferritin = Ferritin();
        Assert.Equal((null, null), ferritin.RangesFor(ProfileFacts.Unknown, Today));
        Assert.True(ferritin.NeedsFacts(ProfileFacts.Unknown, Today));
        Assert.False(ferritin.NeedsFacts(Man40, Today));
        Assert.NotNull(Glucose().RangesFor(ProfileFacts.Unknown, Today).Lab);
        Assert.False(Glucose().NeedsFacts(ProfileFacts.Unknown, Today));
    }

    [Fact]
    public void The_age_is_counted_on_the_day_of_the_value()
    {
        var facts = new ProfileFacts("homme", new DateOnly(1976, 12, 10));
        Assert.Equal(49, facts.AgeOn(new DateOnly(2026, 12, 9)));
        Assert.Equal(50, facts.AgeOn(new DateOnly(2026, 12, 10)));
        Assert.Null(facts.AgeOn(new DateOnly(1970, 1, 1)));
    }

    [Fact]
    public void An_entry_is_recommended_by_its_screening_only()
    {
        var lipids = Ferritin(screening: [new CatalogScreening("homme", 40, null, null), new CatalogScreening("femme", 50, null, null)]);
        Assert.True(lipids.RecommendedFor(Man40, Today));
        Assert.False(lipids.RecommendedFor(Woman40, Today));
        Assert.False(lipids.RecommendedFor(ProfileFacts.Unknown, Today));
        Assert.False(Ferritin().RecommendedFor(Man40, Today));
    }

    [Fact]
    public void The_follow_id_is_stable_per_account_and_key()
    {
        var owner = Guid.NewGuid();
        Assert.Equal(MarkerCatalogRules.FollowId(owner, "tsh"), MarkerCatalogRules.FollowId(owner, "tsh"));
        Assert.NotEqual(MarkerCatalogRules.FollowId(owner, "tsh"), MarkerCatalogRules.FollowId(owner, "ferritine"));
        Assert.NotEqual(MarkerCatalogRules.FollowId(owner, "tsh"), MarkerCatalogRules.FollowId(Guid.NewGuid(), "tsh"));
        Assert.Equal(MarkerCatalogRules.FollowId(owner, "tsh"), Marker.Follow(Guid.NewGuid(), owner, Guid.NewGuid(), Ferritin() with { Key = "tsh" }).Id);
    }

    [Fact]
    public void A_broken_catalogue_is_reported()
    {
        var broken = Glucose() with
        {
            Key = "Glycémie",
            Units = [new CatalogUnit("g/L", 1, null), new CatalogUnit("mg/dL", null, null)],
            Ranges = [new CatalogRange("autre", 50, 18, 2, 1, null, null)],
            Sources = [new CatalogSource("x", "http://a", "blog", null, null)],
        };
        var problems = MarkerCatalogRules.Problems([broken, Glucose(), Glucose()]);
        Assert.Contains(problems, p => p.Contains("clé invalide"));
        Assert.Contains(problems, p => p.Contains("unité de référence"));
        Assert.Contains(problems, p => p.Contains("un facteur ou une formule"));
        Assert.Contains(problems, p => p.Contains("sexe inconnu"));
        Assert.Contains(problems, p => p.Contains("tranche d'âge"));
        Assert.Contains(problems, p => p.Contains("plage du labo inversée"));
        Assert.Contains(problems, p => p.Contains("non https"));
        Assert.Contains(problems, p => p.Contains("nature de source"));
        Assert.Contains(problems, p => p.Contains("Clé en double"));
        Assert.Empty(MarkerCatalogRules.Problems([Glucose(), Ferritin(), HbA1c()]));
    }

    [Fact]
    public void A_common_marker_is_placed_on_the_catalogue_band_in_its_reference_unit()
    {
        var reading = MarkerReading.Common(Glucose(), null, Man40, [Value(Today, 5.5m, "mmol/L")], Today);
        var value = Assert.Single(reading.Values);
        Assert.Equal(0.9909m, value.Value);
        Assert.Equal(("normal", "catalog"), (value.Status, value.LabOrigin));
        Assert.Equal("catalog", reading.TargetOrigin);
    }

    [Fact]
    public void The_report_range_places_the_value_before_the_catalogue_band()
    {
        // 1.15 g/L is above the catalogue's 1.10 but inside the report's 0.70-1.20.
        var reading = MarkerReading.Common(Glucose(), null, Man40, [Value(Today, 1.15m, "g/L", 0.7m, 1.2m)], Today);
        var value = Assert.Single(reading.Values);
        Assert.Equal(("normal", "report", 1.2m), (value.Status, value.LabOrigin, value.LabMax));
        // The report's range is in the report's unit: 6.9 mmol/L is above its 3.9-6.1.
        var mmol = MarkerReading.Common(Glucose(), null, Man40, [Value(Today, 6.9m, "mmol/L", 3.9m, 6.1m)], Today).Values[0];
        Assert.Equal("above_lab", mmol.Status);
    }

    [Fact]
    public void A_personal_target_replaces_the_catalogue_target()
    {
        var row = Row(Glucose());
        row.SetPersonal(null, 0.8m, "Cible de mon médecin", null);
        var reading = MarkerReading.Common(Glucose(), row, Man40, [Value(Today, 0.84m, "g/L")], Today);
        Assert.Equal(("personal", 0.8m), (reading.TargetOrigin, reading.Scale.TargetMax));
        Assert.Equal("normal", reading.Status);
        Assert.Equal(12, reading.FrequencyMonths);
        row.SetPersonal(null, null, "ignored without a target", 3);
        Assert.Null(row.TargetReason);
        Assert.Equal(3, MarkerReading.Common(Glucose(), row, Man40, [], Today).FrequencyMonths);
    }

    [Fact]
    public void A_common_marker_is_followed_by_its_row_or_its_screening_and_only_then_due()
    {
        var notScreened = MarkerReading.Common(Glucose(), null, Man40, [], Today);
        Assert.False(notScreened.Followed);
        Assert.False(notScreened.Due);
        Assert.Null(notScreened.NextDueOn);

        var screened = Glucose() with { Screening = [new CatalogScreening("tous", 18, null, null)] };
        var due = MarkerReading.Common(screened, null, Man40, [], Today);
        Assert.True(due.Followed && due.Due && !due.Late);
        Assert.Equal(Today, due.NextDueOn);

        var row = Row(screened);
        row.Archive();
        Assert.False(MarkerReading.Common(screened, row, Man40, [], Today).Followed);

        var measured = MarkerReading.Common(Glucose(), Row(Glucose()), Man40, [Value(Today.AddMonths(-13), 0.9m, "g/L")], Today);
        Assert.True(measured.Late);
    }

    [Fact]
    public void A_common_row_refuses_the_own_marker_fields_and_an_own_marker_refuses_personal_settings()
    {
        var row = Row(Glucose());
        Assert.Throws<ArgumentException>(() => row.Update("x", "g/L", null, null, null, null, 12, null));
        Assert.Throws<ArgumentException>(() => row.Describe("x", null, null));
        Assert.Throws<ArgumentException>(() => row.SetPersonal(2, 1, null, null));
        var own = Marker.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "X", "u", null, null, null, null, 12, null);
        Assert.Throws<ArgumentException>(() => own.SetPersonal(null, null, null, 6));
    }

    [Fact]
    public void Moving_a_value_keeps_its_number_and_unit_and_takes_the_old_lab_range()
    {
        var owner = Guid.NewGuid();
        var household = Guid.NewGuid();
        var profile = Guid.NewGuid();
        var own = Marker.Create(household, owner, profile, "Glycémie", "g/L", 0.7m, 1.1m, null, null, 12, null);
        var common = Marker.Follow(household, owner, profile, Glucose());
        var analysis = Analysis.Create(household, owner, profile, Today, null, null, [new AnalysisEntry(own, 1.04m)], Today);
        analysis.MoveValue(own.Id, common, own.LabMin, own.LabMax);
        var moved = Assert.Single(analysis.Values);
        Assert.Equal((common.Id, 1.04m, "g/L", 0.7m, 1.1m), (moved.MarkerId, moved.Value, moved.Unit, moved.LabMin, moved.LabMax));

        var both = Analysis.Create(household, owner, profile, Today, null, null, [new AnalysisEntry(own, 1m), new AnalysisEntry(common, 1m)], Today);
        Assert.Throws<ArgumentException>(() => both.MoveValue(own.Id, common, null, null));
    }

    [Fact]
    public void A_profile_takes_a_sex_and_a_birth_date_in_the_past()
    {
        var profile = MemberProfile.Create(Guid.NewGuid(), "Moi");
        profile.SetFacts(" Homme ", new DateOnly(1986, 3, 1), Today);
        Assert.Equal(("homme", new DateOnly(1986, 3, 1)), (profile.Sex, profile.BirthDate));
        profile.SetFacts(null, null, Today);
        Assert.Equal((null, null), (profile.Sex, profile.BirthDate));
        Assert.Throws<ArgumentException>(() => profile.SetFacts("autre", null, Today));
        Assert.Throws<ArgumentException>(() => profile.SetFacts(null, Today.AddDays(1), Today));
    }
}
