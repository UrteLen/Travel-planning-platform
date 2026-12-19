using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Service;
using Microsoft.EntityFrameworkCore;
using TravelPlanner.Data;
using TravelPlanner.Exceptions;

namespace TravelPlanner.UnitTests;

public class ChecklistServiceTests
{
    private static ChecklistItem CreateItem(
        string text,
        ChecklistCategory category = ChecklistCategory.Other,
        bool isDone = false)
    {
        var item = new ChecklistItem(Guid.NewGuid(), text, category);

        if (isDone)
        {
            item.MarkDone();
        }

        return item;
    }

    [Fact]
    public void CalculatePercent_WhenThereAreNoItems_ReturnsZero()
    {
        Assert.Equal(0, ChecklistService.CalculatePercent(0, 0));
    }

    [Theory]
    [InlineData(1, 3, 33)]
    [InlineData(2, 3, 67)]
    [InlineData(3, 3, 100)]
    [InlineData(1, 8, 13)]
    public void CalculatePercent_RoundsToNearestWholeNumber(int doneCount, int totalCount, int expectedPercent)
    {
        Assert.Equal(expectedPercent, ChecklistService.CalculatePercent(doneCount, totalCount));
    }

    [Fact]
    public void BuildResponse_WhenListIsEmpty_ReturnsZeroes()
    {
        var response = ChecklistService.BuildResponse(new List<ChecklistItem>());

        Assert.Empty(response.Groups);
        Assert.Equal(0, response.DoneCount);
        Assert.Equal(0, response.TotalCount);
        Assert.Equal(0, response.PercentDone);
    }

    [Fact]
    public void BuildResponse_CountsDoneItemsAndPercent()
    {
        var items = new[]
        {
            CreateItem("Passport", ChecklistCategory.Documents, isDone: true),
            CreateItem("Raincoat", ChecklistCategory.Clothes, isDone: true),
            CreateItem("Medicine", ChecklistCategory.Health)
        };

        var response = ChecklistService.BuildResponse(items);

        Assert.Equal(2, response.DoneCount);
        Assert.Equal(3, response.TotalCount);
        Assert.Equal(67, response.PercentDone);
    }

    [Fact]
    public void BuildResponse_GroupsByCategoryInEnumOrder()
    {
        var items = new[]
        {
            CreateItem("Sunscreen"),
            CreateItem("Passport", ChecklistCategory.Documents),
            CreateItem("Raincoat", ChecklistCategory.Clothes)
        };

        var response = ChecklistService.BuildResponse(items);

        var categories = response.Groups.Select(group => group.Category).ToList();
        Assert.Equal(
            new[] { ChecklistCategory.Documents, ChecklistCategory.Clothes, ChecklistCategory.Other },
            categories);
    }

    [Fact]
    public void BuildResponse_PutsUnfinishedItemsBeforeFinishedOnesInsideGroup()
    {
        var items = new[]
        {
            CreateItem("Insurance", ChecklistCategory.Documents, isDone: true),
            CreateItem("Passport", ChecklistCategory.Documents)
        };

        var response = ChecklistService.BuildResponse(items);

        var group = Assert.Single(response.Groups);
        Assert.Equal(new[] { "Passport", "Insurance" }, group.Items.Select(item => item.Text));
    }

    private static readonly DateTime NextWeek = DateTime.Today.AddDays(7);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<(Guid TripId, Guid UserId)> CreateTripAsync(TravelPlannerDbContext db, string organizer = "Urte")
    {
        var userId = Guid.NewGuid();
        var (trip, _) = await new TripService(db).CreateTripAsync(
            "Trip", "Rome", NextWeek, NextWeek.AddDays(1), organizer, userId);

        return (trip!.Id, userId);
    }

    [Fact]
    public async Task AddItemAsync_SavesTheTrimmedItemForTheParticipant()
    {
        using var db = TestDb.Create();
        var (tripId, userId) = await CreateTripAsync(db);
        var service = new ChecklistService(db);

        var response = await service.AddItemAsync(tripId, userId, "  Passport ", ChecklistCategory.Documents);

        Assert.Equal("Passport", response.Text);
        Assert.Equal(ChecklistCategory.Documents, response.Category);
        Assert.False(response.IsDone);
        Assert.Equal(1, await db.ChecklistItems.CountAsync(Token));
    }

