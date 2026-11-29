using Atm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Atm.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>(account =>
        {
            // Last line of defense: even a bug in the service cannot store a negative balance.
            account.ToTable(t => t.HasCheckConstraint("CK_Accounts_BalanceCents_NonNegative", "BalanceCents >= 0"));
            account.Property(a => a.Name).HasMaxLength(50);

            // Fixed timestamp: a dynamic value would make EF see a model change on every build.
            var seededAt = new DateTime(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc);
            account.HasData(
                new Account { Id = 1, Name = "Checking", BalanceCents = 100_000, CreatedAt = seededAt },
                new Account { Id = 2, Name = "Savings", BalanceCents = 500_000, CreatedAt = seededAt });
        });

        modelBuilder.Entity<LedgerEntry>(entry =>
        {
            entry.Property(e => e.Type).HasConversion<string>().HasMaxLength(20);
            entry.HasOne<Account>().WithMany().HasForeignKey(e => e.AccountId).OnDelete(DeleteBehavior.Restrict);
            // Serves the history query: one account's entries, newest (highest Id) first.
            entry.HasIndex(e => new { e.AccountId, e.Id });
        });
    }
}
