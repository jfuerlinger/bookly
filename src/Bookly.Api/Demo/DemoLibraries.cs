using Bookly.Core.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Bookly.Api.Demo;

/// <summary>
/// One database in memory per visitor. So the demo can be used like the real library, but nothing a visitor
/// enters reaches the database of the users or another visitor. It disappears when the visitor has left.
/// </summary>
internal sealed class DemoLibraries : IDisposable
{
    public static readonly TimeSpan IdleTime = TimeSpan.FromHours(1);
    /// <summary>Beyond that the demo that was unused for the longest time ends.</summary>
    public const int MaxCount = 30;
    /// <summary>In pages of 4 KB, so 6 MB. Anonymous visitors must not fill the memory.</summary>
    private const int MaxPages = 1536;

    private readonly Dictionary<Guid, Library> _libraries = [];
    private readonly Lock _lock = new();
    private readonly TimeProvider _time;
    private readonly ITimer _cleanup;

    public DemoLibraries(TimeProvider time)
    {
        _time = time;
        _cleanup = time.CreateTimer(_ => RemoveUnused(), null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));
    }

    public int Count
    {
        get
        {
            lock (_lock)
                return _libraries.Count;
        }
    }

    /// <summary>Creates the sample library if the visitor is new, was away for too long, or the server restarted.</summary>
    public DbContextOptions<BooklyDbContext> Open(Guid visitor)
    {
        lock (_lock)
        {
            if (!_libraries.TryGetValue(visitor, out var library))
            {
                if (_libraries.Count >= MaxCount)
                    Remove(_libraries.MinBy(l => l.Value.LastUsed).Key);
                _libraries[visitor] = library = Create();
            }
            library.LastUsed = _time.GetUtcNow();
            return library.Options;
        }
    }

    public void Dispose()
    {
        _cleanup.Dispose();
        lock (_lock)
        {
            foreach (var visitor in _libraries.Keys.ToList())
                Remove(visitor);
        }
    }

    private Library Create()
    {
        // The database lives as long as one connection is open. A pool would keep it alive after its end.
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = $"demo-{Guid.NewGuid():N}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared,
            Pooling = false,
        }.ToString());
        try
        {
            connection.Open();
            using (var limit = connection.CreateCommand())
            {
                limit.CommandText = $"PRAGMA max_page_count = {MaxPages}";
                limit.ExecuteNonQuery();
            }

            var options = new DbContextOptionsBuilder<BooklyDbContext>().UseSqlite(connection.ConnectionString).Options;
            using var db = new DemoDbContext(options);
            db.Database.EnsureCreated();
            DemoSamples.AddTo(db, _time.GetUtcNow().UtcDateTime);
            db.SaveChanges();
            return new Library(connection, options);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private void RemoveUnused()
    {
        lock (_lock)
        {
            var end = _time.GetUtcNow() - IdleTime;
            foreach (var visitor in _libraries.Where(l => l.Value.LastUsed <= end).Select(l => l.Key).ToList())
                Remove(visitor);
        }
    }

    private void Remove(Guid visitor)
    {
        if (_libraries.Remove(visitor, out var library))
            library.Connection.Dispose();
    }

    private sealed class Library(SqliteConnection connection, DbContextOptions<BooklyDbContext> options)
    {
        public SqliteConnection Connection => connection;
        public DbContextOptions<BooklyDbContext> Options => options;
        public DateTimeOffset LastUsed { get; set; }
    }
}

/// <summary>The same model in SQLite, which does not remember that all times are UTC.</summary>
internal sealed class DemoDbContext(DbContextOptions<BooklyDbContext> options) : BooklyDbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcConverter>();

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
