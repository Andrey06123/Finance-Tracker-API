using FinanceTracker.Application.Common;
using FinanceTracker.Application.Transactions;

namespace FinanceTracker.UnitTests.Validators;

public class QueryValidatorTests
{
    [Fact]
    public void Transaction_query_defaults_are_valid()
    {
        Assert.True(new TransactionQueryValidator().Validate(new TransactionQuery()).IsValid);
    }

    [Fact]
    public void Transaction_query_with_reversed_dates_is_invalid()
    {
        var query = new TransactionQuery { From = new DateOnly(2026, 2, 1), To = new DateOnly(2026, 1, 1) };

        Assert.Contains(new TransactionQueryValidator().Validate(query).Errors, e => e.PropertyName == "To");
    }

    [Fact]
    public void Transaction_query_with_unknown_enum_value_is_invalid()
    {
        var query = new TransactionQuery { SortBy = (TransactionSortBy)42 };

        Assert.False(new TransactionQueryValidator().Validate(query).IsValid);
    }

    [Fact]
    public void Date_range_longer_than_ten_years_is_invalid()
    {
        var query = new DateRangeQuery { From = new DateOnly(2000, 1, 1), To = new DateOnly(2020, 1, 1) };

        Assert.False(new DateRangeQueryValidator().Validate(query).IsValid);
    }

    [Fact]
    public void Year_month_query_exposes_first_and_last_day()
    {
        var query = new YearMonthQuery { Year = 2024, Month = 2 };

        Assert.Equal(new DateOnly(2024, 2, 1), query.FirstDay());
        Assert.Equal(new DateOnly(2024, 2, 29), query.LastDay());
    }
}
