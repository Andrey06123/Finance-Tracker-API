using FinanceTracker.Application.Common;
using FinanceTracker.Application.Reports;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class ReportsController(IReportService reports) : ControllerBase
{
    /// <summary>Income, expenses and balance (income - expenses) of one month.</summary>
    [HttpGet("monthly-summary")]
    [ProducesResponseType<MonthlySummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MonthlySummaryDto>> MonthlySummary([FromQuery] YearMonthQuery query, CancellationToken cancellationToken) =>
        await reports.GetMonthlySummaryAsync(query, cancellationToken);

    /// <summary>Totals per category in a date range (defaults to the current month).</summary>
    [HttpGet("by-category")]
    [ProducesResponseType<CategoryReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CategoryReportDto>> ByCategory([FromQuery] DateRangeQuery query, CancellationToken cancellationToken) =>
        await reports.GetByCategoryAsync(query, cancellationToken);

    /// <summary>Income vs. expenses for each of the last 12 months (current month included).</summary>
    [HttpGet("yearly-trend")]
    [ProducesResponseType<YearlyTrendDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<YearlyTrendDto>> YearlyTrend(CancellationToken cancellationToken) =>
        await reports.GetYearlyTrendAsync(cancellationToken);
}
