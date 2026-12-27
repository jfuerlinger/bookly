using System.Net;
using Bookly.Api.Integration.Tests.Infrastructure;
using Bookly.Api.Security;
using Bookly.Contracts;
using Microsoft.Extensions.Options;

namespace Bookly.Api.Integration.Tests;

[Collection(IntegrationTestCollection.Name)]
public sealed class ApiKeyIntegrationTests(PostgresContainer postgres)
{
    private const string Key = "0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("wrong", HttpStatusCode.Unauthorized)]
    [InlineData(Key, HttpStatusCode.OK)]
    public async Task Production_RequiresKey(string? sent, HttpStatusCode expected)
    {
        await using var factory = new BooklyApiFactory(postgres.ConnectionString, Key);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(UserHeader.Name, "reader@example.com");
        if (sent is not null)
            client.DefaultRequestHeaders.Add(ApiKeyOptions.HeaderName, sent);

        var response = await client.GetAsync("/api/library/books", TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("nobody")]
    [InlineData("A B <a@example.com>")]
    public async Task Production_RequiresAUser(string? user)
    {
        await using var factory = new BooklyApiFactory(postgres.ConnectionString, Key);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyOptions.HeaderName, Key);
        if (user is not null)
            client.DefaultRequestHeaders.Add(UserHeader.Name, UserHeader.Encode(user));

        var response = await client.GetAsync("/api/library/books", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Production_HealthNeedsNoKey_AndDocsAreHidden()
    {
        await using var factory = new BooklyApiFactory(postgres.ConnectionString, Key);
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/openapi/v1.json", ct)).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short")]
    public async Task Production_WithoutProperKey_DoesNotStart(string key)
    {
        await using var factory = new BooklyApiFactory(postgres.ConnectionString, key);

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }
}
