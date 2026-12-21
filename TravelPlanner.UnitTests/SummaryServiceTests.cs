using NSubstitute;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Reports;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class SummaryServiceTests
{
    private readonly IBudgetService _budgetService = Substitute.For<IBudgetService>();
    private readonly ITripSummarySource _trips = Substitute.For<ITripSummarySource>();
    private readonly IPDFExportService _pdf = Substitute.For<IPDFExportService>();
    private readonly SummaryService _service;

    public SummaryServiceTests()
    {
        _service = new SummaryService(_budgetService, _trips, _pdf,
            new SettlementService(_budgetService, Substitute.For<ITripService>()));
    }

    [Fact]
    public void GenerateSummary_UsesTheNumbersFromTheBudgetService()
    {
        var budget = new Budget();
        var plan = new List<PlannedVisit>();
        var breakdown = new List<CategoryBudgetResult>
        {
            new(Category.Food, 100m, 30m, BudgetStatus.Ok),
            new(Category.Transport, 50m, 0m, BudgetStatus.Ok)
        };
        _budgetService.GetTotalPlannedBudget(budget).Returns(150m);
        _budgetService.GetTotalActualSpend(budget).Returns(30m);
        _budgetService.GetCostPerPerson(budget, 3).Returns(10m);
        _budgetService.CheckAllCategories(budget).Returns(breakdown);

        var summary = _service.GenerateSummary(budget, plan, 3);

        Assert.Equal(150m, summary.TotalPlannedBudget);
        Assert.Equal(30m, summary.TotalActualSpend);
        Assert.Equal(10m, summary.CostPerPerson);
        Assert.Same(breakdown, summary.CategoryBreakdown);
        Assert.Same(plan, summary.Itinerary);
    }

    [Fact]
    public void GenerateSummary_WithoutParticipantCount_AsksForTheCostOfOnePerson()
    {
        var budget = new Budget();

        _service.GenerateSummary(budget, new List<PlannedVisit>());

        _budgetService.Received(1).GetCostPerPerson(budget, 1);
    }

    [Fact]
    public void GenerateSummary_SetsGeneratedAtToNow()
    {
        var summary = _service.GenerateSummary(new Budget(), new List<PlannedVisit>());

        Assert.InRange(summary.GeneratedAt, DateTime.Now.AddMinutes(-1), DateTime.Now.AddMinutes(1));
    }

    [Fact]
    public async Task ExportSummaryAsync_WhenTripIsMissing_ReturnsNullAndDoesNotCreateAPdf()
    {
        _trips.FindTripForSummaryByIdAsync(Arg.Any<Guid>()).Returns((Trip?)null);

        var result = await _service.ExportSummaryAsync(Guid.NewGuid());

        Assert.Null(result);
        _pdf.DidNotReceiveWithAnyArgs().ExportToPdf(default!);
    }

    [Fact]
    public async Task ExportSummaryAsync_WhenTripExists_ReturnsThePdfBytes()
    {
        var trip = new Trip();
        trip.Participants.Add(new Participant { Name = "A" });
        trip.Participants.Add(new Participant { Name = "B" });
        var bytes = new byte[] { 1, 2, 3 };
        _trips.FindTripForSummaryByIdAsync(trip.Id).Returns(trip);
        _pdf.ExportToPdf(Arg.Any<TripSummary>()).Returns(bytes);

        var result = await _service.ExportSummaryAsync(trip.Id);

        Assert.Same(bytes, result);
        _budgetService.Received(1).GetCostPerPerson(trip.Budget, 2);
    }

    [Fact]
    public async Task ExportSummaryAsync_WhenTripHasNoParticipants_DividesByOne()
    {
        var trip = new Trip();
        _trips.FindTripForSummaryByIdAsync(trip.Id).Returns(trip);

        await _service.ExportSummaryAsync(trip.Id);

        _budgetService.Received(1).GetCostPerPerson(trip.Budget, 1);
    }

    [Fact]
    public async Task ExportSummaryAsync_PassesTheTripDetailsToThePdf()
    {
        var trip = new Trip
        {
            Name = "Rome trip",
            Destination = "Rome",
            StartDate = new DateTime(2026, 12, 1),
            EndDate = new DateTime(2026, 12, 4),
            Participants = { new Participant { Name = "Alice" }, new Participant { Name = "Bob" } }
        };
        _trips.FindTripForSummaryByIdAsync(trip.Id).Returns(trip);
        _pdf.ExportToPdf(Arg.Any<TripSummary>()).Returns(new byte[] { 1 });

        await _service.ExportSummaryAsync(trip.Id);

        _pdf.Received(1).ExportToPdf(Arg.Is<TripSummary>(summary =>
            summary.TripName == "Rome trip"
            && summary.Destination == "Rome"
            && summary.Participants!.SequenceEqual(new[] { "Alice", "Bob" })));
    }

    [Fact]
    public async Task ExportSummaryAsync_PassesTheScheduleActivitiesExpensesAndBalancesToThePdf()
    {
        var tripDay = new DateTime(2026, 12, 2);
        var Alice = new Participant { Name = "Alice" };
        var Bob = new Participant { Name = "Bob" };
        var activity = new TripActivity("Museum", Category.Activities, new GeoLocation(41.9, 12.5),
            TimeSpan.FromHours(2), 15m);
        var trip = new Trip
        {
            Participants = { Alice, Bob },
            Activities = { activity },
            Plan = { new PlannedVisit(new Place { Name = "Unconfirmed" }, tripDay, tripDay.AddHours(1)) },
            ScheduledActivities =
            {
                new ScheduledActivity(activity, new DateTime(2026, 12, 2, 10, 0, 0))
                {
                    TravelMode = ScheduleTravelMode.Walk
                }
            },
            Budget = new Budget
            {
                Expenses = { new ExpenseEntry(100m, Category.Food, new DateTime(2026, 12, 1), Alice) }
            }
        };
        _trips.FindTripForSummaryByIdAsync(trip.Id).Returns(trip);
        _budgetService.GetTotalActualSpend(Arg.Any<Budget>()).Returns(100m);
        _pdf.ExportToPdf(Arg.Any<TripSummary>()).Returns(new byte[] { 1 });

        await _service.ExportSummaryAsync(trip.Id);

        _pdf.Received(1).ExportToPdf(Arg.Is<TripSummary>(summary =>
            summary.Expenses!.Single().PaidBy == "Alice"
            && summary.Itinerary.Count == 0
            && summary.Schedule!.Single().Name == "Museum"
            && summary.Schedule!.Single().TravelMode == "Walking"
            && summary.Activities!.Single().Name == "Museum"
            && summary.Settlements!.Single().From == "Bob"
            && summary.Settlements!.Single().To == "Alice"
            && summary.Settlements!.Single().Amount == 50m));
    }
}
