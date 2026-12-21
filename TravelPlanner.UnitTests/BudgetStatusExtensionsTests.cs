using TravelPlanner.Enums;
using TravelPlanner.Extensions;
using TravelPlanner.Responses;

namespace TravelPlanner.UnitTests;

public class BudgetStatusExtensionsTests
{
    [Theory]
    [InlineData(50, BudgetStatus.Ok, "On track")]
    [InlineData(95, BudgetStatus.Warning, "Near limit")]
    [InlineData(100, BudgetStatus.Warning, "At limit")]
    [InlineData(100.01, BudgetStatus.Exceeded, "Over limit")]
    public void ToStatusLabel_MatchesWhatTheAppShows(double spent, BudgetStatus status, string expected)
    {
        var result = new CategoryBudgetResult(Category.Food, 100m, (decimal)spent, status);

        Assert.Equal(expected, result.ToStatusLabel());
    }
}