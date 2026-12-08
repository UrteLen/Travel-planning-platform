using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TravelPlanner.Controllers;
using TravelPlanner.Exceptions;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class AuthControllerTests
{
    private readonly IUserService _userService = Substitute.For<IUserService>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        _controller = new AuthController(_userService, _tokenService)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    private static User CreateUser() => new()
    {
        Email = "user@example.com",
        DisplayName = "Test User"
    };

    [Theory]
    [InlineData("", "Name", "Password123!")]
    [InlineData("  ", "Name", "Password123!")]
    [InlineData("a@b.c", "", "Password123!")]
    [InlineData("a@b.c", "Name", "short")]
    [InlineData("a@b.c", "Name", null)]
    public async Task RegisterAsync_WithInvalidInput_ReturnsBadRequestAndDoesNotCallTheService(
        string email, string name, string? password)
    {
        var result = await _controller.RegisterAsync(new RegisterRequest(email, name, password!));

        Assert.IsType<BadRequestObjectResult>(result);
        await _userService.DidNotReceiveWithAnyArgs().RegisterAsync(default!, default!, default!);
    }

    [Fact]
    public async Task RegisterAsync_WithValidInput_ReturnsTokenAndUser()
    {
        var user = CreateUser();
        _userService.RegisterAsync("user@example.com", "Test User", "Password123!").Returns(user);
        _tokenService.CreateToken(user).Returns("test-token");

        var result = await _controller.RegisterAsync(
            new RegisterRequest("user@example.com", "Test User", "Password123!"));

        var auth = Assert.IsType<AuthResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal("test-token", auth.Token);
        Assert.Equal(user.Id, auth.UserId);
        Assert.Equal("Test User", auth.DisplayName);
    }

    [Fact]
    public async Task RegisterAsync_WhenEmailIsTaken_LetsTheExceptionBubbleUpToTheHandler()
    {
        _userService.RegisterAsync(default!, default!, default!).ThrowsAsyncForAnyArgs(
            new EmailAlreadyRegisteredException("user@example.com"));

        await Assert.ThrowsAsync<EmailAlreadyRegisteredException>(() =>
            _controller.RegisterAsync(new RegisterRequest("user@example.com", "Test User", "Password123!")));
    }

    [Fact]
    public async Task LoginAsync_PassesTheClientAddressToTheService()
    {
        var user = CreateUser();
        _controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.5");
        _userService.LoginAsync("user@example.com", "Password123!", "10.0.0.5").Returns(user);
        _tokenService.CreateToken(user).Returns("test-token");

        var result = await _controller.LoginAsync(new LoginRequest("user@example.com", "Password123!"));

        var auth = Assert.IsType<AuthResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal("test-token", auth.Token);
        await _userService.Received(1).LoginAsync("user@example.com", "Password123!", "10.0.0.5");
    }

    [Fact]
    public async Task LoginAsync_WithoutClientAddress_UsesUnknown()
    {
        _userService.LoginAsync(default!, default!, default!).ReturnsForAnyArgs(CreateUser());

        await _controller.LoginAsync(new LoginRequest("user@example.com", "Password123!"));

        await _userService.Received(1).LoginAsync("user@example.com", "Password123!", "unknown");
    }

    [Fact]
    public async Task LoginAsync_WhenCredentialsAreWrong_DoesNotCreateAToken()
    {
        _userService.LoginAsync(default!, default!, default!).ThrowsAsyncForAnyArgs(
            new InvalidCredentialsException());

        await Assert.ThrowsAsync<InvalidCredentialsException>(() =>
            _controller.LoginAsync(new LoginRequest("user@example.com", "wrong")));

        _tokenService.DidNotReceiveWithAnyArgs().CreateToken(default!);
    }

    [Fact]
    public void Me_ReturnsTheClaimsFromTheToken()
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim("sub", "user-id-1"),
            new Claim("email", "user@example.com"),
            new Claim("name", "Test User")
        }, "test");
        _controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(identity);

        var result = _controller.Me();

        var json = JsonSerializer.Serialize(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Contains("user-id-1", json);
        Assert.Contains("user@example.com", json);
        Assert.Contains("Test User", json);
    }
}
