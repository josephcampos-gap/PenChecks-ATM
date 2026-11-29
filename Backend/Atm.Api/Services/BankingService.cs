using Atm.Api.Data;
using Atm.Api.Domain;
using Atm.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Atm.Api.Services;

// All money rules live here. Every write follows the same shape:
// begin transaction -> read accounts -> validate -> update balances -> append ledger rows -> commit.
public class BankingService(AppDbContext db)
{
    public const int DefaultHistoryLimit = 50;
    public const int MaxHistoryLimit = 200;

    public async Task<IReadOnlyList<AccountDto>> GetAccountsAsync()
    {
        var accounts = await db.Accounts.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
        return accounts.Select(ToDto).ToList();
    }

    public Task<AccountDto> DepositAsync(int accountId, decimal amount) =>
        ApplyToSingleAccountAsync(accountId, amount, LedgerEntryType.Deposit);

    public Task<AccountDto> WithdrawAsync(int accountId, decimal amount) =>
        ApplyToSingleAccountAsync(accountId, amount, LedgerEntryType.Withdrawal);

    public async Task<TransferResultDto> TransferAsync(int fromAccountId, int toAccountId, decimal amount)
    {
        if (fromAccountId == toAccountId)
            throw new SameAccountTransferException();
        var cents = Money.ToCents(amount);

        // BeginTransaction on SQLite is BEGIN IMMEDIATE: it takes the database write lock now, so no
        // other operation can change these balances between our read and our write (see SqliteLockingTests).
        await using var transaction = await db.Database.BeginTransactionAsync();

        var accounts = await db.Accounts.Where(a => a.Id == fromAccountId || a.Id == toAccountId).ToListAsync();
        var from = accounts.SingleOrDefault(a => a.Id == fromAccountId) ?? throw new AccountNotFoundException(fromAccountId);
        var to = accounts.SingleOrDefault(a => a.Id == toAccountId) ?? throw new AccountNotFoundException(toAccountId);
        if (from.BalanceCents < cents)
            throw new InsufficientFundsException(fromAccountId);

        from.BalanceCents -= cents;
        to.BalanceCents += cents;
        var transferId = Guid.NewGuid();
        AppendLedgerEntry(from, LedgerEntryType.TransferOut, cents, transferId);
        AppendLedgerEntry(to, LedgerEntryType.TransferIn, cents, transferId);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new TransferResultDto(transferId, ToDto(from), ToDto(to));
    }

    public async Task<IReadOnlyList<LedgerEntryDto>> GetHistoryAsync(int accountId, int limit)
    {
        if (!await db.Accounts.AnyAsync(a => a.Id == accountId))
            throw new AccountNotFoundException(accountId);

        // Ordered by Id, not CreatedAt: Id is strictly increasing even when timestamps tie.
        var entries = await db.LedgerEntries.AsNoTracking()
            .Where(e => e.AccountId == accountId)
            .OrderByDescending(e => e.Id)
            .Take(Math.Clamp(limit, 1, MaxHistoryLimit))
            .ToListAsync();
        return entries.Select(ToDto).ToList();
    }

    private async Task<AccountDto> ApplyToSingleAccountAsync(int accountId, decimal amount, LedgerEntryType type)
    {
        var cents = Money.ToCents(amount);

        // IMMEDIATE transaction: write lock taken before reading the balance (see TransferAsync).
        await using var transaction = await db.Database.BeginTransactionAsync();

        var account = await db.Accounts.SingleOrDefaultAsync(a => a.Id == accountId)
            ?? throw new AccountNotFoundException(accountId);
        var change = type == LedgerEntryType.Deposit ? cents : -cents;
        if (account.BalanceCents + change < 0)
            throw new InsufficientFundsException(accountId);

        account.BalanceCents += change;
        AppendLedgerEntry(account, type, cents, transferId: null);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return ToDto(account);
    }

    private void AppendLedgerEntry(Account account, LedgerEntryType type, long amountCents, Guid? transferId) =>
        db.LedgerEntries.Add(new LedgerEntry
        {
            AccountId = account.Id,
            Type = type,
            AmountCents = amountCents,
            BalanceAfterCents = account.BalanceCents,
            TransferId = transferId,
            CreatedAt = DateTime.UtcNow,
        });

    private static AccountDto ToDto(Account account) =>
        new(account.Id, account.Name, Money.FromCents(account.BalanceCents));

    private static LedgerEntryDto ToDto(LedgerEntry entry) =>
        new(entry.Id, entry.Type.ToString(), Money.FromCents(entry.AmountCents),
            Money.FromCents(entry.BalanceAfterCents), entry.TransferId,
            // Stored as UTC, but SQLite returns Kind=Unspecified; mark it so JSON carries the "Z".
            DateTime.SpecifyKind(entry.CreatedAt, DateTimeKind.Utc));
}
