using System.IO.Pipelines;
using System.Text.Json;
using Bookly.Api.Integration.Tests.Infrastructure;
using Bookly.Client;
using Bookly.Client.Verbs;
using Bookly.Mcp;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Bookly.Cli.Tests;

public sealed class McpServerTests(PostgresContainer postgres) : ApiTestBase(postgres)
{
    private async Task WithClientAsync(Func<McpClient, Task> test)
    {
        Pipe toServer = new(), toClient = new();
        var options = new McpServerOptions();
        BooklyMcpServer.Configure(options, _ => new BooklyApi(Client));
        await using var server = McpServer.Create(
            new StreamServerTransport(toServer.Reader.AsStream(), toClient.Writer.AsStream()), options);
        var running = server.RunAsync(Ct);
        await using (var client = await McpClient.CreateAsync(
            new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()), cancellationToken: Ct))
            await test(client);
        await toServer.Writer.CompleteAsync();
        await running;
    }

    private static string Text(CallToolResult result) => ((TextContentBlock)Assert.Single(result.Content)).Text;

    [Fact]
    public Task Tools_MatchTheVerbsOfTheCli() => WithClientAsync(async client =>
    {
        var tools = (await client.ListToolsAsync(cancellationToken: Ct)).ToDictionary(t => t.Name, t => t.ProtocolTool);

        Assert.Equal(VerbCatalog.All.Select(v => v.ToolName).Order(), tools.Keys.Order());
        foreach (var verb in VerbCatalog.All)
        {
            var tool = tools[verb.ToolName];
            Assert.Equal(
                verb.Parameters.Select(p => p.Name).Order(),
                tool.InputSchema.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order());
            Assert.Equal(verb.Effect == VerbEffect.Read, tool.Annotations!.ReadOnlyHint);
        }
        Assert.True(tools["book_delete"].Annotations!.DestructiveHint);
    });

    [Fact]
    public Task Books_AddUpdateListDelete() => WithClientAsync(async client =>
    {
        async Task<CallToolResult> Call(string tool, object arguments) => await client.CallToolAsync(
            tool,
            JsonSerializer.SerializeToElement(arguments).Deserialize<Dictionary<string, object?>>(),
            cancellationToken: Ct);

        var added = await Call("book_add_manual", new { title = "Momo", authors = new[] { "Michael Ende" }, lentTo = "Anna", pageCount = 304 });
        Assert.NotEqual(true, added.IsError);
        var id = JsonDocument.Parse(Text(added)).RootElement.GetProperty("id").GetInt32();

        var updated = JsonDocument.Parse(Text(await Call("book_update", new { id, lentTo = (string?)null, rating = 5 }))).RootElement;
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("lentTo").ValueKind);
        Assert.Equal(304, updated.GetProperty("pageCount").GetInt32());

        Assert.Contains("Momo", Text(await Call("book_list", new { search = "ende", lentOnly = false })));
        var export = JsonDocument.Parse(Text(await Call("library_export", new { }))).RootElement;
        Assert.Contains("\"skipped\"", Text(await Call("library_import", new { library = export })));

        Assert.NotEqual(true, (await Call("book_delete", new { id })).IsError);
        var missing = await Call("book_get", new { id });
        Assert.True(missing.IsError);
        Assert.Contains("gibt es nicht", Text(missing));

        Assert.Contains("rating", Text(await Call("book_add_manual", new { title = "X", rating = 9 })));
        Assert.Contains("id fehlt", Text(await Call("book_get", new { })));
        Assert.Contains("Unbekannter Parameter", Text(await Call("book_list", new { titel = "x" })));
    });
}
