using NSubstitute;
using TravelPlanner.Data;
using TravelPlanner.Enums;
using TravelPlanner.Exceptions;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class PlanServiceTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly DateTime Start = new(2026, 12, 1, 9, 0, 0);
    private static readonly GeoLocation Far = new(0, 0.1);
    private static readonly Guid TripId = Guid.NewGuid();
    private static readonly Guid MuseumId = Guid.NewGuid();

    private readonly TravelPlannerDbContext _db = TestDb.Create();
    private readonly ITripService _trips = Substitute.For<ITripService>();
    private readonly ITripVersionService _versions = Substitute.For<ITripVersionService>();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly List<Place> _seenPlaces = new();
    private readonly PlanService _service;
    private readonly GeneratePlanRequest _request = new(0, 0, Start, ScheduleTravelMode.Walk, "Urte");

    public PlanServiceTests()
    {
        var scheduler = Substitute.For<IVisitScheduler>();
        scheduler.CanFitVisit(Arg.Any<Place>()).Returns(call => { _seenPlaces.Add(call.Arg<Place>()); return true; });
        scheduler
            .TrySchedule(Arg.Any<DateTime>(), Arg.Any<Place>(), out Arg.Any<DateTime>(), out Arg.Any<DateTime>())
            .Returns(call =>
            {
                var arrival = call.ArgAt<DateTime>(0);
                var place = call.ArgAt<Place>(1);
                _seenPlaces.Add(place);
                call[2] = arrival;
                call[3] = arrival + place.VisitDuration;
                return true;
            });

        var estimator = Substitute.For<ITravelTimeEstimator>();
        estimator.EstimateAsync(Arg.Any<GeoLocation>(), Arg.Any<GeoLocation>(), Arg.Any<ScheduleTravelMode>(),
            Arg.Any<DateTime>(), Arg.Any<TimeZoneInfo?>(), Arg.Any<CancellationToken>())
            .Returns(TimeSpan.FromMinutes(15));

        _service = new PlanService(_trips, new DayPlanningService(scheduler, estimator), _versions, _db);
    }

    private static TripActivity NewActivity(string name) =>
        new(name, Category.Activities, Far, TimeSpan.FromHours(1));

    // Builds the same trip every time (same trip and activity ids), so a "snapshot"
    // and the "locked" copy only differ where a test changes something on purpose.
    private Trip BuildTrip(bool userIsMember = true, string museumName = "Museum")
    {
        var trip = new Trip
        {
            Id = TripId,
            StartDate = Start.Date,
            EndDate = Start.Date.AddDays(1),
            Name = "Rome",
            InviteCode = "ABC123",
            DestinationLatitude = 41.9,
            DestinationLongitude = 12.5
        };
        trip.Participants.Add(new Participant { Name = "Urte", UserId = userIsMember ? _userId : Guid.NewGuid() });
        trip.Activities.Add(
            new TripActivity(museumName, Category.Activities, Far, TimeSpan.FromHours(1)) { Id = MuseumId });
        return trip;
    }

    private void Returns(Trip? snapshot, Trip? locked)
    {
        _trips.FindTripSnapshotForRoutingAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(snapshot));
        _trips.FindTripByIdForUpdateAsync(Arg.Any<Guid>()).Returns(Task.FromResult(locked));
    }

    private void LockReturns(Trip? trip) =>
        _trips.FindTripByIdForUpdateAsync(Arg.Any<Guid>()).Returns(Task.FromResult(trip));

    private async Task AssertNothingSavedAsync()
    {
        await _versions.DidNotReceiveWithAnyArgs().SaveVersionAsync(default, default!, default!, default!, default!);
        await _trips.DidNotReceive().SaveChangesAsync();
    }

    // ---------- GeneratePlanAsync ----------

    [Fact]
    public async Task GeneratePlanAsync_WhenThereIsNoSnapshot_ReturnsNullWithoutLocking()
    {
        Returns(null, null);

        var plan = await _service.GeneratePlanAsync(TripId, _userId, _request, Token);

        Assert.Null(plan);
        await _trips.DidNotReceiveWithAnyArgs().FindTripByIdForUpdateAsync(default);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public async Task GeneratePlanAsync_OutsideTripDates_RejectsBeforeRouting(int day)
    {
        Returns(BuildTrip(), BuildTrip());
        var request = _request with { StartTime = Start.AddDays(day) };

        await Assert.ThrowsAsync<RouteOutsideTripDatesException>(
            () => _service.GeneratePlanAsync(TripId, _userId, request, Token));

        Assert.Empty(_seenPlaces);
        await AssertNothingSavedAsync();
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 22, 45)]
    public async Task GeneratePlanAsync_OnBoundaryDates_AllowsVisitEndingByMidnight(int day, int hour, int minute)
    {
        Returns(BuildTrip(), BuildTrip());
        var request = _request with { StartTime = Start.Date.AddDays(day).AddHours(hour).AddMinutes(minute) };

        var plan = await _service.GeneratePlanAsync(TripId, _userId, request, Token);

        Assert.Equal(request.StartTime.AddMinutes(75), Assert.Single(plan!).DepartureTime);
    }

    [Fact]
    public async Task GeneratePlanAsync_WhenTravelTimePushesVisitPastMidnight_RejectsWithoutSaving()
    {
        var trip = BuildTrip();
        Returns(trip, BuildTrip());
        var request = _request with { StartTime = trip.EndDate.AddHours(22).AddMinutes(46) };

        await Assert.ThrowsAsync<RouteOutsideTripDatesException>(
            () => _service.GeneratePlanAsync(TripId, _userId, request, Token));

        await _trips.DidNotReceiveWithAnyArgs().FindTripByIdForUpdateAsync(default);
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task GeneratePlanAsync_WhenTripDatesChangeDuringRouting_RejectsOutdatedPlan()
    {
        var locked = BuildTrip();
        locked.EndDate = locked.StartDate;
        Returns(BuildTrip(), locked);

        await Assert.ThrowsAsync<RouteInputsChangedException>(
            () => _service.GeneratePlanAsync(TripId, _userId, _request, Token));

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task GeneratePlanAsync_WhenTheTripDisappearsBeforeTheLock_ReturnsNull()
    {
        Returns(BuildTrip(), null);

        var plan = await _service.GeneratePlanAsync(TripId, _userId, _request, Token);

        Assert.Null(plan);
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task GeneratePlanAsync_WhenTheUserLeftWhileRouting_ReturnsNullAndReleasesTheLock()
    {
        var locked = BuildTrip();
        locked.Participants.Clear();
        Returns(BuildTrip(), locked);

        var plan = await _service.GeneratePlanAsync(TripId, _userId, _request, Token);

        Assert.Null(plan);
        await AssertNothingSavedAsync();
        await _trips.Received(1).RollbackTransactionAsync();
    }

    [Fact]
    public async Task GeneratePlanAsync_WhenAnActivityWasRenamed_ThrowsAndSavesNothing()
    {
        Returns(BuildTrip(), BuildTrip(museumName: "Renamed"));

        await Assert.ThrowsAsync<RouteInputsChangedException>(
            () => _service.GeneratePlanAsync(TripId, _userId, _request, Token));

        await AssertNothingSavedAsync();
        await _trips.Received(1).RollbackTransactionAsync();
    }

    [Fact]
    public async Task GeneratePlanAsync_WhenAnActivityWasAdded_Throws()
    {
        var locked = BuildTrip();
        locked.Activities.Add(NewActivity("Cafe"));
        Returns(BuildTrip(), locked);

        await Assert.ThrowsAsync<RouteInputsChangedException>(
            () => _service.GeneratePlanAsync(TripId, _userId, _request, Token));
    }

    [Fact]
    public async Task GeneratePlanAsync_WhenTheDestinationLatitudeChanged_Throws()
    {
        var locked = BuildTrip();
        locked.DestinationLatitude = 10;
        Returns(BuildTrip(), locked);

        await Assert.ThrowsAsync<RouteInputsChangedException>(
            () => _service.GeneratePlanAsync(TripId, _userId, _request, Token));
    }

    [Fact]
    public async Task GeneratePlanAsync_WhenTheDestinationLongitudeChanged_Throws()
    {
        var locked = BuildTrip();
        locked.DestinationLongitude = 99;
        Returns(BuildTrip(), locked);

        await Assert.ThrowsAsync<RouteInputsChangedException>(
            () => _service.GeneratePlanAsync(TripId, _userId, _request, Token));
    }

    [Fact]
    public async Task GeneratePlanAsync_WhenNothingChanged_SavesTheNewPlanAsAVersion()
    {
        var locked = BuildTrip();
        Returns(BuildTrip(), locked);

        var plan = await _service.GeneratePlanAsync(TripId, _userId, _request, Token);

        var visit = Assert.Single(plan!);
        Assert.Equal("Museum", visit.Place.Name);
        Assert.Same(locked.Plan, plan);
        await _versions.Received(1).SaveVersionAsync(locked.Id, locked.Budget, locked.Plan, locked.Activities, "Urte");
        await _trips.Received(1).SaveChangesAsync();
        await _trips.Received(1).RollbackTransactionAsync();
    }

    [Fact]
    public async Task GeneratePlanAsync_PassesActivityOpeningHoursToTheScheduler()
    {
        var snapshot = BuildTrip();
        var locked = BuildTrip();
        foreach (var activity in snapshot.Activities.Concat(locked.Activities))
        {
            activity.OpeningTime = TimeSpan.FromHours(9);
            activity.ClosingTime = TimeSpan.FromHours(18);
        }
        Returns(snapshot, locked);

        var plan = await _service.GeneratePlanAsync(TripId, _userId, _request, Token);

        Assert.NotNull(plan);
        Assert.Contains(_seenPlaces, p =>
            p.OpeningTime == TimeSpan.FromHours(9) && p.ClosingTime == TimeSpan.FromHours(18));
    }

    [Fact]
    public async Task GetPlanAsync_WhenTripDoesNotExist_ReturnsNull()
    {
        Assert.Null(await _service.GetPlanAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetPlanAsync_ReturnsVisitsOrderedByArrival()
    {
        var trip = BuildTrip();
        trip.Plan.Add(new PlannedVisit(new Place { Name = "Late" }, Start.AddHours(5), Start.AddHours(6)));
        trip.Plan.Add(new PlannedVisit(new Place { Name = "Early" }, Start, Start.AddHours(1)));
        _db.Trips.Add(trip);
        await _db.SaveChangesAsync(Token);

        var plan = await _service.GetPlanAsync(trip.Id);

        Assert.Equal(new[] { "Early", "Late" }, plan!.Select(visit => visit.Name));
    }

    [Fact]
    public async Task RestoreVersionAsync_WhenTripDoesNotExist_ReturnsNull()
    {
        LockReturns(null);

        var restored = await _service.RestoreVersionAsync(Guid.NewGuid(), 1, "Urte");

        Assert.Null(restored);
        await _versions.DidNotReceiveWithAnyArgs().RestoreAsync(default, default, default!);
    }

    [Fact]
    public async Task RestoreVersionAsync_WhenTheVersionIsMissing_ReleasesTheLockAndRethrows()
    {
        var trip = new Trip { InviteCode = "X" };
        LockReturns(trip);
        _versions.RestoreAsync(trip.Id, 3, "Urte")
            .Returns(Task.FromException<TripVersion>(new VersionNotFoundException(trip.Id, 3)));

        await Assert.ThrowsAsync<VersionNotFoundException>(() => _service.RestoreVersionAsync(trip.Id, 3, "Urte"));

        await _trips.DidNotReceive().SaveChangesAsync();
        await _trips.Received(1).RollbackTransactionAsync();
    }

    [Fact]
    public async Task RestoreVersionAsync_RestoresPlanBudgetAndActivities()
    {
        var member = new Participant { Name = "Urte", UserId = _userId };
        var trip = new Trip { InviteCode = "X" };
        trip.Participants.Add(member);
        trip.Plan.Add(new PlannedVisit(new Place { Name = "Current stop" }, Start, Start.AddHours(1)));
        trip.Budget.Expenses.Add(new ExpenseEntry(5m, Category.Transport, Start, member));
        var kept = NewActivity("Museum");
        var removed = NewActivity("Zoo");
        trip.Activities.AddRange(new[] { kept, removed });
        LockReturns(trip);

        var snapshotBudget = new Budget
        {
            CategoryLimits = new Dictionary<Category, decimal> { [Category.Food] = 100m }
        };
        snapshotBudget.Expenses.Add(new ExpenseEntry(25m, Category.Food, Start, member));
        snapshotBudget.Expenses.Add(new ExpenseEntry(9m, Category.Food, Start, new Participant { Name = "Ghost" }));
        var keptSnapshot = new TripActivity("Museum v2", Category.Food, Far, TimeSpan.FromHours(2)) { Id = kept.Id };
        var version = new TripVersion(
            2,
            Start,
            "Urte",
            snapshotBudget,
            new List<PlannedVisit> { new(new Place { Name = "Old stop" }, Start, Start.AddHours(1)) },
            new List<TripActivity> { keptSnapshot, NewActivity("Cafe") },
            1);
        _versions.RestoreAsync(trip.Id, 1, "Urte").Returns(version);

        var restored = await _service.RestoreVersionAsync(trip.Id, 1, "Urte");

        Assert.Same(version, restored);
        Assert.Equal("Old stop", Assert.Single(trip.Plan).Place.Name);
        Assert.Equal(100m, trip.Budget.CategoryLimits[Category.Food]);
        var expense = Assert.Single(trip.Budget.Expenses);
        Assert.Equal(25m, expense.Amount);
        Assert.Same(member, expense.Participant);
        Assert.Equal(new[] { "Cafe", "Museum v2" }, trip.Activities.Select(a => a.Name).Order());
        Assert.Equal(Category.Food, kept.Category);
        Assert.Equal(TimeSpan.FromHours(2), kept.Duration);
        await _trips.Received(1).SaveChangesAsync();
        await _trips.Received(1).RollbackTransactionAsync();
    }

    [Fact]
    public void ToResponseList_ReturnsVisitsInChronologicalOrder()
    {
        var plan = new List<PlannedVisit>
        {
            new(new Place { Name = "Second" }, Start.AddHours(2), Start.AddHours(3)),
            new(new Place { Name = "First" }, Start, Start.AddHours(1))
        };

        var response = PlanService.ToResponseList(plan);

        Assert.Equal(new[] { "First", "Second" }, response.Select(visit => visit.Name));
    }
}