using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class BudgetServiceMetricsTests
{
    private readonly ITripService _trips = Substitute.For<ITripService>();
    private readonly ITripVersionService _versions = Substitute.For<ITripVersionService>();
    private readonly TravelPlannerMetrics _metrics;
    private readonly BudgetService _service;
    private readonly List<(long Value, string? Category)> _measurements = new();
    private readonly MeterListener _listener = new();

    public BudgetServiceMetricsTests()
    {
        var meterFactory = new ServiceCollection().AddMetrics().BuildServiceProvider()
            .GetRequiredService<IMeterFactory>();
        _metrics = new TravelPlannerMetrics(meterFactory);
        _service = new BudgetService(_trips, _versions, _metrics);

        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == TravelPlannerMetrics.MeterName)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            string? category = null;
            foreach (var tag in tags)
            {
                if (tag.Key == "category")
                {
                    category = tag.Value?.ToString();
                }
            }

            _measurements.Add((value, category));
        });
        _listener.Start();
    }

    [Fact]
    public async Task AddExpenseAsync_WhenSaved_CountsOneExpenseForItsCategory()
    {
        var participant = new Participant { Name = "Urte" };
        var trip = new Trip();
        trip.Participants.Add(participant);
        _trips.FindTripByCodeForUpdateAsync("ABC").Returns(trip);

        var error = await _service.AddExpenseAsync("ABC", 25m, "Food", participant.Id);

        Assert.Null(error);
        var measurement = Assert.Single(_measurements);
        Assert.Equal(1, measurement.Value);
        Assert.Equal("Food", measurement.Category);
    }

    [Fact]
    public async Task AddExpenseAsync_WhenRejected_CountsNothing()
    {
        _trips.FindTripByCodeForUpdateAsync("ABC").Returns(new Trip());

        var error = await _service.AddExpenseAsync("ABC", 25m, "Food", Guid.NewGuid());

        Assert.Equal("Participant not found", error);
        Assert.Empty(_measurements);
    }

    [Fact]
    public void ExpenseAdded_RecordsTheCategoryAsATag()
    {
        _metrics.ExpenseAdded(TravelPlanner.Enums.Category.Transport);

        var measurement = Assert.Single(_measurements);
        Assert.Equal("Transport", measurement.Category);
    }
}