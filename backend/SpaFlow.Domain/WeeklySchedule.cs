namespace SpaFlow.Domain;

/// <summary>A span on one weekday (0 = Sunday), in the spa's local time.</summary>
public sealed record WorkPeriod(int DayOfWeek, TimeOnly Start, TimeOnly End);

public static class WeeklySchedule
{
    /// <summary>The first thing wrong with a week of shifts and breaks, or null.</summary>
    public static string? FindProblem(IReadOnlyCollection<WorkPeriod> shifts, IReadOnlyCollection<WorkPeriod> breaks)
    {
        if (shifts.Concat(breaks).Any(p => p.DayOfWeek is < 0 or > 6 || p.End <= p.Start))
            return "Each period needs a valid day and must end after it starts.";
        if (HasOverlap(shifts)) return "Shifts on the same day cannot overlap.";
        if (HasOverlap(breaks)) return "Breaks on the same day cannot overlap.";
        if (breaks.Any(b => !shifts.Any(s => s.DayOfWeek == b.DayOfWeek && s.Start <= b.Start && b.End <= s.End)))
            return "Every break must fall inside a shift.";
        return null;
    }

    private static bool HasOverlap(IEnumerable<WorkPeriod> periods) =>
        periods.GroupBy(p => p.DayOfWeek).Any(day =>
        {
            var ordered = day.OrderBy(p => p.Start).ToList();
            return ordered.Zip(ordered.Skip(1)).Any(pair => pair.Second.Start < pair.First.End);
        });
}
