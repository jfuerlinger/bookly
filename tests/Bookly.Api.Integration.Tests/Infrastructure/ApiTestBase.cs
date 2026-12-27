using Bookly.Contracts;

namespace Bookly.Api.Integration.Tests.Infrastructure;

/// <summary>Starts the API on an empty library for every test.</summary>
[Collection(IntegrationTestCollection.Name)]
public abstract class ApiTestBase(PostgresContainer postgres) : IAsyncLifetime
{
    protected BooklyApiFactory Factory { get; } = new(postgres.ConnectionString);
    protected HttpClient Client { get; private set; } = null!;
    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Acts as another user than <see cref="Client"/>, who is the development user.</summary>
    protected HttpClient CreateClientFor(string email)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Add(UserHeader.Name, UserHeader.Encode(email));
        return client;
    }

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
