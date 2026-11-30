using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using LifeOS.Api.Health;
using LifeOS.Application.Health.Contracts;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0026: followed genetic variants read in the account's genotype file, private to the account.</summary>
[Collection(PostgresCollection.Name)]
public sealed class HealthGenotypeTests(PostgresContainerFixture postgres)
{
    private const string Raw = "# Source: SelfDecode\n# Assembly: GRCh38\n# rsid\tchromosome\tposition\tgenotype\n" +
        "rs1801133\t1\t11796321\tAG\nrs429358\t19\t44908684\tTT\nrs7412\t19\t44908822\tCC\nrs4988235\t2\t135851076\tAG\n";

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<HealthDocumentDto> UploadAsync(HttpClient client, string name, string content)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent("autre"), "type");
        form.Add(new StringContent("Génotype"), "title");
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(file, "files", name);
        return await Read<HealthDocumentDto>(await client.PostAsync("/api/health/documents/with-files", form));
    }

    [Fact]
    public async Task Variants_are_read_in_the_genotype_file_and_give_apoe()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var marker = await Read<MarkerDto>(await client.PostAsJsonAsync("/api/health/markers", new MarkerRequest("Homocystéine", "µmol/L", 5, 15, 5, 8, 0, null)));

        // Followed before any file: not read yet.
        var mthfr = await Read<GeneticVariantDto>(await client.PostAsJsonAsync("/api/health/genotype/variants",
            new GeneticVariantRequest("rs1801133", "MTHFR", "MTHFR C677T", "Méthylation", "A", [marker.Id], "Active les folates.")));
        Assert.Equal(("unread", (int?)null), (mthfr.Status, mthfr.Copies));
        Assert.Equal([marker.Id], mthfr.MarkerIds);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/health/genotype/lookup", new GenotypeLookupRequest(["rs7412"]))).StatusCode);

        var doc = await UploadAsync(client, "selfdecode.txt", Raw);
        var genotype = await Read<GenotypeDto>(await client.PutAsJsonAsync("/api/health/genotype/source", new GenotypeSourceRequest(doc.Id, doc.Files[0].Id)));
        Assert.Equal(("selfdecode.txt", "found", "AG", (int?)1), (genotype.Source!.FileName, genotype.Variants[0].Status, genotype.Variants[0].Genotype, genotype.Variants[0].Copies));

        await Read<GeneticVariantDto>(await client.PostAsJsonAsync("/api/health/genotype/variants", new GeneticVariantRequest("rs429358", "APOE", null, "Cardio", "C", null)));
        var apoe2 = await Read<GeneticVariantDto>(await client.PostAsJsonAsync("/api/health/genotype/variants", new GeneticVariantRequest("rs7412", "APOE", null, "Cardio", "T", null)));
        Assert.Equal(("found", (int?)0), (apoe2.Status, apoe2.Copies));
        var missing = await Read<GeneticVariantDto>(await client.PostAsJsonAsync("/api/health/genotype/variants", new GeneticVariantRequest("rs10455872", "LPA", null, "Cardio", "G", null)));
        Assert.Equal("not_found", missing.Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/health/genotype/variants", new GeneticVariantRequest("rs7412", null, null, null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/health/genotype/variants",
            new GeneticVariantRequest("rs1", null, null, null, null, [Guid.NewGuid()]))).StatusCode);

        var all = await Read<GenotypeDto>(await client.GetAsync("/api/health/genotype"));
        Assert.Equal(("E3/E3", "TT", "CC"), (all.ApoE.Label, all.ApoE.Rs429358, all.ApoE.Rs7412));
        Assert.Equal(["Cardio", "Méthylation"], all.Groups);

        var lookup = await Read<List<GenotypeLookupDto>>(await client.PostAsJsonAsync("/api/health/genotype/lookup", new GenotypeLookupRequest(["RS4988235", "rs1"])));
        Assert.Equal([new GenotypeLookupDto("rs4988235", "AG"), new GenotypeLookupDto("rs1", null)], lookup);

        // Another account sees nothing and cannot point at this file.
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        Assert.Empty((await Read<GenotypeDto>(await other.GetAsync("/api/health/genotype"))).Variants);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PutAsJsonAsync("/api/health/genotype/source", new GenotypeSourceRequest(doc.Id, doc.Files[0].Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/health/genotype/variants/{mthfr.Id}")).StatusCode);

        // Deleting the document forgets the file; the variants stay.
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/health/documents/{doc.Id}")).StatusCode);
        var after = await Read<GenotypeDto>(await client.GetAsync("/api/health/genotype"));
        Assert.Equal((null, 4), (after.Source, after.Variants.Count));
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/health/genotype/variants/{mthfr.Id}")).StatusCode);
    }
}
