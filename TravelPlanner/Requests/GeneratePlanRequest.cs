using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using TravelPlanner.Enums;

namespace TravelPlanner.Requests;

public record GeneratePlanRequest(
    [Range(-90, 90)] double StartLatitude,
    [Range(-180, 180)] double StartLongitude,
    DateTime StartTime,
    [property: JsonRequired] [EnumDataType(typeof(ScheduleTravelMode))] ScheduleTravelMode TravelMode,
    string ChangedBy);
