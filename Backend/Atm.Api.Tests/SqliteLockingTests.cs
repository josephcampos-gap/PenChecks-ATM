using Microsoft.Data.Sqlite;

namespace Atm.Api.Tests;

// Proof for the money-transaction design: a transaction started through EF Core takes SQLite's
// database-wide write lock at BEGIN, so "read balance -> validate -> write" cannot interleave.
public class SqliteLockingTests
{
    private const int SqliteBusy = 5;

    [Fact]
    public void RawConnection_DefaultBeginTransaction_TakesWriteLockImmediately()
    {
        using var db = new TestDatabase(busyTimeoutSeconds: 1);
        using var first = OpenConnection(db);
        using var second = OpenConnection(db);

        using var held = first.BeginTransaction();

        var error = Assert.Throws<SqliteException>(() => second.BeginTransaction());
        Assert.Equal(SqliteBusy, error.SqliteErrorCode);
    }

    [Fact]
    public void RawConnection_DeferredTransaction_DoesNotLockUntilWrite()
    {
        using var db = new TestDatabase(busyTimeoutSeconds: 1);
        using var first = OpenConnection(db);
        using var second = OpenConnection(db);

        using var held = first.BeginTransaction(deferred: true);
        using var other = second.BeginTransaction(deferred: true);
        // Both started: deferred transactions only lock on their first write. This is the
        // behavior that would allow two withdrawals to read the same balance.
    }

    [Fact]
    public async Task EfCore_BeginTransactionAsync_IsImmediate()
    {
        using var db = new TestDatabase(busyTimeoutSeconds: 1);
        await using var first = db.CreateContext();
        await using var second = db.CreateContext();

        await using var held = await first.Database.BeginTransactionAsync();

        var error = await Assert.ThrowsAsync<SqliteException>(() => second.Database.BeginTransactionAsync());
        Assert.Equal(SqliteBusy, error.SqliteErrorCode);
    }

    [Fact]
    public async Task EfCore_SecondTransaction_WaitsAndSucceeds_AfterFirstCommits()
    {
        using var db = new TestDatabase(busyTimeoutSeconds: 5);
        await using var first = db.CreateContext();
        await using var second = db.CreateContext();

        await using var held = await first.Database.BeginTransactionAsync();
        var waiting = Task.Run(() => second.Database.BeginTransactionAsync());

        await Task.Delay(300);
        Assert.False(waiting.IsCompleted, "second transaction should be waiting for the write lock");

        await held.CommitAsync();
        await using var acquired = await waiting;
    }

    private static SqliteConnection OpenConnection(TestDatabase db)
    {
        var connection = new SqliteConnection(db.ConnectionString);
        connection.Open();
        return connection;
    }
}
