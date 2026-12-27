using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bookly.Ui.E2E;

[TestFixture]
public class ScalarDocsTests : BooklyPageTest
{
    [Test]
    public async Task ScalarUI_ShouldBeReachable()
    {
        var response = await Page.GotoAsync($"{ApiBaseUrl}/docs");

        Assert.That(response, Is.Not.Null);
        Assert.That(response!.Status, Is.EqualTo((int)HttpStatusCode.OK));
        await Expect(Page).ToHaveTitleAsync(new Regex("Bookly API|Scalar"));
    }

    [Test]
    public async Task OpenApiJson_ShouldBeReachable()
    {
        var response = await Page.APIRequest.GetAsync($"{ApiBaseUrl}/openapi/v1.json");

        Assert.That(response.Status, Is.EqualTo((int)HttpStatusCode.OK));

        var body = await response.TextAsync();
        var json = JsonDocument.Parse(body);
        Assert.That(json.RootElement.TryGetProperty("openapi", out _), Is.True);
        Assert.That(json.RootElement.TryGetProperty("paths", out _), Is.True);
    }
}
