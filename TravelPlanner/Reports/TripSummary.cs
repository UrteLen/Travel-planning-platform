using TravelPlanner.Models;
using TravelPlanner.Responses;

namespace TravelPlanner.Reports;

public record TripSummary(
    decimal TotalPlannedBudget,
    decimal TotalActualSpend,
    decimal CostPerPerson,
    List<CategoryBudgetResult> CategoryBreakdown,
    List<PlannedVisit> Itinerary,
    DateTime GeneratedAt,
    string TripName = "",
    string Destination = "",
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    List<string>? Participants = null,
    List<SummaryScheduledItem>? Schedule = null,
    List<SummaryActivity>? Activities = null,
    List<SummaryExpense>? Expenses = null,
    List<SettlementResponse>? Settlements = null
);