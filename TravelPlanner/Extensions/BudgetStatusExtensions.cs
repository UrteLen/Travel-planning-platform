using TravelPlanner.Enums;
using TravelPlanner.Responses;

namespace TravelPlanner.Extensions;

public static class BudgetStatusExtensions
{
    public static string ToStatusLabel(this CategoryBudgetResult result)
    {
        return result.Status switch
        {
            BudgetStatus.Exceeded => "Over limit",
            BudgetStatus.Warning when result.Limit > 0 && result.ActualSpent == result.Limit => "At limit",
            BudgetStatus.Warning => "Near limit",
            _ => "On track"
        };
    }
}