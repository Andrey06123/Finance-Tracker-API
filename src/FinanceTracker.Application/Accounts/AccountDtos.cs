using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;

namespace FinanceTracker.Application.Accounts;

public sealed record AccountDto(Guid Id, string Name, AccountType Type, string Currency, decimal Balance)
{
    public static AccountDto From(Account account) =>
        new(account.Id, account.Name, account.Type, account.Currency, account.Balance);
}

/// <param name="InitialBalance">Opening balance; afterwards the balance changes only through transactions.</param>
public sealed record CreateAccountRequest(string Name, AccountType Type, string Currency, decimal InitialBalance);

public sealed record UpdateAccountRequest(string Name, AccountType Type, string Currency);
