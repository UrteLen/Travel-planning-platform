using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using TravelPlanner.Data;
using TravelPlanner.Exceptions;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class UserServiceTests
{
    private const string Password = "Password123!";
    private const string Address = "127.0.0.1";

    private readonly IPasswordHasher<User> _hasher = Substitute.For<IPasswordHasher<User>>();
    private readonly ILoginAttemptTracker _tracker = Substitute.For<ILoginAttemptTracker>();

    public UserServiceTests()
    {
        _hasher.HashPassword(Arg.Any<User>(), Arg.Any<string>()).Returns("hashed-password");
        _hasher.VerifyHashedPassword(Arg.Any<User>(), "hashed-password", Password)
            .Returns(PasswordVerificationResult.Success);
        _tracker.TryReserveAttempt(Arg.Any<string>()).Returns(true);
    }

    private UserService CreateService(TravelPlannerDbContext db) => new(db, _hasher, _tracker);

    [Fact]
    public async Task RegisterAsync_NormalizesEmailTrimsNameAndStoresTheHash()
    {
        using var db = TestDb.Create();

        var user = await CreateService(db).RegisterAsync("  User@Example.COM ", "  Test User  ", Password);

        Assert.Equal("user@example.com", user.Email);
        Assert.Equal("Test User", user.DisplayName);
        Assert.Equal("hashed-password", user.PasswordHash);
        _hasher.Received(1).HashPassword(user, Password);
        Assert.Equal(1, await db.Users.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RegisterAsync_WhenEmailExistsInDifferentCase_Throws()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        await service.RegisterAsync("user@example.com", "First", Password);

        await Assert.ThrowsAsync<EmailAlreadyRegisteredException>(
            () => service.RegisterAsync("USER@example.com", "Second", Password));

        Assert.Equal(1, await db.Users.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task LoginAsync_WithCorrectCredentials_ReturnsTheUserAndResetsTheAttempts()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        var registered = await service.RegisterAsync("user@example.com", "Test User", Password);

        var user = await service.LoginAsync("USER@example.com ", Password, Address);

        Assert.Equal(registered.Id, user.Id);
        _tracker.Received(1).TryReserveAttempt("user@example.com|127.0.0.1");
        _tracker.Received(1).Reset("user@example.com|127.0.0.1");
    }

    [Fact]
    public async Task LoginAsync_WithUnknownEmail_ThrowsInvalidCredentialsAndKeepsTheAttemptCounted()
    {
        using var db = TestDb.Create();

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => CreateService(db).LoginAsync("nobody@example.com", Password, Address));

        _tracker.DidNotReceive().Reset(Arg.Any<string>());
    }

    [Fact]
    public async Task LoginAsync_WithWrongPassword_ThrowsInvalidCredentialsAndKeepsTheAttemptCounted()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        await service.RegisterAsync("user@example.com", "Test User", Password);

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => service.LoginAsync("user@example.com", "wrong-password", Address));

        _tracker.DidNotReceive().Reset(Arg.Any<string>());
    }

    [Fact]
    public async Task LoginAsync_WhenTheTrackerRefuses_ThrowsTooManyAttemptsWithoutCheckingThePassword()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        await service.RegisterAsync("user@example.com", "Test User", Password);
        _tracker.TryReserveAttempt(Arg.Any<string>()).Returns(false);

        await Assert.ThrowsAsync<TooManyLoginAttemptsException>(
            () => service.LoginAsync("user@example.com", Password, Address));

        _hasher.DidNotReceiveWithAnyArgs().VerifyHashedPassword(default!, default!, default!);
    }

    [Fact]
    public async Task LoginAsync_CountsAttemptsPerEmailAndAddress()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        await service.RegisterAsync("user@example.com", "Test User", Password);

        await service.LoginAsync("user@example.com", Password, "10.0.0.2");

        _tracker.Received(1).TryReserveAttempt("user@example.com|10.0.0.2");
    }
}
