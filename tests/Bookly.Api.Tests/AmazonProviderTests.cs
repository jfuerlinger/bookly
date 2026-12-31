using System.Net;
using Bookly.Core;
using Bookly.Core.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bookly.Api.Tests;

public class AmazonProviderTests
{
    private const string Isbn = "9783161484100";
    private const string OtherIsbn = "9780306406157";
    private const string Image = "https://m.media-amazon.com/images/I/81abcDEF+1L";

    private readonly ManualTime _time = new();
    private readonly CountingHandler _handler = new(Page());

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string Page(string isbn13 = "978-3161484100", string authors = "", string image = "") =>
        $$"""
        <html><body>
        <span id="productTitle"> Die Stadt am Fluss: Roman </span>
        <div id="bylineInfo">
          <span class="author"><a class="a-link-normal" href="/x">Anna Beispiel</a>
            <span class="contribution"><span>(Autor)</span></span></span>
          <span class="author"><a class="a-link-normal" href="/y">Udo Muster</a>
            <span class="contribution"><span>(Übersetzer)</span></span></span>{{authors}}
        </div>
        <img id="landingImage" src="{{Image}}._SY342_.jpg"
             data-a-dynamic-image='{"{{Image}}._SY466_.jpg":[300,466]}' {{image}}>
        <div id="bookDescription_feature_div"><div class="a-expander-content"><p>Erster   Absatz.</p><p>Zweiter<br>Absatz.</p></div></div>
        <div id="detailBullets_feature_div"><ul>
          <li><span class="a-list-item"><span class="a-text-bold">Herausgeber &rlm; : &lrm; </span><span>Beispielverlag; 2. Edition (5. März 2024)</span></span></li>
          <li><span class="a-list-item"><span class="a-text-bold">Sprache &rlm; : &lrm; </span><span>Deutsch</span></span></li>
          <li><span class="a-list-item"><span class="a-text-bold">Taschenbuch &rlm; : &lrm; </span><span>1.234 Seiten</span></span></li>
          <li><span class="a-list-item"><span class="a-text-bold">ISBN-13 &rlm; : &lrm; </span><span>{{isbn13}}</span></span></li>
        </ul></div>
        </body></html>
        """;

    private AmazonProvider Create(string? enabled = "true") => new(
        new HttpClient(_handler),
        _access ??= new AmazonAccess(_time),
        new ConfigurationBuilder().AddInMemoryCollection([new("Amazon:Enabled", enabled)]).Build(),
        NullLogger<AmazonProvider>.Instance);

    private AmazonAccess? _access;

    [Fact]
    public async Task LookupAsync_MapsProductPage()
    {
        var result = await Create().LookupAsync(Isbn, Token);

        Assert.NotNull(result);
        Assert.Equal("https://www.amazon.de/dp/316148410X", _handler.LastUrl);
        Assert.Equal("Die Stadt am Fluss: Roman", result.Title);
        Assert.Equal(["Anna Beispiel"], result.Authors);
        Assert.Equal("Beispielverlag", result.Publisher);
        Assert.Equal(new DateOnly(2024, 3, 5), result.PublishedOn);
        Assert.Equal("de", result.Language);
        Assert.Equal(1234, result.PageCount);
        Assert.Equal("Erster Absatz.\nZweiter\nAbsatz.", result.Description);
        Assert.Equal("316148410X", result.Isbn10);
        Assert.Equal(Isbn, result.Isbn13);
        Assert.Equal("Amazon", result.Source);
    }

    /// <summary>Amazon compresses the page even if nobody asks for it; unread, it looks like a block.</summary>
    [Fact]
    public void HttpClient_UnpacksCompressedPages()
    {
        using var services = new ServiceCollection().AddLogging().AddBooklyCore().BuildServiceProvider();
        var handler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(nameof(AmazonProvider));
        while (handler is DelegatingHandler { InnerHandler: { } inner })
            handler = inner;

        Assert.Equal(DecompressionMethods.All, Assert.IsType<SocketsHttpHandler>(handler).AutomaticDecompression);
    }

    [Fact]
    public async Task LookupAsync_CoverIsOfferedInThreeSizes()
    {
        var result = await Create().LookupAsync(Isbn, Token);

        Assert.NotNull(result);
        Assert.Equal($"{Image}._SY160_.jpg", result.CoverSmallUrl);
        Assert.Equal($"{Image}._SY466_.jpg", result.CoverMediumUrl);
        Assert.Equal($"{Image}._SL1000_.jpg", result.CoverLargeUrl);
    }

    [Fact]
    public async Task LookupAsync_ImageFromForeignHost_IsIgnored()
    {
        _handler.Body = Page().Replace("m.media-amazon.com", "example.com");

        var result = await Create().LookupAsync(Isbn, Token);

        Assert.NotNull(result);
        Assert.Null(result.CoverMediumUrl);
    }

