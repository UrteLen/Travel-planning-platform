using NSubstitute;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class RecommendationServiceBranchTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SearchPlacesAsync_WhenTheTextIsNull_ReturnsEmptyWithoutCallingGoogle()
    {
        var client = Substitute.For<IGooglePlacesClient>();

        var result = await new RecommendationService(client).SearchPlacesAsync(null, null, true, Token);

        Assert.Empty(result);
        Assert.Empty(client.ReceivedCalls());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetPlaceLocationAsync_WhenThePlaceIdIsBlank_Throws(string placeId)
    {
        var service = new RecommendationService(Substitute.For<IGooglePlacesClient>());

        await Assert.ThrowsAsync<ArgumentException>(() => service.GetPlaceLocationAsync(placeId, null, Token));
    }
}