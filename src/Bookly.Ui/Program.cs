using System.Globalization;
using System.Text.Json;
using Bookly.Client;
using Bookly.Ui.Components;
using Bookly.Ui.Security;
using Bookly.Ui.Security.OwnLogin;
using Bookly.Ui.Services;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;

var culture = CultureInfo.GetCultureInfo("de-AT");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
LoginMode.Add(builder);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Without a fixed location every new container would invalidate open sessions.
if (builder.Configuration["DataProtection:KeyPath"] is { Length: > 0 } keyPath)
{
    builder.Services.AddDataProtection()
        .SetApplicationName("Bookly")
        .PersistKeysToFileSystem(new DirectoryInfo(keyPath));
}

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<Visitor>();
builder.Services.AddScoped<CircuitHandler, Visitor.CircuitWatcher>();

builder.Services.AddScoped<Inbox>();
builder.Services.AddScoped<WelcomeTour>();
builder.Services.AddTransient<AccountDeletionHandler>();
builder.Services.AddHttpClient<LibraryClient>(ConfigureApiClient).AddHttpMessageHandler<AccountDeletionHandler>();
builder.Services.AddHttpClient(nameof(BooklyApi), ConfigureApiClient).AddHttpMessageHandler<AccountDeletionHandler>().AddTypedClient((client, services) =>
{
    services.GetRequiredService<Visitor>().AddTo(client);
    return new BooklyApi(client);
});
builder.Services.AddLibraryMcp();
builder.Services.AddHttpClient(LibraryGateway.HttpClientName, ConfigureApiClient).AddHttpMessageHandler<AccountDeletionHandler>();

var legal = builder.Configuration.GetSection(LegalOptions.SectionName).Get<LegalOptions>() ?? new LegalOptions();
builder.Services.AddSingleton(legal);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseSecurityHeaders();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
OwnLogin.Use(app);
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
OwnLogin.UseLimits(app);

app.MapDefaultEndpoints();
LoginPages.AllowFiles(app.MapStaticAssets());
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapLibraryMcp();
app.MapLibraryGateway();
app.MapHandbookPictures();
app.MapLegalPages(legal, hasApple: app.Services.GetService<OwnLoginOptions>() is { HasApple: true });
OwnLogin.Map(app);

// The address contains a version, so a browser never has to ask twice for the same cover.
app.MapGet("/covers/{id:int}", async (int id, LibraryClient library, HttpContext context, CancellationToken cancellationToken) =>
{
    if (TourSamples.CoverAddress(id) is { } sample)
        return Results.LocalRedirect(sample);

    if (await library.GetCoverAsync(id, cancellationToken) is not var (content, contentType))
    {
        // An image request has no use for the "not found" page
        context.Features.Get<IStatusCodePagesFeature>()?.Enabled = false;
        return Results.NotFound();
    }

    context.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
    return Results.File(content, contentType);
});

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
