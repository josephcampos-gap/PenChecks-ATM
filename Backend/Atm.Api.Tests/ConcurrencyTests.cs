using Atm.Api.Domain;
using Atm.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Atm.Api.Tests;

// Many operations at once, each with its own DbContext (like separate HTTP requests).
// The money invariants must hold no matter how the operations interleave.
public class ConcurrencyTests : IDisposable
{
    private const int Checking = 1;
    private const int Savings = 2;
    private const long SeedTotalCents = 600_000;

    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task ConcurrentTransfers_PreserveTotal_AndNeverGoNegative()
    {
        var transfers = Enumerable.Range(0, 40).Select(i => i % 2 == 0
            ? (From: Checking, To: Savings, Amount: 100m + i % 6 * 100m)
            : (From: Savings, To: Checking, Amount: 100m + i % 6 * 100m));

        await RunConcurrently(transfers.Select(t => (Func<BankingService, Task>)(s => s.TransferAsync(t.From, t.To, t.Amount))));

        var balances = await BalancesCents();
        Assert.Equal(SeedTotalCents, balances.Values.Sum());
        Assert.All(balances.Values, cents => Assert.True(cents >= 0));
        await AssertLedgerReconcilesWithBalances(balances);
    }

    [Fact]
    public async Task ConcurrentDeposits_LoseNoUpdates()
    {
        await RunConcurrently(Enumerable.Repeat<Func<BankingService, Task>>(s => s.DepositAsync(Checking, 1m), 50));

        var balances = await BalancesCents();
        Assert.Equal(105_000, balances[Checking]);
        await using var context = _db.CreateContext();
        Assert.Equal(50, await context.LedgerEntries.CountAsync());
        await AssertLedgerReconcilesWithBalances(balances);
    }

    [Fact]
    public async Task ConcurrentWithdrawals_NeverOverdraw()
    {
        var succeeded = await RunConcurrently(
            Enumerable.Repeat<Func<BankingService, Task>>(s => s.WithdrawAsync(Checking, 50m), 30));

        Assert.Equal(20, succeeded); // 1,000.00 / 50.00
        var balances = await BalancesCents();
        Assert.Equal(0, balances[Checking]);
        await AssertLedgerReconcilesWithBalances(balances);
    }

    // Runs all operations in parallel; insufficient funds is an expected outcome, anything else fails the test.
    private async Task<int> RunConcurrently(IEnumerable<Func<BankingService, Task>> operations)
    {
        var results = await Task.WhenAll(operations.Select(operation => Task.Run(async () =>
        {
            await using var context = _db.CreateContext();
            try
            {
                await operation(new BankingService(context));
                return true;
            }
            catch (InsufficientFundsException)
            {
                return false;
            }
        })));
        return results.Count(succeeded => succeeded);
    }

    private async Task<Dictionary<int, long>> BalancesCents()
    {
        await using var context = _db.CreateContext();
        return await context.Accounts.ToDictionaryAsync(a => a.Id, a => a.BalanceCents);
    }

    // Seed balance + every ledger movement must equal the stored balance: no write happened without its ledger row.
    private async Task AssertLedgerReconcilesWithBalances(Dictionary<int, long> balances)
    {
        await using var context = _db.CreateContext();
        var entries = await context.LedgerEntries.ToListAsync();
        var seed = new Dictionary<int, long> { [Checking] = 100_000, [Savings] = 500_000 };

        foreach (var (accountId, balance) in balances)
        {
            var movement = entries.Where(e => e.AccountId == accountId).Sum(e =>
                e.Type is LedgerEntryType.Deposit or LedgerEntryType.TransferIn ? e.AmountCents : -e.AmountCents);
            Assert.Equal(balance, seed[accountId] + movement);
        }
    }
}
