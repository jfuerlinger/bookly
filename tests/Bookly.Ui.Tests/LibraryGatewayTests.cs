using System.Net;
using System.Net.Http.Json;
using System.Text;
using Bookly.Ui.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Bookly.Ui.Tests;

public sealed class LibraryGatewayTests : IDisposable
{
    private readonly ApiStub _api = new();
    private readonly WebApplicationFactory<Program> _factory;

    public LibraryGatewayTests() => _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        // Development runs without a login; CloudflareAccessTests cover the login of this route
        builder.UseEnvironment("Development");
        builder.UseSetting("ApiBaseUrl", "http://api");
        builder.UseSetting("InternalApi:Key", "internal-secret");
        builder.ConfigureServices(services => services
            .AddHttpClient(LibraryGateway.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => _api));
    });

    public void Dispose() => _factory.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Get_ForwardsPathQueryAndInternalKey()
    {
        _api.Respond = () => Json(HttpStatusCode.OK, """{"items":[],"totalCount":0}""");

        var response = await _factory.CreateClient().GetAsync("/api/library/books?search=a%26b&take=5", Ct);

        Assert.Equal("""{"items":[],"totalCount":0}""", await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("http://api/api/library/books?search=a%26b&take=5", _api.Uri!.AbsoluteUri);
        Assert.Equal("internal-secret", _api.Key);
    }

    [Fact]
    public async Task Post_ForwardsBodyAndStatus()
    {
        _api.Respond = () => Json(HttpStatusCode.Created, """{"id":7}""");

        var response = await _factory.CreateClient().PostAsJsonAsync("/api/library/isbn-scan", new { isbn = "123" }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("""{"isbn":"123"}""", _api.Body);
        Assert.Equal("application/json", _api.ContentType);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task Problems_ArriveAsJson_NotAsErrorPage(HttpStatusCode status)
    {
        _api.Respond = () => Json(status, """{"detail":"Nichts gefunden."}""");

        var response = await _factory.CreateClient().GetAsync("/api/library/books/1", Ct);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal("""{"detail":"Nichts gefunden."}""", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Delete_ForwardsEmptyAnswer()
    {
        _api.Respond = () => new HttpResponseMessage(HttpStatusCode.NoContent);

        Assert.Equal(HttpStatusCode.NoContent, (await _factory.CreateClient().DeleteAsync("/api/library/books/1", Ct)).StatusCode);
        Assert.Equal(HttpMethod.Delete, _api.Method);
    }

    [Fact]
    public async Task RejectedInternalKey_IsNotReportedAsMissingLogin()
    {
        _api.Respond = () => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        Assert.Equal(HttpStatusCode.BadGateway, (await _factory.CreateClient().GetAsync("/api/library/stats", Ct)).StatusCode);
    }

    [Fact]
    public async Task Outage_GivesFriendlyProblem()
    {
        _api.Respond = () => throw new HttpRequestException("connection refused by 10.0.0.1");

        var response = await _factory.CreateClient().PostAsJsonAsync("/api/library/isbn-scan", new { }, Ct);
        var body = await response.Content.ReadAsStringAsync(Ct);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("nicht erreichbar", body);
        Assert.DoesNotContain("10.0.0.1", body);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class ApiStub : HttpMessageHandler
    {
        public Func<HttpResponseMessage> Respond { get; set; } = () => Json(HttpStatusCode.OK, "{}");
        public Uri? Uri { get; private set; }
        public HttpMethod? Method { get; private set; }
        public string? Key { get; private set; }
        public string? Body { get; private set; }
        public string? ContentType { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri = request.RequestUri;
            Method = request.Method;
            Key = request.Headers.GetValues("X-Bookly-Key").Single();
            if (request.Content is not null)
            {
                Body = await request.Content.ReadAsStringAsync(cancellationToken);
                ContentType = request.Content.Headers.ContentType?.MediaType;
            }
            return Respond();
        }
    }
}
