using System.Net;
using Bookly.Core.Services;

namespace Bookly.Api.Tests;

public class DnbProviderTests
{
    private const string Isbn = "9783161484100";

    private static DnbProvider Create(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(new HttpClient(new FakeHttpHandler(body, status)));

    private static string Response(string fields) =>
        $"""
        <searchRetrieveResponse xmlns="http://www.loc.gov/zing/srw/"><records><record><recordData>
        <record xmlns="http://www.loc.gov/MARC21/slim">{fields}</record>
        </recordData></record></records></searchRetrieveResponse>
        """;

    private static string Field(string tag, params (string Code, string Value)[] subfields) =>
        $"<datafield tag=\"{tag}\">{string.Concat(subfields.Select(s => $"<subfield code=\"{s.Code}\">{s.Value}</subfield>"))}</datafield>";

    [Fact]
    public async Task LookupAsync_MapsMarcRecord()
    {
        var provider = Create(Response(
            Field("020", ("a", Isbn), ("9", "978-3-16-148410-0"))
            + Field("041", ("a", "ger"))
            + Field("100", ("a", "Ende, Michael"), ("4", "aut"))
            + Field("245", ("a", "\u0098Die\u009c unendliche Geschichte"), ("b", "Roman"))
            + Field("264", ("b", "Thienemann"), ("c", "[2019]"))
            + Field("300", ("a", "474 Seiten"))
            + Field("700", ("a", "Quadflieg, Roswitha"), ("4", "ill"))));

        var result = await provider.LookupAsync(Isbn);

        Assert.NotNull(result);
        Assert.Equal("Die unendliche Geschichte", result.Title);
        Assert.Equal("Roman", result.Subtitle);
        Assert.Equal(["Michael Ende"], result.Authors);
        Assert.Equal("Thienemann", result.Publisher);
        Assert.Equal(new DateOnly(2019, 1, 1), result.PublishedOn);
        Assert.Equal("de", result.Language);
        Assert.Equal(474, result.PageCount);
        Assert.Equal("DNB", result.Source);
    }

    [Fact]
    public async Task LookupAsync_OtherIsbnInResult_ReturnsNull()
    {
        var provider = Create(Response(Field("020", ("a", "9783161484117")) + Field("245", ("a", "Anderes Buch"))));

        Assert.Null(await provider.LookupAsync(Isbn));
    }

    [Fact]
    public async Task LookupAsync_ForeignIsbn_IsFound()
    {
        var provider = Create(Response(
            Field("020", ("a", "9780135957059"))
            + Field("041", ("a", "eng"))
            + Field("245", ("a", "Pragmatic Programmer, The: Your journey to mastery"))));

        var result = await provider.LookupAsync("9780135957059", TestContext.Current.CancellationToken);

        Assert.Equal("The Pragmatic Programmer: Your journey to mastery", result?.Title);
        Assert.Equal("en", result?.Language);
    }

    [Theory]
    [InlineData("9783161484100", true)]
    [InlineData("9780135957059", false)]
    public void KnowsBest_OnlyGermanPublishers(string isbn, bool expected) =>
        Assert.Equal(expected, ((IBookMetadataProvider)Create("")).KnowsBest(isbn));
}
