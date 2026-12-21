using TravelPlanner.Enums;

namespace TravelPlanner.Models;

public class ScheduledActivity : IHasId
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? SourceVisitId { get; init; }
    public TripActivity Activity { get; set; }
    public ScheduleTravelMode TravelMode { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime => StartTime + Activity.Duration;

    public ScheduledActivity(TripActivity activity, DateTime startTime)
    {
        Activity = activity;
        StartTime = startTime;
    }
    private ScheduledActivity()
    {
        Activity = null!;
    }
}