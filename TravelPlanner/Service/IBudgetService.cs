using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public interface IBudgetService
{
    Task<(bool TripFound, string? ValidationError)> SetLimitsAsync(
        string tripCode,
        Dictionary<string, decimal> categoryLimits,
        string changedBy = "unknown");

    Task<string?> AddExpenseAsync(
        string tripCode,
        decimal amount,
        string category,
        Guid participantId);

    Task<BudgetSummaryResponse?> GetSummaryAsync(string tripCode);

    decimal GetTotalSpent(Budget budget, Category category);

    CategoryBudgetResult CheckCategory(Budget budget, Category category);

    List<CategoryBudgetResult> CheckAllCategories(Budget budget);

    decimal GetTotalActualSpend(Budget budget);

    decimal GetTotalPlannedBudget(Budget budget);

    decimal GetCostPerPerson(Budget budget, int numberOfParticipants);
}
