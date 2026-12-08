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
        _service = new SummaryService(_budgetService, _trips, _pdf);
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
}
