using TravelPlanner.Extensions;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Responses;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace TravelPlanner.Service;

public class BudgetService : IBudgetService
{
    private readonly ITripService _tripService;
    private readonly ITripVersionService _versionService;
    private readonly TravelPlannerMetrics? _metrics;
    private readonly ILogger<BudgetService> _logger;

    public BudgetService(
        ITripService tripService,
        ITripVersionService versionService,
        TravelPlannerMetrics? metrics = null,
        ILogger<BudgetService>? logger = null)
    {
        _tripService = tripService;
        _versionService = versionService;
        _metrics = metrics;
        _logger = logger ?? NullLogger<BudgetService>.Instance;
    }

    public async Task<(bool TripFound, string? ValidationError)> SetLimitsAsync(
        string tripCode,
        Dictionary<string, decimal> categoryLimits)
    {
        var trip = await _tripService.FindTripByCodeForUpdateAsync(tripCode);

        if (trip is null)
        {
            return (false, null);
        }

        try
        {
            var parsed = new Dictionary<Category, decimal>();
            foreach (var pair in categoryLimits)
            {
                if (!EnumParser<Category>.TryParseDefined(pair.Key, out var category))
                {
                    return (true, $"Unknown category: {pair.Key}");
                }

                if (pair.Value < 0)
                {
                    return (true, $"Limit for {pair.Key} cannot be negative");
                }

                parsed[category] = pair.Value;
            }

            foreach (var pair in parsed)
            {
                trip.Budget.CategoryLimits[pair.Key] = pair.Value;
            }

            await _versionService.SaveVersionAsync(trip.Id, trip.Budget, trip.Plan, trip.Activities, "limits updated");
            await _tripService.SaveChangesAsync();
            return (true, null);
        }
        finally
        {
            await _tripService.RollbackTransactionAsync();
        }
    }

    public async Task<string?> AddExpenseAsync(
        string tripCode,
        decimal amount,
        string category,
        Guid participantId)
    {
        if (amount <= 0)
        {
            return "Amount must be greater than 0";
        }

        if (!EnumParser<Category>.TryParseDefined(category, out var parsedCategory))
        {
            return "Invalid category";
        }

        var trip = await _tripService.FindTripByCodeForUpdateAsync(tripCode);

        if (trip is null)
        {
            return "Trip not found";
        }

        try
        {
            var participant = trip.Participants.FindById(participantId);
            if (participant is null)
            {
                _logger.LogWarning(
                    "Expense rejected: participant {ParticipantId} is not part of trip {TripId}",
                    participantId, trip.Id);
                return "Participant not found";
            }

            trip.Budget.Expenses.Add(new ExpenseEntry(amount, parsedCategory, DateTime.UtcNow, participant));
            await _versionService.SaveVersionAsync(trip.Id, trip.Budget, trip.Plan, trip.Activities, participant.Name);
            await _tripService.SaveChangesAsync();

            _metrics?.ExpenseAdded(parsedCategory);
            _logger.LogInformation(
                "Expense of {Amount} added to trip {TripId} in category {Category}",
                amount, trip.Id, parsedCategory);
            return null;
        }
        finally
        {
            await _tripService.RollbackTransactionAsync();
        }
    }

    public async Task<BudgetSummaryResponse?> GetSummaryAsync(string tripCode)
    {
        var trip = await _tripService.FindTripForBudgetByCodeAsync(tripCode);

        if (trip is null)
        {
            return null;
        }

        var results = CheckAllCategories(trip.Budget);
        var costPerPerson = GetCostPerPerson(trip.Budget, trip.Participants.Count);
        var totalSpent = GetTotalActualSpend(trip.Budget);

        return new BudgetSummaryResponse(results, costPerPerson, totalSpent);
    }

    public decimal GetTotalSpent(Budget budget, Category category)
    {
        return budget.Expenses
            .Where(e => e.Category == category)
            .Sum(e => e.Amount);
    }

    public CategoryBudgetResult CheckCategory(Budget budget, Category category)
    {
        decimal actual = GetTotalSpent(budget, category);
        decimal limit = budget.CategoryLimits.GetValueOrDefault(category, 0m);

        BudgetStatus status;
        if (actual > limit)
        {
            status = BudgetStatus.Exceeded;
        }
        else if (actual >= limit * 0.9m)
        {
            status = BudgetStatus.Warning;
        }
        else
        {
            status = BudgetStatus.Ok;
        }

        return new CategoryBudgetResult(category, limit, actual, status);
    }

    public List<CategoryBudgetResult> CheckAllCategories(Budget budget)
    {
        return budget.CategoryLimits.Keys
            .Select(category => CheckCategory(budget, category))
            .ToList();
    }

    public decimal GetTotalActualSpend(Budget budget)
    {
        return budget.Expenses
            .Sum(e => e.Amount);
    }

    public decimal GetTotalPlannedBudget(Budget budget)
    {
        return budget.CategoryLimits.Values.Sum();
    }

    public decimal GetCostPerPerson(Budget budget, int numberOfParticipants)
    {
        return GetTotalActualSpend(budget).ToShare(numberOfParticipants);
    }
}
