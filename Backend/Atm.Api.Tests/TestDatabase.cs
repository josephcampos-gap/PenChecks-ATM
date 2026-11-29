using Atm.Api.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Atm.Api.Tests;

// A real SQLite file per test (not in-memory) so locking and transactions behave as in the app.
public sealed class TestDatabase : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"atm-test-{Guid.NewGuid():N}.db");

    public TestDatabase(int busyTimeoutSeconds = 30)
    {
        ConnectionString = $"Data Source={_path};Default Timeout={busyTimeoutSeconds}";

        // Same migrations the app applies at startup, so tests run against the real schema and seed.
        using var context = CreateContext();
        context.Database.Migrate();
    }

    public string ConnectionString { get; }

    public AppDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(ConnectionString)
            .AddInterceptors(interceptors)
            .Options);

    public void Dispose()
    {
        // Pooled connections keep the file open on Windows, so release them before deleting.
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }
}
