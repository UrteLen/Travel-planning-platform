using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using TravelPlanner.Controllers;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class BudgetControllerNotFoundTests
{
    private readonly IBudgetService _budget = Substitute.For<IBudgetService>();
    private readonly ITripService _trips = Substitute.For<ITripService>();
    private readonly ITripSummarySource _summarySource = Substitute.For<ITripSummarySource>();
    private readonly BudgetController _controller;

    public BudgetControllerNotFoundTests()
    {
        var settlement = new SettlementService(_budget, _trips);
        var summary = new SummaryService(_budget, _summarySource, Substitute.For<IPDFExportService>(), settlement);
        _controller = new BudgetController(_budget, settlement, summary);
    }

    [Fact]
    public async Task SetLimitsAsync_WhenTheTripIsMissing_ReturnsNotFound()
    {
        _budget.SetLimitsAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, decimal>>())
            .Returns((false, (string?)null));

        var result = await _controller.SetLimitsAsync(
            new SetBudgetLimitsRequest { TripCode = "NOPE", CategoryLimits = new() { ["Food"] = 100m } });

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task GetSummaryAsync_WhenTheTripIsMissing_ReturnsNotFound()
    {
        _budget.GetSummaryAsync("NOPE").Returns((BudgetSummaryResponse?)null);

        var result = await _controller.GetSummaryAsync("NOPE");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task GetSettlementAsync_WhenTheTripIsMissing_ReturnsNotFound()
    {
        _trips.FindTripForBudgetByCodeAsync("NOPE").Returns((Trip?)null);

        var result = await _controller.GetSettlementAsync("NOPE");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task ExportSummaryAsync_WhenTheTripIsMissing_ReturnsNotFound()
    {
        var tripId = Guid.NewGuid();
        _summarySource.FindTripForSummaryByIdAsync(tripId).Returns((Trip?)null);

        var result = await _controller.ExportSummaryAsync(tripId);

        Assert.IsType<NotFoundObjectResult>(result);
    }
}