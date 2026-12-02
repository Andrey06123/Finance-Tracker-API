using FinanceTracker.Application.Common;
using FinanceTracker.Application.Transactions;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Api.Controllers;

[ApiController]
[Route("api/transactions")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class TransactionsController(ITransactionService transactions) : ControllerBase
{
    /// <summary>
    /// Lists transactions. Filters: <c>from</c>, <c>to</c> (yyyy-MM-dd, inclusive), <c>categoryId</c>, <c>accountId</c>,
    /// <c>type</c> (Income|Expense). Sorting: <c>sortBy</c> (Date|Amount), <c>sortDirection</c> (Desc|Asc).
    /// Pagination: <c>page</c> (from 1), <c>pageSize</c> (1-100, default 20).
    /// </summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<TransactionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<TransactionDto>>> List([FromQuery] TransactionQuery query, CancellationToken cancellationToken) =>
        await transactions.ListAsync(query, cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TransactionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransactionDto>> Get(Guid id, CancellationToken cancellationToken) =>
        await transactions.GetAsync(id, cancellationToken);

    /// <summary>Records a transaction and updates the account balance (in one database transaction).</summary>
    [HttpPost]
    [ProducesResponseType<TransactionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TransactionDto>> Create(CreateTransactionRequest request, CancellationToken cancellationToken)
    {
        TransactionDto transaction = await transactions.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = transaction.Id }, transaction);
    }

    /// <summary>Changes a transaction; the old effect on the balance is reverted and the new one applied.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<TransactionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransactionDto>> Update(Guid id, UpdateTransactionRequest request, CancellationToken cancellationToken) =>
        await transactions.UpdateAsync(id, request, cancellationToken);

    /// <summary>Deletes a transaction and reverts its effect on the account balance.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await transactions.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
