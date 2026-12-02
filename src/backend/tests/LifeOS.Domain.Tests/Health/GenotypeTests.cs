using LifeOS.Domain.Health;

namespace LifeOS.Domain.Tests.Health;

public sealed class GenotypeTests
{
    private static GeneticVariant Variant(string rsid = "rs1801133", string? watch = "A") =>
        GeneticVariant.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), rsid, "MTHFR", null, "Méthylation", watch, null);

    [Fact]
    public void A_raw_export_gives_only_the_asked_rsids()
    {
        var file = "# Source: SelfDecode\n# rsid\tchromosome\tposition\tgenotype\nrs1\t1\t10\tAG\nRS1801133\t1\t11796321\tag\nrs7412\t19\t44908822\tCC\nrs9\t1\t12\t--\nbad line\n";
        var found = GenotypeFile.Find(new StringReader(file), new HashSet<string> { "rs1801133", "rs7412", "rs9", "rs404" });
        Assert.Equal(new Dictionary<string, string> { ["rs1801133"] = "AG", ["rs7412"] = "CC", ["rs9"] = "--" }, found);
    }

    [Fact]
    public void A_variant_counts_the_copies_of_the_watched_allele()
    {
        var v = Variant();
        Assert.Equal(("unread", (int?)null), (v.Status, v.Copies));
        v.RecordReading("AG", DateTimeOffset.UtcNow);
        Assert.Equal(("found", (int?)1), (v.Status, v.Copies));
        v.RecordReading("AA", DateTimeOffset.UtcNow);
        Assert.Equal(2, v.Copies);
        v.RecordReading("--", DateTimeOffset.UtcNow);
        Assert.Equal(("no_call", (int?)null), (v.Status, v.Copies));
        v.RecordReading(null, DateTimeOffset.UtcNow);
        Assert.Equal("not_found", v.Status);
        Assert.Null(Variant(watch: null).Copies);
    }

    [Fact]
    public void An_rsid_is_checked_and_a_new_one_forgets_the_genotype()
    {
        var v = Variant(" RS1801133 ");
        Assert.Equal(("rs1801133", "MTHFR rs1801133"), (v.Rsid, v.Name));
        v.RecordReading("AG", DateTimeOffset.UtcNow);
        v.Update("rs1801131", "MTHFR", "MTHFR A1298C", "Méthylation", "g", null);
        Assert.Equal(("unread", "G"), (v.Status, v.WatchAllele));
        Assert.Throws<ArgumentException>(() => Variant("1801133"));
        Assert.Throws<ArgumentException>(() => Variant(watch: "X"));
    }

    [Theory]
    [InlineData("TT", "CC", "E3/E3")]
    [InlineData("TC", "CC", "E3/E4")]
    [InlineData("CC", "CC", "E4/E4")]
    [InlineData("TT", "CT", "E2/E3")]
    [InlineData("TT", "TT", "E2/E2")]
    [InlineData("CT", "CT", "E2/E4")]
    public void ApoE_comes_from_rs429358_and_rs7412(string rs429358, string rs7412, string expected) =>
        Assert.Equal(expected, ApoE.From(rs429358, rs7412));

    [Theory]
    [InlineData(null, "CC")]
    [InlineData("TT", "--")]
    [InlineData("CC", "TC")]
    [InlineData("AG", "CC")]
    public void ApoE_is_indeterminate_rather_than_guessed(string? rs429358, string? rs7412) => Assert.Null(ApoE.From(rs429358, rs7412));
}
