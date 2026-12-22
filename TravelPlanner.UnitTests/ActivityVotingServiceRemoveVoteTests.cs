using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class ActivityVotingServiceRemoveVoteTests
{
    [Fact]
    public void RemoveVote_WhenTheParticipantIsNotInTheTrip_Throws()
    {
        var error = Assert.Throws<KeyNotFoundException>(() =>
            new ActivityVotingService().RemoveVote(new Trip(), Guid.NewGuid(), Guid.NewGuid()));

        Assert.Equal("Participant not found in this trip.", error.Message);
    }
}