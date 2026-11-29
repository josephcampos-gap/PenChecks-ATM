namespace Atm.Api.Domain;

public class Account
{
    public int Id { get; set; }
    public required string Name { get; set; }

    // Integer cents: SQLite stores decimal as text, which breaks SUM, ORDER BY and CHECK.
    public long BalanceCents { get; set; }

    public DateTime CreatedAt { get; set; }
}
