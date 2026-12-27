using System.Globalization;
using System.Text.Json;
using Bookly.Ui.Components;
using Bookly.Ui.Security;
using Bookly.Ui.Services;
using Microsoft.AspNetCore.DataProtection;

var culture = CultureInfo.GetCultureInfo("de-AT");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddCloudflareAccess();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Without a fixed location every new container would invalidate open sessions.
if (builder.Configuration["DataProtection:KeyPath"] is { Length: > 0 } keyPath)
{
    builder.Services.AddDataProtection()
        .SetApplicationName("Bookly")
        .PersistKeysToFileSystem(new DirectoryInfo(keyPath));
}

builder.Services.AddHttpClient<LibraryClient>(ConfigureApiClient);
builder.Services.AddHttpClient(LibraryGateway.HttpClientName, ConfigureApiClient);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseSecurityHeaders();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapDefaultEndpoints();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapLibraryGateway();

app.MapGet("/export", async (LibraryClient library, CancellationToken cancellationToken) =>
{
    var result = await library.ExportAsync(cancellationToken);
    return result.Value is { } export
        ? Results.File(
            JsonSerializer.SerializeToUtf8Bytes(export, JsonSerializerOptions.Web),
            "application/json",
            $"bookly-{DateTime.Now:yyyy-MM-dd}.json")
        : Results.Problem(result.Error, statusCode: StatusCodes.Status502BadGateway);
});

app.Run();

void ConfigureApiClient(HttpClient client)
{
    client.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"] ?? "https+http://bookly-api");
    if (builder.Configuration["InternalApi:Key"] is { Length: > 0 } key)
        client.DefaultRequestHeaders.Add("X-Bookly-Key", key);
}
