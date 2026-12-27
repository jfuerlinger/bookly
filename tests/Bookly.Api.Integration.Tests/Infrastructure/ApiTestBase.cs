namespace Bookly.Api.Integration.Tests.Infrastructure;

/// <summary>Starts the API on an empty library for every test.</summary>
[Collection(IntegrationTestCollection.Name)]
public abstract class ApiTestBase(PostgresContainer postgres) : IAsyncLifetime
{
    protected BooklyApiFactory Factory { get; } = new(postgres.ConnectionString);
    protected HttpClient Client { get; private set; } = null!;
    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        Client = Factory.CreateClient();
        await Factory.ClearDatabaseAsync();
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
