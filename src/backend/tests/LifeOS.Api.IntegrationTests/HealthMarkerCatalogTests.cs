using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Health;
using LifeOS.Api.Households;
using LifeOS.Application.Health.Contracts;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0033: the shared marker catalogue, ranges by sex and age, report units and ranges, personal settings, linking.</summary>
[Collection(PostgresCollection.Name)]
public sealed class HealthMarkerCatalogTests(PostgresContainerFixture postgres)
{
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task SetFacts(HttpClient client, string? sex, DateOnly? birthDate)
    {
        var profile = (await client.GetFromJsonAsync<JsonElement>("/api/households/members")).GetProperty("memberProfiles")[0];
        Assert.True((await client.PutAsJsonAsync($"/api/households/profiles/{profile.GetProperty("id").GetGuid()}",
            new UpdateMemberProfileRequest(profile.GetProperty("displayName").GetString()!, 1, sex, birthDate))).IsSuccessStatusCode);
    }

    private static async Task<MarkerDto> Common(HttpClient client, string key) =>
        (await Read<MarkerListDto>(await client.GetAsync("/api/health/markers?includeArchived=true"))).Markers.Single(m => m.CatalogKey == key);

    [Fact]
    public void The_shipped_catalogue_is_valid()
    {
        var catalog = new MarkerCatalogData();
        Assert.True(catalog.All.Count >= 70);
        Assert.Empty(LifeOS.Domain.Health.MarkerCatalogRules.Problems(catalog.All));
    }

    [Fact]
    public void Non_hdl_cholesterol_follows_the_lipid_entries_with_a_risk_based_target()
    {
        var catalog = new MarkerCatalogData();
        var ldl = catalog.Find("cholesterol-ldl")!;
        var nonHdl = catalog.Find("cholesterol-non-hdl")!;
        Assert.Equal("Cholestérol non-HDL", nonHdl.Name);
        Assert.Equal(["Non-HDL-C", "Cholestérol non HDL", "LDL + VLDL"], nonHdl.Aliases!);
        Assert.Equal((ldl.Unit, ldl.FrequencyMonths), (nonHdl.Unit, nonHdl.FrequencyMonths));
        Assert.Equal(ldl.Units!, nonHdl.Units!);
        Assert.Equal(ldl.Panels!, nonHdl.Panels!);
        Assert.Equal(ldl.Screening!, nonHdl.Screening!);
        Assert.Equal(1.91m, nonHdl.ToReference(1.91m, "g/L"));
        Assert.Equal(1.91m, decimal.Round(nonHdl.ToReference(4.94m, "mmol/L")!.Value, 2)); // 1 g/L = 2.586 mmol/L
        Assert.Equal(1.91m, nonHdl.ToReference(191, "mg/dL"));

        var man = new LifeOS.Domain.Health.ProfileFacts("homme", new DateOnly(1985, 3, 1));
        var (lab, target) = nonHdl.RangesFor(man, new DateOnly(2026, 12, 11));
        Assert.Equal(((decimal?)null, (decimal?)2.0m), (lab!.LabMin, lab.LabMax)); // Bioliance: < 2.00 g/L
        Assert.Equal(((decimal?)null, (decimal?)1.3m), (target!.TargetMin, target.TargetMax)); // ESC/EAS, moderate risk
    }

    [Fact]
    public async Task A_non_hdl_value_in_mmol_per_litre_is_placed_against_the_report_range()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        await SetFacts(client, "homme", new DateOnly(1985, 3, 1));
        var nonHdl = await Common(client, "cholesterol-non-hdl");
        Assert.Equal((true, true, (decimal?)2.0m, (decimal?)1.3m), (nonHdl.Followed, nonHdl.Due, nonHdl.LabMax, nonHdl.TargetMax)); // lipid screening, man from 40

