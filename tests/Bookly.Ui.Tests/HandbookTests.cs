using System.Net;
using System.Text.RegularExpressions;
using Bookly.Ui.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Bookly.Ui.Tests;

public sealed partial class HandbookTests
{
    [GeneratedRegex("href=\"(?<url>[^\"]+)\"")]
    private static partial Regex Links();

    [GeneratedRegex("src=\"(?<url>[^\"]+)\"")]
    private static partial Regex Pictures();

    public static TheoryData<string> Chapters => [.. Handbook.Pages.Keys];

    [Fact]
    public void Overview_LinksEveryChapter()
    {
        var overview = Handbook.Pages[""].Html;

        Assert.True(Handbook.Pages.Count > 1);
        Assert.All(Handbook.Pages.Keys.Where(c => c.Length > 0), c => Assert.Contains($"href=\"hilfe/{c}\"", overview));
    }

    [Theory]
    [MemberData(nameof(Chapters))]
    public void InternalLinks_LeadToExistingPagesAndHeadings(string chapter)
    {
        foreach (var url in Links().Matches(Handbook.Pages[chapter].Html).Select(m => WebUtility.HtmlDecode(m.Groups["url"].Value)))
        {
            if (url.StartsWith("https://", StringComparison.Ordinal))
                continue;

            var parts = url.Split('#');
            Assert.StartsWith("hilfe", parts[0]);
            var target = Assert.Contains(parts[0]["hilfe".Length..].TrimStart('/'), Handbook.Pages);
            if (parts.Length == 2)
                Assert.Contains($"id=\"{Uri.UnescapeDataString(parts[1])}\"", target.Html);
        }
    }

    [Fact]
    public async Task Pictures_AreServed()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using var client = factory.CreateClient();

        var urls = Handbook.Pages.Values.SelectMany(p => Pictures().Matches(p.Html)).Select(m => m.Groups["url"].Value).Distinct().ToList();

        Assert.NotEmpty(urls);
        foreach (var url in urls)
        {
            using var response = await client.GetAsync(url, TestContext.Current.CancellationToken);
            Assert.Equal((url, HttpStatusCode.OK), (url, response.StatusCode));
            Assert.NotEmpty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public void Render_KeepsExternalLinks_AndOpensThemInANewTab() =>
        Assert.Contains(
            "href=\"https://example.com\" target=\"_blank\" rel=\"noopener\"",
            Handbook.Render("", "# Titel\n\n[Seite](https://example.com)").Html);
}
