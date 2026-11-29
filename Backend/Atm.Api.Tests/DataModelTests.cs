using Atm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Atm.Api.Tests;

public class DataModelTests
{
    [Fact]
    public async Task Migrate_SeedsCheckingAndSavings()
    {
        using var db = new TestDatabase();
        await using var context = db.CreateContext();

        var accounts = await context.Accounts.OrderBy(a => a.Id)
            .Select(a => new { a.Id, a.Name, a.BalanceCents })
            .ToListAsync();

        Assert.Equal(
            [new { Id = 1, Name = "Checking", BalanceCents = 100_000L },
             new { Id = 2, Name = "Savings", BalanceCents = 500_000L }],
            accounts);
    }

    [Fact]
    public async Task NegativeBalance_IsRejectedByCheckConstraint()
    {
        using var db = new TestDatabase();
        await using var context = db.CreateContext();
        var checking = await context.Accounts.SingleAsync(a => a.Id == 1);

        checking.BalanceCents = -1;

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task LedgerEntry_WithUnknownAccount_IsRejectedByForeignKey()
    {
        using var db = new TestDatabase();
        await using var context = db.CreateContext();

        context.LedgerEntries.Add(new LedgerEntry
        {
            AccountId = 99,
            Type = LedgerEntryType.Deposit,
            AmountCents = 100,
            BalanceAfterCents = 100,
            CreatedAt = DateTime.UtcNow,
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }
}
