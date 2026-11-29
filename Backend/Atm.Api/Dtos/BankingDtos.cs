using System.ComponentModel.DataAnnotations;

namespace Atm.Api.Dtos;

// The API contract, kept separate from the EF entities. Amounts are decimal dollars.
// Nullable + [Required] makes a missing field a 400 instead of silently becoming 0.

public record AccountDto(int Id, string Name, decimal Balance);

public record LedgerEntryDto(
    long Id, string Type, decimal Amount, decimal BalanceAfter, Guid? TransferId, DateTime CreatedAt);

public record TransferResultDto(Guid TransferId, AccountDto From, AccountDto To);

public record AmountRequest([Required] decimal? Amount);

public record TransferRequest(
    [Required] int? FromAccountId, [Required] int? ToAccountId, [Required] decimal? Amount);
