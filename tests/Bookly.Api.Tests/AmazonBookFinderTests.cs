using System.Net;
using Bookly.Core;
using Bookly.Core.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Bookly.Api.Tests;

public sealed class AmazonBookFinderTests : IDisposable
{
    private readonly RedirectHandler _handler = new();
    private ServiceProvider? _services;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _services?.Dispose();

    private ServiceProvider Services(bool enabled = true)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection([new("Amazon:Enabled", enabled.ToString())]).Build());
        services.AddBooklyCore();
        services.AddHttpClient<IAmazonBookFinder, AmazonBookFinder>().ConfigurePrimaryHttpMessageHandler(() => _handler);
        services.AddHttpClient<AmazonProvider>().ConfigurePrimaryHttpMessageHandler(() => _handler);
        return _services = services.BuildServiceProvider();
    }

    private Task<AmazonFind> FindAsync(string? text, bool enabled = true) =>
        Services(enabled).GetRequiredService<IAmazonBookFinder>().FindAsync(text, Token);

    [Theory]
    [InlineData("https://www.amazon.de/dp/316148410X")]
    [InlineData("https://www.amazon.de/dp/316148410x?ref_=cm_sw_r_cso_cp_apin_dp_ABC&th=1")]
    [InlineData("https://www.amazon.de/Die-Stadt-am-Fluss-Roman/dp/316148410X/ref=sr_1_1?crid=1")]
    [InlineData("http://amazon.de/gp/product/316148410X")]
    [InlineData("https://www.amazon.de/gp/aw/d/316148410X/")]
    [InlineData("https://www.amazon.co.uk/dp/316148410X")]
    [InlineData("Schau dir das an: „Die Stadt“ https://example.com/x und\nhttps://www.amazon.de/-/en/dp/316148410X viel Spaß")]
    public async Task ProductLink_IsReadWithoutAskingAmazon(string text)
    {
        Assert.Equal(new AmazonFind(AmazonFindOutcome.Found, "316148410X"), await FindAsync(text, enabled: false));
        Assert.Empty(_handler.Asked);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Ein Buch")]
    [InlineData("https://www.amazon.de/gp/bestsellers/books")]
    [InlineData("https://www.amazon.de.example.com/dp/316148410X")]
    [InlineData("https://example.com/dp/316148410X")]
    [InlineData("https://amazon.de@example.com/dp/316148410X")]
    [InlineData("https://www.amazon.de:8443/dp/316148410X")]
    [InlineData("https://notamzn.eu/d/abc")]
    [InlineData("ftp://www.amazon.de/dp/316148410X")]
    public async Task OtherText_IsNoProductAndAsksNobody(string? text)
    {
        Assert.Equal(AmazonFindOutcome.NoProduct, (await FindAsync(text)).Outcome);
        Assert.Empty(_handler.Asked);
    }

    [Fact]
    public async Task ShortLink_IsFollowedUntilTheProductIsKnown()
    {
        _handler.Redirects["https://amzn.eu/d/0aBcDeF"] = "https://www.amazon.de/hz/go?x=1";
        _handler.Redirects["https://www.amazon.de/hz/go?x=1"] = "/dp/316148410X?ref_=share";

        Assert.Equal(new AmazonFind(AmazonFindOutcome.Found, "316148410X"), await FindAsync("Die Stadt https://amzn.eu/d/0aBcDeF"));
        Assert.Equal(["https://amzn.eu/d/0aBcDeF", "https://www.amazon.de/hz/go?x=1"], _handler.Asked);
    }

    [Theory]
    [InlineData("http://169.254.169.254/latest")]
    [InlineData("https://example.com/dp/316148410X")]
    [InlineData("http://localhost:5199/dp/316148410X")]
    public async Task ShortLink_NeverLeavesAmazon(string target)
    {
        _handler.Redirects["https://amzn.eu/d/1"] = target;

        Assert.Equal(AmazonFindOutcome.NoProduct, (await FindAsync("https://amzn.eu/d/1")).Outcome);
        Assert.Single(_handler.Asked);
    }

    [Fact]
    public async Task ShortLink_InACircle_Ends()
    {
        _handler.Redirects["https://amzn.eu/d/1"] = "https://amzn.eu/d/1";

        Assert.Equal(AmazonFindOutcome.NoProduct, (await FindAsync("https://amzn.eu/d/1")).Outcome);
        Assert.Equal(5, _handler.Asked.Count);
    }

    [Fact]
    public async Task ShortLink_WithAmazonSwitchedOff_AsksNobody()
    {
        Assert.Equal(AmazonFindOutcome.Unavailable, (await FindAsync("https://amzn.eu/d/1", enabled: false)).Outcome);
        Assert.Empty(_handler.Asked);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, AmazonFindOutcome.NoProduct)]
    [InlineData(HttpStatusCode.ServiceUnavailable, AmazonFindOutcome.Unavailable)]
    [InlineData(HttpStatusCode.OK, AmazonFindOutcome.Unavailable)]
    public async Task ShortLink_WithoutRedirect(HttpStatusCode status, AmazonFindOutcome expected)
    {
        _handler.Status = status;
        Assert.Equal(expected, (await FindAsync("https://amzn.eu/d/1")).Outcome);
    }

    [Fact]
    public async Task ProductWithoutIsbn10_IsLookedUpOnItsPage_WhichAlsoFillsTheBook()
    {
        (_handler.Status, _handler.Body) = (HttpStatusCode.OK, Page("979-1032305690"));

        Assert.Equal(new AmazonFind(AmazonFindOutcome.Found, "9791032305690"), await FindAsync("https://www.amazon.de/dp/B0ABCDEFGH"));

        var book = await _services!.GetRequiredService<AmazonProvider>().LookupAsync("9791032305690", Token);
        Assert.Equal("Die Stadt am Fluss", book?.Title);
        Assert.Equal("9791032305690", book?.Isbn13);
        Assert.Null(book?.Isbn10);
        Assert.Equal(["https://www.amazon.de/dp/B0ABCDEFGH"], _handler.Asked);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "<span id='productTitle'>Toaster</span>", AmazonFindOutcome.NoIsbn)]
    [InlineData(HttpStatusCode.NotFound, "", AmazonFindOutcome.NoIsbn)]
    [InlineData(HttpStatusCode.OK, "<form action='/errors/validateCaptcha'></form>", AmazonFindOutcome.Unavailable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "", AmazonFindOutcome.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, "", AmazonFindOutcome.Unavailable)]
    public async Task ProductPage_WithoutIsbn(HttpStatusCode status, string body, AmazonFindOutcome expected)
    {
        (_handler.Status, _handler.Body) = (status, body);
        Assert.Equal(expected, (await FindAsync("https://www.amazon.de/dp/B0ABCDEFGH")).Outcome);
    }

    private static string Page(string isbn13) =>
        $"""
        <span id="productTitle">Die Stadt am Fluss</span>
        <div id="detailBullets_feature_div"><span class="a-text-bold">ISBN-13 : </span><span>{isbn13}</span></div>
        """;

    private sealed class RedirectHandler : HttpMessageHandler
    {
        public Dictionary<string, string> Redirects { get; } = [];
        public List<string> Asked { get; } = [];
        public HttpStatusCode Status { get; set; } = HttpStatusCode.NotFound;
        public string Body { get; set; } = "";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!.AbsoluteUri);
            if (!Redirects.TryGetValue(request.RequestUri.AbsoluteUri, out var target))
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) });

            var response = new HttpResponseMessage(HttpStatusCode.MovedPermanently);
            response.Headers.Location = new Uri(target, UriKind.RelativeOrAbsolute);
            return Task.FromResult(response);
        }
    }
}
