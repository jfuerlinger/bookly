using Bookly.Core.Data;
using Bookly.Core.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Bookly.Api.Integration.Tests.Infrastructure;

/// <summary>
/// The real API against the TestContainers PostgreSQL instance. Only the external metadata
/// providers are stubbed, so tests run without network access. The API migrates itself at startup.
/// </summary>
public sealed class BooklyApiFactory(string connectionString, string? apiKey = null, string? firstOwner = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(apiKey is null ? "Development" : "Production");
        builder.UseSetting("ConnectionStrings:booklydb", connectionString);
        builder.UseSetting("InternalApi:Key", apiKey);
        builder.UseSetting("Users:FirstOwner", firstOwner);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IBookMetadataProvider>();
            services.AddTransient<IBookMetadataProvider, StubMetadataProvider>();
            services.RemoveAll<ICoverFinder>();
            services.RemoveAll<ICoverDownloader>();
            services.AddSingleton<ICoverDownloader, StubCoverDownloader>();
            // Would work on the books of the tests at the same time
            foreach (var worker in services.Where(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType?.Name is "CoverWorker" or "GenreWorker").ToList())
                services.Remove(worker);
        });
    }

    public async Task ClearDatabaseAsync()
    {
        var (scope, db) = CreateDbScope();
        using (scope)
        {
            // Takes everything that belongs to them along
            await db.Users.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Caller is responsible for disposing the scope.</summary>
    public (IServiceScope Scope, BooklyDbContext Db) CreateDbScope()
    {
        var scope = Services.CreateScope();
        return (scope, scope.ServiceProvider.GetRequiredService<BooklyDbContext>());
    }
}
