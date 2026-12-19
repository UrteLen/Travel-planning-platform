namespace TravelPlanner.Models;

public readonly record struct OpeningPeriod(int Day, int StartMinute, int EndMinute);

public sealed class WeeklyHours : IEquatable<WeeklyHours>
{
    internal const int DaysPerWeek = 7;
    internal const int MinutesPerDay = 24 * 60;

    public IReadOnlyList<OpeningPeriod> Periods { get; }

    public WeeklyHours(IReadOnlyList<OpeningPeriod> periods)
    {
        var sorted = periods.OrderBy(p => p.Day).ThenBy(p => p.StartMinute).ToArray();
        for (var i = 0; i < sorted.Length; i++)
        {
            var p = sorted[i];
            if (p.Day is < 0 or >= DaysPerWeek || p.StartMinute < 0 || p.EndMinute > MinutesPerDay || p.StartMinute >= p.EndMinute)
            {
                throw new ArgumentException("Invalid day or opening hours.");
            }

            if (i > 0 && sorted[i - 1].Day == p.Day && sorted[i - 1].EndMinute > p.StartMinute)
            {
                throw new ArgumentException("Opening hours cannot overlap.");
            }
        }

        Periods = Array.AsReadOnly(sorted);
    }

    public bool CanVisit(DateTime start, TimeSpan duration)
    {
        // Adjacent periods can form one continuous visit across midnight.
        var end = start + duration;
        var cursor = start;
        while (cursor < end)
        {
            var period = Periods.FirstOrDefault(p => p.Day == (int)cursor.DayOfWeek
                && TimeSpan.FromMinutes(p.StartMinute) <= cursor.TimeOfDay
                && cursor.TimeOfDay < TimeSpan.FromMinutes(p.EndMinute));
            if (period.EndMinute == 0) return false;

            cursor = cursor.Date.AddMinutes(period.EndMinute);
            if (cursor - start >= TimeSpan.FromDays(DaysPerWeek)) return true;
        }

        return true;
    }

    public bool TrySchedule(DateTime arrival, TimeSpan duration, out DateTime start, out DateTime end)
    {
        foreach (var period in Periods.Where(p => p.Day == (int)arrival.DayOfWeek))
        {
            var opening = arrival.Date.AddMinutes(period.StartMinute);
            start = arrival > opening ? arrival : opening;
            if (CanVisit(start, duration))
            {
                end = start + duration;
                return true;
            }
        }

        start = end = default;
        return false;
    }

    public bool Equals(WeeklyHours? other) => other is not null && Periods.SequenceEqual(other.Periods);
    public override bool Equals(object? obj) => obj is WeeklyHours other && Equals(other);
    public override int GetHashCode() => Periods.Aggregate(0, (hash, period) => HashCode.Combine(hash, period));
}
