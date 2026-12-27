using Bookly.Client;
using Bookly.Mcp;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;

namespace Bookly.Ui.Services;

/// <summary>MCP server for assistants like Claude, behind the same login as the pages (fallback policy).</summary>
internal static class LibraryMcp
{
    public const string Path = "/mcp";

    public static void AddLibraryMcp(this IServiceCollection services)
    {
        services.AddMcpServer().WithHttpTransport(http => http.SessionMode = HttpServerSessionMode.Stateless);
        services.Configure<McpServerOptions>(options =>
            BooklyMcpServer.Configure(options, request => request!.GetRequiredService<BooklyApi>()));
    }

    public static void MapLibraryMcp(this IEndpointRouteBuilder routes) => routes.MapMcp(Path);
}
