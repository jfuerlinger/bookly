using System.Net;
using Bookly.Client.Verbs;

namespace Bookly.Cli.Tests;

public sealed class CliBasicsTests : IDisposable
{
    private readonly CliRunner _cli = new(() => new Respond(HttpStatusCode.Redirect));

    public void Dispose() => _cli.Dispose();

    [Fact]
    public async Task Help_ListsEveryVerbWithItsOptions()
    {
        var overview = (await _cli.RunAsync()).Out;

        foreach (var verb in VerbCatalog.All)
        {
            Assert.Contains($"  {verb.CommandName} ", overview);
            var help = await _cli.RunAsync(verb.Resource, verb.Action, "--help");
            Assert.Equal(0, help.ExitCode);
            Assert.All(verb.Parameters, p => Assert.Contains(p.Positional ? $"<{p.OptionName}>" : $"--{p.OptionName}", help.Out));
        }
    }

    [Fact]
    public async Task WithoutServer_PointsToLogin()
    {
        var run = await _cli.RunAsync("book", "list");

        Assert.Equal(3, run.ExitCode);
        Assert.Contains("bookly login", run.Error);
    }

    [Fact]
    public async Task LoginPageInFrontOfTheServer_CountsAsNotSignedIn()
    {
        _cli.Variables["BOOKLY_SERVER"] = "books.example.com";

        var run = await _cli.RunAsync("book", "list");

        Assert.Equal(3, run.ExitCode);
        Assert.Contains("bookly login", run.Error);
    }

    [Fact]
    public async Task ForeignWebsiteOrOutage_IsUnavailable()
    {
        using var website = new CliRunner(() => new Respond(HttpStatusCode.OK));
        using var outage = new CliRunner(() => new Respond(HttpStatusCode.BadGateway));
        website.Variables["BOOKLY_SERVER"] = outage.Variables["BOOKLY_SERVER"] = "https://books.example.com";

        Assert.Equal(2, (await website.RunAsync("library", "stats")).ExitCode);
        Assert.Equal(2, (await outage.RunAsync("library", "stats")).ExitCode);
    }

    private sealed class Respond(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("books.example.com", request.RequestUri!.Host);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("<html>") });
        }
    }
}
