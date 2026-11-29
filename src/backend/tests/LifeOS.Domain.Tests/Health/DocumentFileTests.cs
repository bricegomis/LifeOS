using LifeOS.Domain.Health;

namespace LifeOS.Domain.Tests.Health;

public sealed class DocumentFileTests
{
    [Theory]
    [InlineData("genome.txt", "application/octet-stream", "text/plain")]
    [InlineData("Export.CSV", "application/vnd.ms-excel", "text/csv")]
    [InlineData("rapport.docx", "", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("image", "image/jpeg", "image/jpeg")]
    [InlineData("bilan.pdf", "application/pdf; charset=binary", "application/pdf")]
    public void The_type_comes_from_the_extension_then_the_declared_type(string name, string declared, string expected) =>
        Assert.Equal(expected, HealthDocumentFile.ContentTypeFor(name, declared));

    [Theory]
    [InlineData("page.html", "text/html")]
    [InlineData("logo.svg", "image/svg+xml")]
    [InlineData("script", "application/javascript")]
    [InlineData("programme.exe", "application/octet-stream")]
    public void Formats_a_browser_could_run_are_refused(string name, string declared) =>
        Assert.Null(HealthDocumentFile.ContentTypeFor(name, declared));

    [Fact]
    public void A_document_accepts_a_text_file() =>
        Assert.Equal("text/plain", HealthDocument.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "bilan", "Génotype", new DateOnly(2026, 11, 1), null, null,
            new DateOnly(2026, 11, 29), DateTimeOffset.UtcNow).AddFile("a.bin", "text/plain", 10, "genome.txt").ContentType);
}
