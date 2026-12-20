using TravelPlanner.Models;

namespace TravelPlanner.Service;

public class VisitScheduler : IVisitScheduler
{
    public bool CanFitVisit(Place place)
    {
        // A recurring window has the most available time at its opening.
        var sunday = new DateTime(2023, 1, 1);
        if (place.WeeklyHours is { } hours)
        {
            return hours.Periods.Any(period => hours.CanVisit(
                sunday.AddDays(period.Day).AddMinutes(period.StartMinute), place.VisitDuration));
        }

        return TrySchedule(sunday + place.OpeningTime, place, out _, out _);
    }

    public bool TrySchedule(DateTime arrival, Place place, out DateTime start, out DateTime end)
    {
        if (place.WeeklyHours is { } hours)
        {
            return hours.TrySchedule(arrival, place.VisitDuration, out start, out end);
        }

        bool isOpen24_7 = place.OpeningTime == TimeSpan.Zero && place.ClosingTime == TimeSpan.Zero;

        if (isOpen24_7)
        {
            start = arrival;
            end = start + place.VisitDuration;
            return true;
        }

        var (openingDateTime, closingDateTime) = GetOpeningWindow(arrival, place.OpeningTime, place.ClosingTime);

        start = arrival < openingDateTime ? openingDateTime : arrival;
        end = start + place.VisitDuration;

        return start >= openingDateTime && end <= closingDateTime;
    }

    private (DateTime Opening, DateTime Closing) GetOpeningWindow(DateTime reference, TimeSpan opening, TimeSpan closing)
    {
        if (closing > opening)
        {
            return (reference.Date + opening, reference.Date + closing);
        }

        var todayOpening = reference.Date + opening;
        var todayClosing = reference.Date.AddDays(1) + closing;

        if (reference < todayClosing)
        {
            if (reference.TimeOfDay < closing)
            {
                return (reference.Date.AddDays(-1) + opening, reference.Date + closing);
            }
        }

        return (todayOpening, todayClosing);
    }
}
