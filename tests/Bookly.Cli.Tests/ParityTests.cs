using System.Text.Json;
using Bookly.Client.Verbs;
using Bookly.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Bookly.Cli.Tests;

/// <summary>Fails when the API gains something that CLI and MCP server do not offer yet.</summary>
public sealed class ParityTests
{
    [Fact]
    public void EveryApiEndpoint_HasAVerb()
    {
        using var factory = new WebApplicationFactory<global::Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:booklydb", "Host=unused");
            builder.UseSetting("Database:MigrateOnStartup", "false");
        });
        var endpoints = factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(s => s.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("/api/", StringComparison.Ordinal) == true)
            .Select(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName ?? $"(ohne Namen) {e.RoutePattern.RawText}")
            .Distinct()
            .Order();

        Assert.Equal(endpoints, VerbCatalog.All.SelectMany(v => v.Endpoints).Distinct().Order());
    }

    [Theory]
    [InlineData("book add-by-isbn", typeof(IsbnScanRequest))]
    [InlineData("book add-from-amazon", typeof(AmazonLinkRequest))]
    [InlineData("book add-manual", typeof(AddBookManuallyRequest))]
    [InlineData("book update", typeof(BookInput))]
    [InlineData("book list", typeof(BookQuery))]
    [InlineData("book rate", typeof(RatingInput))]
    [InlineData("shared recommend", typeof(RecommendationQuery))]
    [InlineData("author add", typeof(AuthorInput))]
    [InlineData("author update", typeof(AuthorInput))]
    [InlineData("library set-visibility", typeof(VisibilityInput))]
    [InlineData("profile update", typeof(ProfileInput))]
    [InlineData("profile set-location", typeof(LocationInput))]
    [InlineData("profile set-welcome-tour", typeof(WelcomeTourInput))]
    [InlineData("shared nearby", typeof(NearbyQuery))]
    [InlineData("person books", typeof(SharedBookQuery))]
    [InlineData("chat send", typeof(MessageInput))]
    [InlineData("person report", typeof(ReportInput))]
    public void EveryApiField_IsAParameter(string command, Type request)
    {
        var fields = request.GetProperties().Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name)).Order();
        var parameters = VerbCatalog.All.Single(v => v.CommandName == command).Parameters.Select(p => p.Name);

        Assert.Equal(fields, parameters.Where(p => p != "id").Order());
    }

    [Fact]
    public void Names_AreUnique()
    {
        Assert.Distinct(VerbCatalog.All.Select(v => v.ToolName));
        foreach (var verb in VerbCatalog.All)
        {
            Assert.Distinct(verb.Parameters.Select(p => p.Name));
            Assert.Distinct(verb.Parameters.Select(p => p.OptionName));
            Assert.DoesNotContain(verb.Parameters, p => p.OptionName is "output" or "file" or "force" or "help");
        }
    }
}