    [Fact]
    public async Task LookupAsync_PageOfAnotherBook_ReturnsNull()
    {
        _handler.Body = Page(isbn13: "978-0306406157");

        Assert.Null(await Create().LookupAsync(Isbn, Token));
        Assert.Equal(1, _handler.Requests);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public async Task LookupAsync_NotEnabled_AsksNothing(string? enabled)
    {
        Assert.Null(await Create(enabled).LookupAsync(Isbn, Token));
        Assert.Equal(0, _handler.Requests);
    }

    [Fact]
    public async Task LookupAsync_IsbnWithoutIsbn10_AsksNothing()
    {
        Assert.Null(await Create().LookupAsync("9791032305690", Token));
        Assert.Equal(0, _handler.Requests);
    }

    [Fact]
    public async Task LookupAsync_SameIsbnAgain_IsAnsweredFromCacheUntilItExpires()
    {
        await Create().LookupAsync(Isbn, Token);
        _time.Advance(TimeSpan.FromDays(6));
        Assert.NotNull(await Create().LookupAsync(Isbn, Token));
        Assert.Equal(1, _handler.Requests);

        _time.Advance(TimeSpan.FromDays(2));
        await Create().LookupAsync(Isbn, Token);
        Assert.Equal(2, _handler.Requests);
    }

    [Fact]
    public async Task LookupAsync_UnknownBook_IsRemembered()
    {
        _handler.Status = HttpStatusCode.NotFound;

        Assert.Null(await Create().LookupAsync(Isbn, Token));
        Assert.Null(await Create().LookupAsync(Isbn, Token));
        Assert.Equal(1, _handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "")]
    [InlineData(HttpStatusCode.TooManyRequests, "")]
    [InlineData(HttpStatusCode.Forbidden, "")]
    [InlineData(HttpStatusCode.Accepted, "")]
    [InlineData(HttpStatusCode.OK, "<form action='/errors/validateCaptcha'></form>")]
    public async Task LookupAsync_Blocked_StopsAskingForTwelveHours(HttpStatusCode status, string body)
    {
        (_handler.Status, _handler.Body) = (status, body);
        Assert.Null(await Create().LookupAsync(Isbn, Token));

        _time.Advance(TimeSpan.FromHours(11));
        Assert.Null(await Create().LookupAsync(OtherIsbn, Token));
        Assert.Equal(1, _handler.Requests);

        (_handler.Status, _handler.Body) = (HttpStatusCode.OK, Page());
        _time.Advance(TimeSpan.FromHours(2));
        Assert.NotNull(await Create().LookupAsync(Isbn, Token));
    }

    [Fact]
    public async Task LookupAsync_Unreachable_PausesBriefly()
    {
        _handler.Status = HttpStatusCode.InternalServerError;
        await Assert.ThrowsAsync<HttpRequestException>(() => Create().LookupAsync(Isbn, Token));

        Assert.Null(await Create().LookupAsync(OtherIsbn, Token));
        Assert.Equal(1, _handler.Requests);
    }

    [Fact]
    public async Task WaitForTurnAsync_SpacesRequestsAndRefusesLongQueues()
    {
        var access = new AmazonAccess(_time);

        Assert.True(await access.WaitForTurnAsync(Token));
        var second = access.WaitForTurnAsync(Token);
        var third = access.WaitForTurnAsync(Token);
        Assert.False(second.IsCompleted);
        Assert.False(await access.WaitForTurnAsync(Token));

        _time.Advance(TimeSpan.FromSeconds(3));
        Assert.True(await second);
        Assert.False(third.IsCompleted);
        _time.Advance(TimeSpan.FromSeconds(3));
        Assert.True(await third);
    }

    [Fact]
    public async Task AddBooklyCore_AsksAmazonLastAndWithoutTheHostsRetries()
    {
        var hostRequests = 0;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(
            new ConfigurationBuilder().AddInMemoryCollection([new("Amazon:Enabled", "true")]).Build());
        services.ConfigureHttpClientDefaults(http => http.AddHttpMessageHandler(() => new PassThroughHandler(() => hostRequests++)));
        services.AddBooklyCore();
        services.AddHttpClient<AmazonProvider>().ConfigurePrimaryHttpMessageHandler(() => _handler);
        await using var root = services.BuildServiceProvider();

        var amazon = root.GetServices<IBookMetadataProvider>().Last();

        Assert.Equal("Amazon", amazon.SourceName);
        Assert.NotNull(await amazon.LookupAsync(Isbn, Token));
        Assert.Equal(0, hostRequests);
    }

    private sealed class CountingHandler(string body) : HttpMessageHandler
    {
        public string Body { get; set; } = body;
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public int Requests { get; private set; }
        public string? LastUrl { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            LastUrl = request.RequestUri?.ToString();
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) });
        }
    }

    private sealed class PassThroughHandler(Action onRequest) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            onRequest();
            return base.SendAsync(request, cancellationToken);
        }
    }

    /// <summary>Clock and timers that only move when the test says so.</summary>
    private sealed class ManualTime : TimeProvider
    {
        private readonly List<ManualTimer> _timers = [];
        private DateTimeOffset _now = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(() => callback(state), _now + dueTime);
            _timers.Add(timer);
            return timer;
        }

        public void Advance(TimeSpan by)
        {
            _now += by;
            foreach (var timer in _timers.Where(t => t.Due <= _now).ToList())
            {
                _timers.Remove(timer);
                timer.Fire();
            }
        }

        private sealed class ManualTimer(Action fire, DateTimeOffset due) : ITimer
        {
            public DateTimeOffset Due => due;
            public void Fire() => fire();
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;
            public void Dispose() { }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
