using System.Net;
using System.Net.Http.Headers;
using Bookly.Core.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bookly.Api.Tests;

public class CoverSourceTests
{
    private const string Isbn = "9783257069334";
    private const string Thumbnail = "https://books.google.com/books/content?id=7FQ&printsec=frontcover&img=1&zoom=5";
    private static readonly CoverQuery Query = new(Isbn, "Das Parfum", ["Patrick Süskind"]);

    // As Google sends it, including the escaped ampersands
    private const string Script =
        """var _GBSBookInfo = {"ISBN:9783257069334":{"bib_key":"ISBN:9783257069334","thumbnail_url":"https://books.google.com/books/content?id=7FQ\u0026printsec=frontcover\u0026img=1\u0026zoom=5"}};""";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("image/jpeg", "&zoom=0")]
    [InlineData("image/png", "&zoom=5")] // "image not available"
    public async Task Google_UsesLargeImageOnlyIfThereIsOne(string largeType, string expectedLarge)
    {
        var finder = new GoogleBooksCoverFinder(Client(uri => uri.Contains("jscmd") ? Text(Script) : Image(largeType)));

        var cover = await finder.FindAsync(Query, Ct);

        Assert.Equal(Thumbnail, cover?.MediumUrl);
        Assert.EndsWith(expectedLarge, cover?.LargeUrl);
    }

    [Fact]
    public async Task Google_UnknownBook_ReturnsNull() =>
        Assert.Null(await new GoogleBooksCoverFinder(Client(_ => Text("var _GBSBookInfo = {};"))).FindAsync(Query, Ct));

    [Fact]
    public async Task Google_WithoutIsbn_IsNotAsked()
    {
        var finder = new GoogleBooksCoverFinder(Client(_ => throw new InvalidOperationException()));

        Assert.Null(await finder.FindAsync(Query with { Isbn = null }, Ct));
    }

    [Fact]
    public async Task Amazon_KnownBook_ReturnsImageByIsbn10()
    {
        var cover = await Amazon(_ => Image("image/jpeg")).FindAsync(Query, Ct);

        Assert.Equal("https://m.media-amazon.com/images/P/3257069332.jpg", cover?.LargeUrl);
        Assert.NotNull(await Downloader(_ => Image("image/jpeg")).DownloadAsync(cover!.LargeUrl!, Ct));
    }

    [Fact]
    public async Task Amazon_UnknownBook_AnswersWithATinyGif_ReturnsNull() =>
        Assert.Null(await Amazon(_ => Image("image/gif")).FindAsync(Query, Ct));

    [Fact]
    public async Task Amazon_Blocked_IsAFailure() =>
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Amazon(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)).FindAsync(Query, Ct));

    [Theory]
    [InlineData(Isbn, "false")]
    [InlineData(Isbn, null)]
    [InlineData("9791032305690", "true")]
    [InlineData(null, "true")]
    public async Task Amazon_SwitchedOffOrWithoutIsbn10_IsNotAsked(string? isbn, string? enabled) =>
        Assert.Null(await Amazon(_ => throw new InvalidOperationException("requested"), enabled)
            .FindAsync(Query with { Isbn = isbn }, Ct));

    [Fact]
    public async Task Lookup_FailingSource_AsksTheNextAndReportsFailure()
    {
        var blocked = new GoogleBooksCoverFinder(Client(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)));
        var working = new GoogleBooksCoverFinder(Client(uri => uri.Contains("jscmd") ? Text(Script) : Image("image/jpeg")));

        var fallback = await new CoverLookup([blocked, working], NullLogger<CoverLookup>.Instance).FindAsync(Query, Ct);
        var failure = await new CoverLookup([blocked], NullLogger<CoverLookup>.Instance).FindAsync(Query, Ct);

        Assert.NotNull(fallback.Cover);
        Assert.Null(failure.Cover);
        Assert.True(failure.Failed);
    }

    [Fact]
    public async Task Download_KnownSource_ReturnsImage()
    {
        var file = await Downloader(_ => Image("image/jpeg")).DownloadAsync(Thumbnail, Ct);

        Assert.Equal("image/jpeg", file?.ContentType);
        Assert.Equal([1, 2, 3], file?.Content);
    }

    [Theory]
    [InlineData("https://192.168.1.1/cover.jpg")]
    [InlineData("https://covers.openlibrary.org.example.com/cover.jpg")]
    [InlineData("https://covers.openlibrary.org:8443/cover.jpg")]
    [InlineData("http://covers.openlibrary.org/cover.jpg")]
    [InlineData("file:///etc/passwd")]
    public async Task Download_UnknownSource_IsNeverRequested(string url) =>
        Assert.Null(await Downloader(_ => throw new InvalidOperationException("requested")).DownloadAsync(url, Ct));

    [Theory]
    [InlineData("text/html")]
    [InlineData("image/svg+xml")]
    public async Task Download_OtherContent_IsRejected(string contentType) =>
        Assert.Null(await Downloader(_ => Image(contentType)).DownloadAsync(Thumbnail, Ct));

    private static AmazonCoverFinder Amazon(Func<string, HttpResponseMessage> respond, string? enabled = "true") =>
        new(Client(respond), new ConfigurationBuilder().AddInMemoryCollection([new("Amazon:Enabled", enabled)]).Build());

    private static CoverDownloader Downloader(Func<string, HttpResponseMessage> respond) =>
        new(Client(respond), NullLogger<CoverDownloader>.Instance);

    private static HttpClient Client(Func<string, HttpResponseMessage> respond) => new(new Handler(respond));

    private static HttpResponseMessage Text(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private static HttpResponseMessage Image(string contentType) => new(HttpStatusCode.OK)
    {
        Content = new ByteArrayContent([1, 2, 3]) { Headers = { ContentType = new MediaTypeHeaderValue(contentType) } },
    };

    private sealed class Handler(Func<string, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request.RequestUri!.AbsoluteUri));
    }
}
