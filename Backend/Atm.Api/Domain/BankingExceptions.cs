namespace Atm.Api.Domain;

// Expected business-rule failures. Their messages are safe to show to the client;
// the exception handler maps each type to an HTTP status.
public abstract class BankingException(string message) : Exception(message);

public class InvalidAmountException(string message) : BankingException(message);

public class AccountNotFoundException(int accountId)
    : BankingException($"Account {accountId} was not found.");

public class InsufficientFundsException(int accountId)
    : BankingException($"Account {accountId} has insufficient funds for this operation.");

public class SameAccountTransferException()
    : BankingException("Cannot transfer to the same account.");
