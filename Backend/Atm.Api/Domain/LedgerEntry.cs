namespace Atm.Api.Domain;

public enum LedgerEntryType
{
    Deposit,
    Withdrawal,
    TransferOut,
    TransferIn,
}

// Append-only: rows are only ever inserted, never updated or deleted.
public class LedgerEntry
{
    public long Id { get; set; }
    public int AccountId { get; set; }
    public LedgerEntryType Type { get; set; }
    public long AmountCents { get; set; }
    public long BalanceAfterCents { get; set; }

    // Shared by the TransferOut and TransferIn rows of one transfer; null otherwise.
    public Guid? TransferId { get; set; }

    public DateTime CreatedAt { get; set; }
}
