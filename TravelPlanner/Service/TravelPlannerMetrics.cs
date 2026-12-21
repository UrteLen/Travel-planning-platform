using System.Diagnostics.Metrics;
using TravelPlanner.Enums;

namespace TravelPlanner.Service;

public sealed class TravelPlannerMetrics
{
    public const string MeterName = "TravelPlanner";

    private readonly Counter<long> _expensesAdded;

    public TravelPlannerMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);
        _expensesAdded = meter.CreateCounter<long>(
            "travelplanner.expenses.added",
            description: "Expenses added to trips");
    }

    public void ExpenseAdded(Category category) =>
        _expensesAdded.Add(1, new KeyValuePair<string, object?>("category", category.ToString()));
}