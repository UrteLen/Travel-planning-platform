using System.Text.Json.Serialization;
using TravelPlanner.Enums;

namespace TravelPlanner.Responses;

public record PlannedVisitResponse(
    string Name,
    DateTime ArrivalTime,
    DateTime DepartureTime,
    Guid Id,
    Guid? ActivityId,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] ScheduleTravelMode? TravelMode);
