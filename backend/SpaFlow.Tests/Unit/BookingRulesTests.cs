using SpaFlow.Domain;

namespace SpaFlow.Tests.Unit;

public class BookingRulesTests
{
    private static readonly TimeZoneInfo Karachi = TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi");
    private static readonly TimeZoneInfo London = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");
    private static readonly DateOnly Monday = new(2027, 1, 11);

    private static DateTime Utc(int hour, int minute = 0) => new(2027, 1, 11, hour, minute, 0, DateTimeKind.Utc);
    private static TimeOnly T(int hour, int minute = 0) => new(hour, minute);

    private static IReadOnlyList<Slot> Slots(
        TherapistDay therapist, IReadOnlyList<Interval>? roomBusy = null, DateTime? now = null, int minutes = 60) =>
        Availability.FindSlots(Karachi, Monday, minutes, [therapist], [new RoomDay(9, roomBusy ?? [])], now ?? Utc(0));

    private static TherapistDay Day(IReadOnlyList<(TimeOnly, TimeOnly)>? breaks = null, IReadOnlyList<Interval>? busy = null) =>
        new(1, [(T(9), T(12))], breaks ?? [], busy ?? []);

    [Fact]
    public void Slots_step_through_the_shift_in_local_time()
    {
        var slots = Slots(Day());

        Assert.Equal(9, slots.Count); // 09:00 to 11:00 every 15 minutes
        Assert.Equal(Utc(4), slots[0].StartUtc); // 09:00 in Karachi
        Assert.Equal(Utc(6), slots[^1].StartUtc);
    }

    [Fact]
    public void Breaks_and_bookings_remove_overlapping_slots_but_allow_back_to_back()
    {
        var withBreak = Slots(Day(breaks: [(T(10), T(11))]));
        var booked = Slots(Day(busy: [new Interval(Utc(5), Utc(6))]));

        Assert.Equal([Utc(4), Utc(6)], withBreak.Select(s => s.StartUtc));
        Assert.Equal([Utc(4), Utc(6)], booked.Select(s => s.StartUtc));
    }

    [Fact]
    public void A_slot_needs_a_free_room_and_a_future_time()
    {
        Assert.Empty(Slots(Day(), roomBusy: [new Interval(Utc(0), Utc(23))]));
        Assert.Equal(Utc(5, 45), Slots(Day(), now: Utc(5, 30))[0].StartUtc);
    }

    [Fact]
    public void Times_skipped_by_daylight_saving_are_not_offered()
    {
        var springForward = new DateOnly(2027, 3, 28);
        var slots = Availability.FindSlots(London, springForward, 30,
            [new TherapistDay(1, [(T(0, 30), T(3))], [], [])], [new RoomDay(9, [])], DateTime.MinValue);

        Assert.DoesNotContain(slots, s => TimeZoneInfo.ConvertTimeFromUtc(s.StartUtc, London).Hour == 1);
    }

    [Fact]
    public void The_local_window_uses_the_spas_date_and_refuses_to_cross_midnight()
    {
        var window = LocalWindow.From(Karachi, Utc(20), 60)!;

        Assert.Equal((new DateOnly(2027, 1, 12), 2, T(1), T(2)), (window.Date, window.DayOfWeek, window.Start, window.End));
        Assert.Null(LocalWindow.From(Karachi, Utc(18, 30), 60)); // 23:30 to 00:30
    }

    [Theory]
    [InlineData("Pending", "Confirmed", true)]
    [InlineData("Confirmed", "CheckedIn", true)]
    [InlineData("CheckedIn", "InProgress", true)]
    [InlineData("InProgress", "Completed", true)]
    [InlineData("CheckedIn", "Cancelled", true)]
    [InlineData("Pending", "Completed", false)]
    [InlineData("Completed", "Cancelled", false)]
    [InlineData("Cancelled", "Confirmed", false)]
    [InlineData("InProgress", "NoShow", false)]
    public void Status_changes_follow_the_state_machine(string from, string to, bool allowed) =>
        Assert.Equal(allowed, AppointmentStatus.CanChange(from, to));
}