        var analysis = await Read<AnalysisDto>(await client.PostAsJsonAsync("/api/health/analyses", new AnalysisRequest(new DateOnly(2026, 12, 11), "Bioliance", null, null,
            [new AnalysisValueRequest(nonHdl.Id, 4.94m, "mmol/L", null, 5.17m)])));
        var value = Assert.Single(analysis.Values);
        Assert.Equal((4.94m, "mmol/L", (decimal?)1.91m), (value.RawValue, value.RawUnit, value.Value is { } v ? decimal.Round(v, 2) : null));
        Assert.Equal("normal", value.Status); // inside the report's < 5.17 mmol/L, above the 1.30 g/L target
    }

    [Fact]
    public async Task A_new_account_reads_the_catalogue_with_the_ranges_of_its_profile()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var ferritin = await Common(client, "ferritine");
        Assert.Equal(("ng/mL", true, (decimal?)null), (ferritin.Unit, ferritin.NeedsFacts, ferritin.LabMin));
        Assert.Contains("µg/L", ferritin.Units);

        await SetFacts(client, "homme", new DateOnly(1985, 3, 1));
        var list = await Read<MarkerListDto>(await client.GetAsync("/api/health/markers"));
        Assert.Equal("homme", list.Sex);
        ferritin = list.Markers.Single(m => m.CatalogKey == "ferritine");
        Assert.Equal(((decimal?)15, (decimal?)275, (decimal?)80, (decimal?)150, "catalog", false), (ferritin.LabMin, ferritin.LabMax, ferritin.TargetMin, ferritin.TargetMax, ferritin.TargetOrigin, ferritin.NeedsFacts));
        // 41 years old: the fasting glucose screening (from 45) does not apply yet, the lipid one (men from 40) does.
        Assert.False(list.Markers.Single(m => m.CatalogKey == "glycemie-a-jeun").Followed);
        var ldl = list.Markers.Single(m => m.CatalogKey == "cholesterol-ldl");
        Assert.Equal((true, true), (ldl.Followed, ldl.Due));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/households/profiles/" +
            (await client.GetFromJsonAsync<JsonElement>("/api/households/members")).GetProperty("memberProfiles")[0].GetProperty("id").GetGuid(),
            new UpdateMemberProfileRequest("Moi", 1, "autre", null))).StatusCode);
    }

    [Fact]
    public async Task A_value_keeps_its_report_unit_and_range_and_is_converted_on_read()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        await SetFacts(client, "homme", new DateOnly(1985, 3, 1));
        var vitaminD = await Common(client, "vitamine-d");
        var analysis = await Read<AnalysisDto>(await client.PostAsJsonAsync("/api/health/analyses", new AnalysisRequest(null, "Labo", null, null,
            [new AnalysisValueRequest(vitaminD.Id, 100, "nmol/L", 75, 250)])));
        var value = Assert.Single(analysis.Values);
        Assert.Equal((100m, "nmol/L", (decimal?)40.06m, (decimal?)75, (decimal?)250), (value.RawValue, value.RawUnit, value.Value, value.LabMin, value.LabMax));

        var marker = await Common(client, "vitamine-d");
        Assert.True(marker.Followed); // a value follows a common marker
        Assert.Equal(vitaminD.Id, marker.Id);
        Assert.Equal("report", Assert.Single(marker.Values).LabOrigin);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/health/analyses", new AnalysisRequest(null, null, null, null,
            [new AnalysisValueRequest(vitaminD.Id, 100, "mg/L")]))).StatusCode); // a unit the catalogue does not convert
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/health/analyses", new AnalysisRequest(null, null, null, null,
            [new AnalysisValueRequest(vitaminD.Id, 100, "nmol/L", 250, 75)]))).StatusCode);
    }

    [Fact]
    public async Task Personal_settings_follow_and_stop_following_a_common_marker()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        await SetFacts(client, "homme", new DateOnly(1985, 3, 1));
        var ferritin = await Common(client, "ferritine");
        Assert.False(ferritin.Followed);

        var set = await Read<MarkerDto>(await client.PutAsJsonAsync($"/api/health/markers/{ferritin.Id}/settings",
            new MarkerSettingsRequest(100, 200, "Avis de mon médecin", 6)));
        Assert.Equal(((decimal?)100, (decimal?)200, "personal", "Avis de mon médecin", 6, (int?)6), (set.TargetMin, set.TargetMax, set.TargetOrigin, set.TargetReason, set.FrequencyMonths, set.PersonalFrequencyMonths));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/health/markers/{ferritin.Id}",
            new MarkerRequest("Ferritine", "ng/mL", null, null, null, null, 12, null))).StatusCode); // the shared card is read-only

        Assert.True((await Read<MarkerDto>(await client.PostAsync($"/api/health/markers/{ferritin.Id}/follow", null))).Followed);
        Assert.False((await Read<MarkerDto>(await client.PostAsync($"/api/health/markers/{ferritin.Id}/follow?stop=true", null))).Followed);
        var back = await Read<MarkerDto>(await client.PutAsJsonAsync($"/api/health/markers/{ferritin.Id}/settings", new MarkerSettingsRequest(null, null, null, null)));
        Assert.Equal(("catalog", (int?)null, 12), (back.TargetOrigin, back.PersonalFrequencyMonths, back.FrequencyMonths));

        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/health/markers/{ferritin.Id}")).StatusCode); // the id is the account's own
    }

    [Fact]
    public async Task An_own_marker_is_linked_to_the_catalogue_with_its_values()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var own = await Read<MarkerDto>(await client.PostAsJsonAsync("/api/health/markers", new MarkerRequest("Ferritine", "µg/L", 30, 400, 70, 150, 6, ["Bilan fer"])));
        await Read<AnalysisDto>(await client.PostAsJsonAsync("/api/health/analyses", new AnalysisRequest(null, null, null, null, [new AnalysisValueRequest(own.Id, 90)])));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/health/markers/{own.Id}/link", new MarkerLinkRequest("vitamine-d"))).StatusCode); // unit not accepted
        var linked = await Read<MarkerDto>(await client.PostAsJsonAsync($"/api/health/markers/{own.Id}/link", new MarkerLinkRequest("ferritine")));
        Assert.Equal(("common", "ferritine", true), (linked.Kind, linked.CatalogKey, linked.Followed));
        var value = Assert.Single(linked.Values);
        Assert.Equal((90m, "µg/L", (decimal?)30, (decimal?)400, "report"), (value.RawValue, value.RawUnit, value.LabMin, value.LabMax, value.LabOrigin));
        Assert.Equal((70m, 6), (linked.TargetMin, linked.FrequencyMonths)); // what differed from the catalogue became personal
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/health/markers/{own.Id}")).StatusCode);
    }
}
