using System.Net;
using System.Text;
using Bookly.Contracts;
using Bookly.Core.Services;

namespace Bookly.Core.Tests.Services;

public class PlaceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(48.23, 14.11, 48.31, 14.29, 16)]
    [InlineData(48.23, 14.11, 48.23, 14.11, 1)]
    [InlineData(0, 179.95, 0, -179.95, 11)]
    public void Distance_IsInWholeKilometres(double lat1, double lon1, double lat2, double lon2, int expected) =>
        Assert.Equal(expected, Geo.DistanceKm(new(lat1, lon1), new(lat2, lon2)));

    [Fact]
    public async Task Finder_ReadsPlaces()
    {
        var (finder, handler) = Create("""{"results":[{"name":"Marchtrenk","admin1":"Oberösterreich","country":"Österreich","latitude":48.19,"longitude":14.11}]}""");

        var place = Assert.Single(await finder.FindAsync("Bad Hall & Co", Ct));

        Assert.Equal(new PlaceDto("Marchtrenk", "Oberösterreich", "Österreich", 48.19, 14.11), place);
        Assert.Contains("name=Bad%20Hall%20%26%20Co&", handler.LastUri!.Query);
    }

    [Fact]
    public async Task Finder_WithoutResults_ReturnsNothing()
    {
        var (finder, _) = Create("""{"generationtime_ms":0.5}""");
        Assert.Empty(await finder.FindAsync("xyz", Ct));
    }

    [Fact]
    public async Task Finder_WithBrokenAnswer_Fails()
    {
        var (finder, _) = Create("<html>");
        await Assert.ThrowsAsync<HttpRequestException>(() => finder.FindAsync("Linz", Ct));
    }

    private static (OpenMeteoPlaceFinder Finder, StubHandler Handler) Create(string body)
    {
        var handler = new StubHandler(body);
        return (new OpenMeteoPlaceFinder(new HttpClient(handler)), handler);
    }

    private sealed class StubHandler(string body) : HttpMessageHandler
    {
        public Uri? LastUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
