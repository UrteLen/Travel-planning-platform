using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TravelPlanner.Requests;
using TravelPlanner.Responses;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class AuthIntegrationTests
{
    private const string Password = "IntegrationTest123!";

    private readonly ApiFactory _factory;

    public AuthIntegrationTests(ApiFactory factory) => _factory = factory;

    private static string NewEmail() => $"auth-{Guid.NewGuid():N}@example.com";

    private static async Task<AuthResponse> RegisterAsync(HttpClient client, string email, CancellationToken ct)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/Auth/register", new RegisterRequest(email, "Auth Test User", Password), ct);
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(ct);
        Assert.NotNull(auth);
        return auth;
    }

    [Fact]
    public async Task Register_WithValidData_ReturnsTokenAndUser()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        var auth = await RegisterAsync(client, NewEmail(), ct);

        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.NotEqual(Guid.Empty, auth.UserId);
        Assert.Equal("Auth Test User", auth.DisplayName);
    }

    [Theory]
    [InlineData("", "Name", "Password123!")]
    [InlineData("user@example.com", " ", "Password123!")]
    [InlineData("user@example.com", "Name", "short")]
    public async Task Register_WithInvalidData_ReturnsBadRequest(string email, string name, string password)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/Auth/register", new RegisterRequest(email, name, password), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(
            "Email, name and a password of at least 8 characters are required",
            body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Register_WithTheSameEmailTwice_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();
        var email = NewEmail();
        await RegisterAsync(client, email, ct);

        using var second = await client.PostAsJsonAsync(
            "/api/Auth/register", new RegisterRequest(email.ToUpperInvariant(), "Someone", Password), ct);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var body = await second.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("Email is already registered", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Login_WithCorrectPassword_ReturnsToken()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();
        var email = NewEmail();
        var registered = await RegisterAsync(client, email, ct);

        using var response = await client.PostAsJsonAsync("/api/Auth/login", new LoginRequest(email, Password), ct);

        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(ct);
        Assert.NotNull(auth);
        Assert.Equal(registered.UserId, auth.UserId);
        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
    }

    [Fact]
    public async Task Login_IgnoresEmailCaseAndSurroundingSpaces()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();
        var email = NewEmail();
        await RegisterAsync(client, email, ct);

        using var response = await client.PostAsJsonAsync(
            "/api/Auth/login", new LoginRequest($"  {email.ToUpperInvariant()} ", Password), ct);

        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();
        var email = NewEmail();
        await RegisterAsync(client, email, ct);

        using var response = await client.PostAsJsonAsync(
            "/api/Auth/login", new LoginRequest(email, "WrongPassword1!"), ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("Invalid email or password", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Login_WithUnknownEmail_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/Auth/login", new LoginRequest(NewEmail(), Password), ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_AfterTooManyFailedAttempts_ReturnsTooManyRequests()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();
        var email = NewEmail();
        await RegisterAsync(client, email, ct);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var failed = await client.PostAsJsonAsync(
                "/api/Auth/login", new LoginRequest(email, "WrongPassword1!"), ct);
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        // Even the correct password is refused once the limit is reached.
        using var blocked = await client.PostAsJsonAsync("/api/Auth/login", new LoginRequest(email, Password), ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        var body = await blocked.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("Too many login attempts. Try again later.", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Me_WithToken_ReturnsTheCurrentUser()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();
        var auth = await RegisterAsync(client, NewEmail(), ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var me = await client.GetFromJsonAsync<JsonElement>("/api/Auth/me", ct);

        Assert.Equal(auth.UserId.ToString(), me.GetProperty("userId").GetString());
    }

    [Fact]
    public async Task Me_WithoutToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/Auth/me", ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}