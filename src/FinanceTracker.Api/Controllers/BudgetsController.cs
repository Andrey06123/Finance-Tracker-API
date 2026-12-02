using FinanceTracker.Application.Budgets;
using FinanceTracker.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Api.Controllers;

[ApiController]
[Route("api/budgets")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class BudgetsController(IBudgetService budgets) : ControllerBase
{
    /// <summary>Lists budgets, optionally of one year and/or month.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<BudgetDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BudgetDto>>> List([FromQuery] int? year, [FromQuery] int? month, CancellationToken cancellationToken) =>
        Ok(await budgets.ListAsync(year, month, cancellationToken));

    /// <summary>Spent amount vs. limit of every budget in the month, with an over-budget flag.</summary>
    [HttpGet("status")]
    [ProducesResponseType<BudgetStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BudgetStatusResponse>> Status([FromQuery] YearMonthQuery query, CancellationToken cancellationToken) =>
        await budgets.GetStatusAsync(query, cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<BudgetDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BudgetDto>> Get(Guid id, CancellationToken cancellationToken) =>
        await budgets.GetAsync(id, cancellationToken);

    /// <summary>Creates a monthly budget for an expense category (one per category and month).</summary>
    [HttpPost]
    [ProducesResponseType<BudgetDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BudgetDto>> Create(CreateBudgetRequest request, CancellationToken cancellationToken)
    {
        BudgetDto budget = await budgets.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = budget.Id }, budget);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<BudgetDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BudgetDto>> Update(Guid id, UpdateBudgetRequest request, CancellationToken cancellationToken) =>
        await budgets.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await budgets.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
