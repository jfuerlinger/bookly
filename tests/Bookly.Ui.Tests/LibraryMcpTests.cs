using System.Net;
using System.Text;
using Bookly.Client;
using Bookly.Client.Verbs;
using Bookly.Contracts;
using Bookly.Ui.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Bookly.Ui.Tests;

public sealed class LibraryMcpTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        // Development runs without a login; CloudflareAccessTests cover the login of this route
        builder.UseEnvironment("Development");
        builder.UseSetting("ApiBaseUrl", "http://api");
        builder.UseSetting("InternalApi:Key", "internal-secret");
        builder.ConfigureServices(services => services
            .AddHttpClient(nameof(BooklyApi))
            .ConfigurePrimaryHttpMessageHandler(() => new ApiStub()));
    });

    public void Dispose() => _factory.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Client_ListsAllToolsAndCallsTheApiWithTheInternalKey()
    {
        await using var client = await McpClient.CreateAsync(
            new HttpClientTransport(
                new HttpClientTransportOptions { Endpoint = new Uri("http://localhost" + LibraryMcp.Path) }, _factory.CreateClient()),
            cancellationToken: Ct);

        Assert.Equal(VerbCatalog.All.Count, (await client.ListToolsAsync(cancellationToken: Ct)).Count);

        var result = await client.CallToolAsync("library_stats", cancellationToken: Ct);
        Assert.Contains("\"ownedBooks\": 7", ((TextContentBlock)Assert.Single(result.Content)).Text);
    }

    /// <summary>Browsers send such a request to foreign sites without asking, with the user's login cookie.</summary>
    [Fact]
    public async Task RequestThatAnyWebsiteCouldSend_IsRejected()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, LibraryMcp.Path)
        {
            Content = new StringContent(
                """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"library_stats","arguments":{}}}""",
                Encoding.UTF8,
                "text/plain"),
        };
        request.Headers.TryAddWithoutValidation("Accept", "application/json, text/event-stream");

        var response = await _factory.CreateClient().SendAsync(request, Ct);

        Assert.False(response.IsSuccessStatusCode);
    }

    private sealed class ApiStub : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("internal-secret", request.Headers.GetValues("X-Bookly-Key").Single());
            Assert.Equal(UserHeader.DevelopmentUser, UserHeader.Decode(request.Headers.GetValues(UserHeader.Name).Single()));
            Assert.Equal("http://api/api/library/stats", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"ownedBooks":7}""", Encoding.UTF8, "application/json"),
            });
        }
    }
}
