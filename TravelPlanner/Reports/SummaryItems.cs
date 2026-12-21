namespace TravelPlanner.Reports;

public record SummaryScheduledItem(
    DateTime Start,
    DateTime End,
    string Name,
    string Category,
    string TravelMode);

public record SummaryActivity(
    string Name,
    string Category,
    TimeSpan Duration,
    decimal EstimatedCost);

public record SummaryExpense(DateTime Date, string Category, string PaidBy, decimal Amount);