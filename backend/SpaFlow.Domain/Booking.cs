namespace SpaFlow.Domain;

public static class AppointmentStatus
{
    public const string Pending = "Pending";
    public const string Confirmed = "Confirmed";
    public const string CheckedIn = "CheckedIn";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string NoShow = "NoShow";

    private static readonly Dictionary<string, string[]> Next = new()
    {
        [Pending] = [Confirmed, Cancelled, NoShow],
        [Confirmed] = [CheckedIn, Cancelled, NoShow],
        [CheckedIn] = [InProgress, Cancelled],
        [InProgress] = [Completed],
    };

    public static bool CanChange(string from, string to) => Next.TryGetValue(from, out var allowed) && allowed.Contains(to);

    public static bool CanReschedule(string status) => status is Pending or Confirmed;
}

/// <summary>A booking expressed in the spa's local time.</summary>
public sealed record LocalWindow(DateOnly Date, int DayOfWeek, TimeOnly Start, TimeOnly End)
{
    /// <summary>Null when the appointment would cross local midnight.</summary>
    public static LocalWindow? From(TimeZoneInfo zone, DateTime startUtc, int minutes)
    {
        var start = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(startUtc, DateTimeKind.Utc), zone);
        var end = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(startUtc.AddMinutes(minutes), DateTimeKind.Utc), zone);
        if (start.Date != end.Date) return null;

        var date = DateOnly.FromDateTime(start);
        return new LocalWindow(date, (int)date.DayOfWeek, TimeOnly.FromDateTime(start), TimeOnly.FromDateTime(end));
    }
}

public sealed record Interval(DateTime StartUtc, DateTime EndUtc)
{
    // Touching ends do not overlap, so back-to-back bookings are allowed.
    public bool Overlaps(DateTime startUtc, DateTime endUtc) => StartUtc < endUtc && EndUtc > startUtc;
}

public sealed record TherapistDay(
    int TherapistId,
    IReadOnlyList<(TimeOnly Start, TimeOnly End)> Shifts,
    IReadOnlyList<(TimeOnly Start, TimeOnly End)> Breaks,
    IReadOnlyList<Interval> Busy);

public sealed record RoomDay(int RoomId, IReadOnlyList<Interval> Busy);

public sealed record Slot(int TherapistId, DateTime StartUtc, IReadOnlyList<int> RoomIds);

public static class Availability
{
    public const int StepMinutes = 15;

    public static IReadOnlyList<Slot> FindSlots(
        TimeZoneInfo zone, DateOnly date, int minutes, IReadOnlyList<TherapistDay> therapists,
        IReadOnlyList<RoomDay> rooms, DateTime nowUtc)
    {
        var slots = new List<Slot>();
        foreach (var therapist in therapists)
        foreach (var shift in therapist.Shifts)
        {
            for (var minute = shift.Start.ToTimeSpan(); minute + TimeSpan.FromMinutes(minutes) <= shift.End.ToTimeSpan();
                 minute += TimeSpan.FromMinutes(StepMinutes))
            {
                var local = date.ToDateTime(TimeOnly.FromTimeSpan(minute));
                if (zone.IsInvalidTime(local)) continue; // skipped by daylight saving

                var start = TimeZoneInfo.ConvertTimeToUtc(local, zone);
                var end = start.AddMinutes(minutes);
                var window = LocalWindow.From(zone, start, minutes);
                if (start <= nowUtc || window is null || window.End > shift.End
                    || therapist.Breaks.Any(b => b.Start < window.End && b.End > window.Start)
                    || therapist.Busy.Any(b => b.Overlaps(start, end)))
                    continue;

                var free = rooms.Where(r => !r.Busy.Any(b => b.Overlaps(start, end))).Select(r => r.RoomId).ToList();
                if (free.Count > 0) slots.Add(new Slot(therapist.TherapistId, start, free));
            }
        }

        return slots.OrderBy(s => s.StartUtc).ThenBy(s => s.TherapistId).ToList();
    }
}

public static class WorkingHours
{
    /// <summary>Inside one shift and clear of every break.</summary>
    public static bool Covers(IEnumerable<WorkPeriod> shifts, IEnumerable<WorkPeriod> breaks, LocalWindow window) =>
        shifts.Any(s => s.DayOfWeek == window.DayOfWeek && s.Start <= window.Start && s.End >= window.End)
        && !breaks.Any(b => b.DayOfWeek == window.DayOfWeek && b.Start < window.End && b.End > window.Start);
}

public static class SupportedDates
{
    public const int FirstYear = 2000;
    public const int LastYear = 2100;

    /// <summary>Keeps date arithmetic and the database well inside their limits.</summary>
    public static void Require(params DateOnly[] dates)
    {
        if (dates.Any(d => d.Year is < FirstYear or > LastYear))
            throw new AppException(ErrorKind.Rule, "date.out_of_range", $"Choose a date between {FirstYear} and {LastYear}.");
    }
}