    [Fact]
    public async Task AddItemAsync_WhenSameTextExistsInSameCategory_ThrowsDuplicateIgnoringCase()
    {
        using var db = TestDb.Create();
        var (tripId, userId) = await CreateTripAsync(db);
        var service = new ChecklistService(db);
        await service.AddItemAsync(tripId, userId, "Passport", ChecklistCategory.Documents);

        await Assert.ThrowsAsync<DuplicateChecklistItemException>(() =>
            service.AddItemAsync(tripId, userId, "passport", ChecklistCategory.Documents));
    }

    [Fact]
    public async Task AddItemAsync_WhenSameTextIsInAnotherCategory_IsAllowed()
    {
        using var db = TestDb.Create();
        var (tripId, userId) = await CreateTripAsync(db);
        var service = new ChecklistService(db);
        await service.AddItemAsync(tripId, userId, "Charger", ChecklistCategory.Other);

        await service.AddItemAsync(tripId, userId, "Charger", ChecklistCategory.Health);

        Assert.Equal(2, await db.ChecklistItems.CountAsync(Token));
    }

    [Fact]
    public async Task AddItemAsync_WhenUserIsNotAParticipant_ThrowsNotTripParticipant()
    {
        using var db = TestDb.Create();
        var (tripId, _) = await CreateTripAsync(db);
        var service = new ChecklistService(db);

        await Assert.ThrowsAsync<NotTripParticipantException>(() =>
            service.AddItemAsync(tripId, Guid.NewGuid(), "Passport"));
    }

    [Fact]
    public async Task GetAsync_ReturnsOnlyTheUsersOwnItemsGroupedByCategory()
    {
        using var db = TestDb.Create();
        var (tripId, userId) = await CreateTripAsync(db);
        var (otherTripId, otherUserId) = await CreateTripAsync(db, "Ugne");
        var service = new ChecklistService(db);
        await service.AddItemAsync(tripId, userId, "Passport", ChecklistCategory.Documents);
        await service.AddItemAsync(tripId, userId, "Jacket", ChecklistCategory.Clothes);
        await service.AddItemAsync(otherTripId, otherUserId, "Sunscreen", ChecklistCategory.Health);

        var result = await service.GetAsync(tripId, userId);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(
            new[] { ChecklistCategory.Documents, ChecklistCategory.Clothes },
            result.Groups.Select(group => group.Category));
    }

    [Fact]
    public async Task SetDoneAsync_MarksTheItemDoneAndNotDone()
    {
        using var db = TestDb.Create();
        var (tripId, userId) = await CreateTripAsync(db);
        var service = new ChecklistService(db);
        var item = await service.AddItemAsync(tripId, userId, "Passport");

        var done = await service.SetDoneAsync(tripId, userId, item.Id, true);
        var notDone = await service.SetDoneAsync(tripId, userId, item.Id, false);

        Assert.True(done.IsDone);
        Assert.False(notDone.IsDone);
    }

    [Fact]
    public async Task SetDoneAsync_WhenItemBelongsToSomeoneElse_ThrowsItemNotFound()
    {
        using var db = TestDb.Create();
        var (tripId, userId) = await CreateTripAsync(db);
        var (otherTripId, otherUserId) = await CreateTripAsync(db, "Ugne");
        var service = new ChecklistService(db);
        var item = await service.AddItemAsync(tripId, userId, "Passport");

        await Assert.ThrowsAsync<ChecklistItemNotFoundException>(() =>
            service.SetDoneAsync(otherTripId, otherUserId, item.Id, true));
    }

    [Fact]
    public async Task RemoveItemAsync_DeletesTheItem()
    {
        using var db = TestDb.Create();
        var (tripId, userId) = await CreateTripAsync(db);
        var service = new ChecklistService(db);
        var item = await service.AddItemAsync(tripId, userId, "Passport");

        await service.RemoveItemAsync(tripId, userId, item.Id);

        Assert.Equal(0, await db.ChecklistItems.CountAsync(Token));
    }

    [Fact]
    public async Task RemoveItemAsync_WhenItemDoesNotExist_ThrowsItemNotFound()
    {
        using var db = TestDb.Create();
        var (tripId, userId) = await CreateTripAsync(db);
        var service = new ChecklistService(db);

        await Assert.ThrowsAsync<ChecklistItemNotFoundException>(() =>
            service.RemoveItemAsync(tripId, userId, Guid.NewGuid()));
    }
}