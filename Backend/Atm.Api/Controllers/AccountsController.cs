using System.ComponentModel.DataAnnotations;
using Atm.Api.Dtos;
using Atm.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Atm.Api.Controllers;

// HTTP only: [ApiController] validates the request shape (400 on bad input); business rules live in BankingService.
[ApiController]
[Route("api/accounts")]
public class AccountsController(BankingService banking) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<AccountDto>> GetAccounts() => banking.GetAccountsAsync();

    [HttpGet("{id:int}/transactions")]
    public Task<IReadOnlyList<LedgerEntryDto>> GetHistory(
        int id, [FromQuery, Range(1, BankingService.MaxHistoryLimit)] int limit = BankingService.DefaultHistoryLimit) =>
        banking.GetHistoryAsync(id, limit);

    [HttpPost("{id:int}/deposit")]
    public Task<AccountDto> Deposit(int id, AmountRequest request) =>
        banking.DepositAsync(id, request.Amount!.Value);

    [HttpPost("{id:int}/withdraw")]
    public Task<AccountDto> Withdraw(int id, AmountRequest request) =>
        banking.WithdrawAsync(id, request.Amount!.Value);
}
