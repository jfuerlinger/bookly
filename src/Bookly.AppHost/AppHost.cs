var builder = DistributedApplication.CreateBuilder(args);

// The tag must be set before WithDataVolume: PostgreSQL 18 uses a different data directory
// and would not start on the existing local volume.
var postgres = builder.AddPostgres("postgres")
    .WithImageTag("17.6")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume("bookly-postgres-data")
    .WithPgAdmin();

var booklyDatabase = postgres.AddDatabase("booklydb", "bookly");

var api = builder.AddDotnetProject("bookly-api", "../Bookly.Api/Bookly.Api.csproj")
    .WithReference(booklyDatabase)
    .WaitFor(booklyDatabase)
    .WithHttpHealthCheck("/health");

var ui = builder.AddDotnetProject("bookly-ui", "../Bookly.Ui/Bookly.Ui.csproj")
    .WithReference(api)
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WaitFor(api);

// Dev Tunnel (opt-in): expose bookly-ui externally via Microsoft Dev Tunnels CLI.
// Activate by setting DevTunnel:Enabled=true in user secrets or appsettings.Development.json.
// Prerequisite: install devtunnel CLI and run `devtunnel login` once.
if (builder.Configuration["DevTunnel:Enabled"] == "true")
{
    builder.AddExecutable("dev-tunnel", "devtunnel", ".",
            "host", "--allow-anonymous", "-p", "5044")
        .WaitFor(ui);
}

builder.Build().Run();
