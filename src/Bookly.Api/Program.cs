using Bookly.Api;
using Bookly.Api.Demo;
using Bookly.Api.Endpoints;
using Bookly.Api.Security;
using Bookly.Core;
using Bookly.Core.Data;
using Bookly.Core.UseCases;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<BooklyDbContext>("booklydb");
builder.Services.AddDemo();
builder.AddApiKey();
builder.Services.AddBooklyCore();
builder.Services.AddHostedService<CoverWorker>();
builder.Services.AddHostedService<GenreWorker>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddUserLimiter();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<DeletedAccounts>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<ApiKeyMiddleware>();
app.UseMiddleware<DemoMiddleware>();
app.UseMiddleware<UserMiddleware>();
app.UseRateLimiter();

// Bookly runs as a single instance, so migrating at startup is safe; EF also takes a database lock.
if (app.Configuration.GetValue("Database:MigrateOnStartup", defaultValue: true))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<BooklyDbContext>().Database.MigrateAsync();

    await scope.ServiceProvider.GetRequiredService<IAssignFirstOwnerUseCase>()
        .ExecuteAsync(OperatorAccount.GetEmail(app.Configuration, app.Environment));
}

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference("/docs", options => options.WithTitle("Bookly API"));
}

app.MapLibraryEndpoints();
app.MapCommunityEndpoints();
app.MapModerationEndpoints();

app.Run();
