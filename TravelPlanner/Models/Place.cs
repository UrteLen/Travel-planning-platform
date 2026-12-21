using System.ComponentModel.DataAnnotations.Schema;

namespace TravelPlanner.Models;

public class Place
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? SourceActivityId { get; init; }
    public required string Name { get; set; }
    public GeoLocation Location { get; set; }
    [NotMapped]
    public WeeklyHours? WeeklyHours { get; set; }
    public TimeSpan VisitDuration { get; set; }
    public TimeSpan OpeningTime { get; set; }
    public TimeSpan ClosingTime { get; set; }

    public Place Clone() => new()
    {
        SourceActivityId = SourceActivityId,
        Name = Name,
        Location = Location,
        VisitDuration = VisitDuration,
        WeeklyHours = WeeklyHours,
        OpeningTime = OpeningTime,
        ClosingTime = ClosingTime
    };
}