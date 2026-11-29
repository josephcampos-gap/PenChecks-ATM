using Atm.Api.Dtos;
using Atm.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Atm.Api.Controllers;

[ApiController]
[Route("api/transfers")]
public class TransfersController(BankingService banking) : ControllerBase
{
    [HttpPost]
    public Task<TransferResultDto> Transfer(TransferRequest request) =>
        banking.TransferAsync(request.FromAccountId!.Value, request.ToAccountId!.Value, request.Amount!.Value);
}
