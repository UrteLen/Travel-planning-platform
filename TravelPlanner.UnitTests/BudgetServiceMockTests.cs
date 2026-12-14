using NSubstitute;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class BudgetServiceMockTests
{
    private readonly ITripService _trips = Substitute.For<ITripService>();
    private readonly ITripVersionService _versions = Substitute.For<ITripVersionService>();
    private readonly BudgetService _service;

    public BudgetServiceMockTests()
    {
        _service = new BudgetService(_trips, _versions);
    }

    private static Trip CreateTrip(params Participant[] participants)
    {
        var trip = new Trip();
        trip.Participants.AddRange(participants);
        return trip;
    }

    [Fact]
    public async Task SetLimitsAsync_UnknownTrip_ReturnsNotFoundAndSavesNothing()
    {
        _trips.FindTripByCodeForUpdateAsync("NOPE").Returns((Trip?)null);

        var (found, error) = await _service.SetLimitsAsync("NOPE", new() { ["Food"] = 100m });

        Assert.False(found);
        Assert.Null(error);
        await _versions.DidNotReceiveWithAnyArgs()
            .SaveVersionAsync(default, default!, default!, default!, default!);
        await _trips.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task SetLimitsAsync_ValidLimits_UpdatesBudgetSavesVersionAndCommits()
    {
        var trip = CreateTrip();
        _trips.FindTripByCodeForUpdateAsync("ABC").Returns(trip);

        var (found, error) = await _service.SetLimitsAsync("ABC", new() { ["Food"] = 120m });

        Assert.True(found);
        Assert.Null(error);
        Assert.Equal(120m, trip.Budget.CategoryLimits[Category.Food]);
        await _versions.Received(1).SaveVersionAsync(
            trip.Id, trip.Budget, trip.Plan, trip.Activities, "limits updated");
        await _trips.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task SetLimitsAsync_NegativeLimit_ReturnsErrorAndDoesNotCommit()
    {
        _trips.FindTripByCodeForUpdateAsync("ABC").Returns(CreateTrip());

        var (found, error) = await _service.SetLimitsAsync("ABC", new() { ["Food"] = -5m });

        Assert.True(found);
        Assert.Contains("negative", error);
        await _trips.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task SetLimitsAsync_AlwaysRollsBackTheTransactionAtTheEnd()
    {
        _trips.FindTripByCodeForUpdateAsync("ABC").Returns(CreateTrip());

        await _service.SetLimitsAsync("ABC", new() { ["Food"] = -5m });

        await _trips.Received(1).RollbackTransactionAsync();
    }

    [Fact]
    public async Task AddExpenseAsync_InvalidAmount_FailsBeforeTouchingTheTrip()
    {
        var error = await _service.AddExpenseAsync("ABC", 0m, "Food", Guid.NewGuid());

        Assert.Equal("Amount must be greater than 0", error);
        await _trips.DidNotReceiveWithAnyArgs().FindTripByCodeForUpdateAsync(default!);
    }

    [Fact]
    public async Task AddExpenseAsync_UnknownParticipant_ReturnsErrorAndDoesNotCommit()
    {
        _trips.FindTripByCodeForUpdateAsync("ABC").Returns(CreateTrip());

        var error = await _service.AddExpenseAsync("ABC", 10m, "Food", Guid.NewGuid());

        Assert.Equal("Participant not found", error);
        await _trips.DidNotReceive().SaveChangesAsync();
        await _trips.Received(1).RollbackTransactionAsync();
    }

    [Fact]
    public async Task AddExpenseAsync_ValidExpense_IsStoredAndVersionedByParticipantName()
    {
        var urte = new Participant { Name = "Urte" };
        var trip = CreateTrip(urte);
        _trips.FindTripByCodeForUpdateAsync("ABC").Returns(trip);

        var error = await _service.AddExpenseAsync("ABC", 25m, "Food", urte.Id);

        Assert.Null(error);
        var expense = Assert.Single(trip.Budget.Expenses);
        Assert.Equal(25m, expense.Amount);
        await _versions.Received(1).SaveVersionAsync(
            trip.Id, trip.Budget, trip.Plan, trip.Activities, "Urte");
        await _trips.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task GetSummaryAsync_UnknownTrip_ReturnsNull()
    {
        _trips.FindTripForBudgetByCodeAsync("NOPE").Returns((Trip?)null);

        Assert.Null(await _service.GetSummaryAsync("NOPE"));
    }

    [Fact]
    public async Task GetSummaryAsync_ReportsTotalSpentFromTheTripBudget()
    {
        var urte = new Participant { Name = "Urte" };
        var trip = CreateTrip(urte);
        trip.Budget.Expenses.Add(new ExpenseEntry(40m, Category.Food, DateTime.UtcNow, urte));
        trip.Budget.Expenses.Add(new ExpenseEntry(20m, Category.Transport, DateTime.UtcNow, urte));
        _trips.FindTripForBudgetByCodeAsync("ABC").Returns(trip);

        var summary = await _service.GetSummaryAsync("ABC");

        Assert.NotNull(summary);
        Assert.Equal(60m, summary!.TotalSpent);
    }
}
