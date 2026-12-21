using TravelPlanner.Extensions;
using TravelPlanner.Models;
using TravelPlanner.Reports;
using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public class SummaryService
{
    private readonly IBudgetService _budgetService;
    private readonly ITripSummarySource _tripService;
    private readonly IPDFExportService _pdfExportService;
    private readonly SettlementService _settlementService;

    public SummaryService(
        IBudgetService budgetService,
        ITripSummarySource tripService,
        IPDFExportService pdfExportService,
        SettlementService settlementService)
    {
        _budgetService = budgetService;
        _tripService = tripService;
        _pdfExportService = pdfExportService;
        _settlementService = settlementService;
    }

    public async Task<byte[]?> ExportSummaryAsync(Guid tripId)
    {
        var trip = await _tripService.FindTripForSummaryByIdAsync(tripId);

        if (trip is null)
        {
            return null;
        }

        int participantCount = Math.Max(1, trip.Participants.Count);
        var summary = GenerateSummary(trip.Budget, trip.Plan, participantCount) with
        {
            TripName = trip.Name,
            Destination = trip.Destination,
            StartDate = trip.StartDate,
            EndDate = trip.EndDate,
            Participants = trip.Participants.Select(participant => participant.Name).ToList(),
            Schedule = ToScheduleItems(trip),
            Activities = ToActivityItems(trip),
            Expenses = ToExpenseItems(trip),
            Settlements = ToSettlements(trip)
        };

        return _pdfExportService.ExportToPdf(summary);
    }

    public TripSummary GenerateSummary(Budget budget, List<PlannedVisit> itinerary, int numberOfParticipants = 1)
    {
        decimal totalPlanned = _budgetService.GetTotalPlannedBudget(budget);
        decimal totalActual = _budgetService.GetTotalActualSpend(budget);
        decimal costPerPerson = _budgetService.GetCostPerPerson(budget, numberOfParticipants);
        List<CategoryBudgetResult> breakdown = _budgetService.CheckAllCategories(budget);

        return new TripSummary(totalPlanned, totalActual, costPerPerson, breakdown, itinerary, DateTime.Now);
    }

    private static List<SummaryScheduledItem> ToScheduleItems(Trip trip)
    {
        return trip.ScheduledActivities
            .OrderBy(entry => entry.StartTime)
            .Select(entry => new SummaryScheduledItem(
                entry.StartTime,
                entry.EndTime,
                entry.Activity.Name,
                entry.Activity.Category.ToString(),
                entry.TravelMode.ToLabel()))
            .ToList();
    }

    private static List<SummaryActivity> ToActivityItems(Trip trip)
    {
        return trip.Activities
            .OrderBy(activity => activity.Name)
            .Select(activity => new SummaryActivity(
                activity.Name,
                activity.Category.ToString(),
                activity.Duration,
                activity.EstimatedCost))
            .ToList();
    }

    private static List<SummaryExpense> ToExpenseItems(Trip trip)
    {
        return trip.Budget.Expenses
            .OrderBy(expense => expense.Date)
            .Select(expense => new SummaryExpense(
                expense.Date,
                expense.Category.ToString(),
                expense.Participant?.Name ?? "Unknown participant",
                expense.Amount))
            .ToList();
    }

    private List<SettlementResponse> ToSettlements(Trip trip)
    {
        var balances = _settlementService.CalculateBalances(trip.Budget, trip.Participants);

        return _settlementService.SimplifyDebts(balances)
            .Select(payment => new SettlementResponse(
                NameOf(trip, payment.FromParticipantId),
                NameOf(trip, payment.ToParticipantId),
                payment.Amount))
            .ToList();
    }

    private static string NameOf(Trip trip, Guid participantId)
    {
        return trip.Participants.FirstOrDefault(participant => participant.Id == participantId)?.Name
            ?? "Unknown participant";
    }
}