using Atm.Api.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Atm.Api.Errors;

// The single place where exceptions become HTTP responses (RFC 9457 ProblemDetails).
// Business-rule messages are shown to the client; anything unexpected becomes a generic 500
// with no message or stack trace, and the details go to the log instead.
public class BankingExceptionHandler(IProblemDetailsService problemDetails, ILogger<BankingExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            InvalidAmountException => (StatusCodes.Status400BadRequest, "Invalid amount"),
            SameAccountTransferException => (StatusCodes.Status400BadRequest, "Invalid transfer"),
            AccountNotFoundException => (StatusCodes.Status404NotFound, "Account not found"),
            // 422: the request is well-formed but breaks a business rule.
            InsufficientFundsException => (StatusCodes.Status422UnprocessableEntity, "Insufficient funds"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred."),
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = exception is BankingException ? exception.Message : null,
            },
        });
    }
}
