using System.Data.Common;
using System.Globalization;
using Atm.Api.Domain;
using Atm.Api.Dtos;
using Atm.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Atm.Api.Tests;

public class BankingServiceTests : IDisposable
{
    private const int Checking = 1;
    private const int Savings = 2;

    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Deposit_IncreasesBalance_AndAppendsLedgerEntry()
    {
        var result = await Service().DepositAsync(Checking, 25.50m);

        Assert.Equal(1025.50m, result.Balance);
        Assert.Equal(102_550, await BalanceCents(Checking));
        var entry = Assert.Single(await Ledger());
        Assert.Equal((Checking, LedgerEntryType.Deposit, 2550L, 102_550L),
            (entry.AccountId, entry.Type, entry.AmountCents, entry.BalanceAfterCents));
    }

    [Fact]
    public async Task Deposit_AtCap_IsAccepted()
    {
        var result = await Service().DepositAsync(Checking, 10_000.00m);

        Assert.Equal(11_000.00m, result.Balance);
    }

    [Fact]
    public async Task Withdraw_ExactBalance_LeavesZero()
    {
        var result = await Service().WithdrawAsync(Checking, 1000.00m);

        Assert.Equal(0m, result.Balance);
        Assert.Equal(0, await BalanceCents(Checking));
        Assert.Equal(LedgerEntryType.Withdrawal, Assert.Single(await Ledger()).Type);
    }

    [Fact]
    public async Task Withdraw_MoreThanBalance_ThrowsInsufficientFunds_AndWritesNothing()
    {
        await Assert.ThrowsAsync<InsufficientFundsException>(() => Service().WithdrawAsync(Checking, 1000.01m));

        Assert.Equal(100_000, await BalanceCents(Checking));
        Assert.Empty(await Ledger());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.001")]
    [InlineData("10000.01")]
    [InlineData("79228162514264337593543950335")] // decimal.MaxValue: must be a 400, not an overflow 500
    public async Task InvalidAmounts_AreRejected_AndWriteNothing(string amount)
    {
        var value = decimal.Parse(amount, CultureInfo.InvariantCulture);

        await Assert.ThrowsAsync<InvalidAmountException>(() => Service().DepositAsync(Checking, value));

        Assert.Equal(100_000, await BalanceCents(Checking));
        Assert.Empty(await Ledger());
    }

    [Fact]
    public async Task Transfer_MovesMoney_AndWritesTwoLinkedEntries()
    {
        var result = await Service().TransferAsync(Checking, Savings, 100.00m);

        Assert.Equal((900.00m, 5100.00m), (result.From.Balance, result.To.Balance));
        Assert.Equal((90_000L, 510_000L), (await BalanceCents(Checking), await BalanceCents(Savings)));
        var entries = await Ledger();
        Assert.Equal(2, entries.Count);
        var transferOut = Assert.Single(entries, e => e.Type == LedgerEntryType.TransferOut);
        var transferIn = Assert.Single(entries, e => e.Type == LedgerEntryType.TransferIn);
        Assert.Equal((Checking, Savings), (transferOut.AccountId, transferIn.AccountId));
        Assert.NotNull(transferOut.TransferId);
        Assert.Equal(result.TransferId, transferOut.TransferId);
        Assert.Equal(transferOut.TransferId, transferIn.TransferId);
    }

    [Fact]
    public async Task Transfer_SameAccount_Throws()
    {
        await Assert.ThrowsAsync<SameAccountTransferException>(() => Service().TransferAsync(Checking, Checking, 10m));

        Assert.Empty(await Ledger());
    }

    [Fact]
    public async Task Transfer_MoreThanBalance_ThrowsInsufficientFunds_AndWritesNothing()
    {
        await Assert.ThrowsAsync<InsufficientFundsException>(() => Service().TransferAsync(Checking, Savings, 1000.01m));

        Assert.Equal((100_000L, 500_000L), (await BalanceCents(Checking), await BalanceCents(Savings)));
        Assert.Empty(await Ledger());
    }

    [Theory]
    [InlineData("deposit")]
    [InlineData("withdraw")]
    [InlineData("transfer-to-unknown")]
    [InlineData("transfer-from-unknown")]
    [InlineData("history")]
    public async Task UnknownAccount_Throws_AndWritesNothing(string operation)
    {
        const int unknown = 99;
        var service = Service();
        Func<Task> act = operation switch
        {
            "deposit" => () => service.DepositAsync(unknown, 1m),
            "withdraw" => () => service.WithdrawAsync(unknown, 1m),
            "transfer-to-unknown" => () => service.TransferAsync(Checking, unknown, 1m),
            "transfer-from-unknown" => () => service.TransferAsync(unknown, Checking, 1m),
            _ => () => service.GetHistoryAsync(unknown, 50),
        };

        await Assert.ThrowsAsync<AccountNotFoundException>(act);

        Assert.Equal(100_000, await BalanceCents(Checking));
        Assert.Empty(await Ledger());
    }

    [Fact]
    public async Task Transfer_WhenCommitFails_RollsBackBothSides()
    {
        await using var context = _db.CreateContext(new FailingCommitInterceptor());
        var service = new BankingService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.TransferAsync(Checking, Savings, 100m));

        Assert.Equal((100_000L, 500_000L), (await BalanceCents(Checking), await BalanceCents(Savings)));
        Assert.Empty(await Ledger());
    }

    [Fact]
    public async Task History_ReturnsNewestFirst_AndRespectsLimit()
    {
        var service = Service();
        await service.DepositAsync(Checking, 1m);
        await service.DepositAsync(Checking, 2m);
        await service.DepositAsync(Checking, 3m);
        await service.DepositAsync(Savings, 4m);

        var history = await Service().GetHistoryAsync(Checking, limit: 2);

        Assert.Equal([3m, 2m], history.Select(h => h.Amount));
        Assert.Equal([1006m, 1003m], history.Select(h => h.BalanceAfter));
        Assert.All(history, h => Assert.Equal("Deposit", h.Type));
    }

    [Fact]
    public async Task History_ReturnsTimestampsMarkedAsUtc()
    {
        await Service().DepositAsync(Checking, 1m);

        var entry = Assert.Single(await Service().GetHistoryAsync(Checking, limit: 1));

        // SQLite returns DateTime as Unspecified; without the UTC marker clients would read it as local time.
        Assert.Equal(DateTimeKind.Utc, entry.CreatedAt.Kind);
    }

    [Fact]
    public async Task GetAccounts_ReturnsBothAccountsInDollars()
    {
        var accounts = await Service().GetAccountsAsync();

        Assert.Equal(
            [new AccountDto(Checking, "Checking", 1000.00m), new AccountDto(Savings, "Savings", 5000.00m)],
            accounts);
    }

    // Each call gets a fresh context, like one HTTP request each, so nothing is served from a shared change tracker.
    private BankingService Service() => new(_db.CreateContext());

    private async Task<long> BalanceCents(int accountId)
    {
        await using var context = _db.CreateContext();
        return await context.Accounts.Where(a => a.Id == accountId).Select(a => a.BalanceCents).SingleAsync();
    }

    private async Task<List<LedgerEntry>> Ledger()
    {
        await using var context = _db.CreateContext();
        return await context.LedgerEntries.AsNoTracking().ToListAsync();
    }

    private sealed class FailingCommitInterceptor : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Simulated failure at commit.");
    }
}
