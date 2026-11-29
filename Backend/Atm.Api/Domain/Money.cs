namespace Atm.Api.Domain;

// The API speaks decimal dollars; the database stores integer cents. All conversion happens here.
public static class Money
{
    public const long MaxTransactionCents = 1_000_000; // 10,000.00 per transaction

    public static long ToCents(decimal amount)
    {
        if (amount <= 0)
            throw new InvalidAmountException("Amount must be greater than zero.");

        // Cap first: multiplying a huge decimal by 100 would overflow before any other check.
        if (amount > FromCents(MaxTransactionCents))
            throw new InvalidAmountException($"Amount cannot exceed {FromCents(MaxTransactionCents):N2} per transaction.");

        var cents = amount * 100;
        if (cents != decimal.Truncate(cents))
            throw new InvalidAmountException("Amount cannot have more than 2 decimal places.");

        return (long)cents;
    }

    public static decimal FromCents(long cents) => cents / 100m;
}
