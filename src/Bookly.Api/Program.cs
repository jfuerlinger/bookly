using Bookly.Api;
using Bookly.Api.Endpoints;
using Bookly.Api.Security;
using Bookly.Contracts;
using Bookly.Core;
using Bookly.Core.Data;
using Bookly.Core.UseCases;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<BooklyDbContext>("booklydb");
builder.AddApiKey();
builder.Services.AddBooklyCore();
builder.Services.AddHostedService<CoverWorker>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<ApiKeyMiddleware>();
app.UseMiddleware<UserMiddleware>();

// Bookly runs as a single instance, so migrating at startup is safe; EF also takes a database lock.
if (app.Configuration.GetValue("Database:MigrateOnStartup", defaultValue: true))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<BooklyDbContext>().Database.MigrateAsync();

    var firstOwner = app.Configuration["Users:FirstOwner"];
    if (string.IsNullOrWhiteSpace(firstOwner) && app.Environment.IsDevelopment())
        firstOwner = UserHeader.DevelopmentUser;
    await scope.ServiceProvider.GetRequiredService<IAssignFirstOwnerUseCase>().ExecuteAsync(firstOwner);
}

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference("/docs", options => options.WithTitle("Bookly API"));
}

app.MapLibraryEndpoints();
app.MapCommunityEndpoints();

app.Run();
