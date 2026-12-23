using SpaFlow.Domain;

namespace SpaFlow.Tests.Unit;

public class WeeklyScheduleTests
{
    private static WorkPeriod At(int day, string start, string end) =>
        new(day, TimeOnly.Parse(start), TimeOnly.Parse(end));

    [Fact]
    public void Split_shifts_with_breaks_inside_them_are_valid() =>
        Assert.Null(WeeklySchedule.FindProblem(
            [At(1, "09:00", "13:00"), At(1, "14:00", "18:00")], [At(1, "11:00", "11:15")]));

    [Fact]
    public void Back_to_back_shifts_are_valid() =>
        Assert.Null(WeeklySchedule.FindProblem([At(1, "09:00", "12:00"), At(1, "12:00", "15:00")], []));

    [Theory]
    [InlineData(7, "09:00", "10:00")]
    [InlineData(1, "10:00", "10:00")]
    [InlineData(1, "11:00", "10:00")]
    public void Impossible_periods_are_refused(int day, string start, string end) =>
        Assert.NotNull(WeeklySchedule.FindProblem([At(day, start, end)], []));

    [Fact]
    public void Overlapping_shifts_are_refused() =>
        Assert.NotNull(WeeklySchedule.FindProblem([At(1, "09:00", "13:00"), At(1, "12:00", "18:00")], []));

    [Theory]
    [InlineData(1, "08:30", "09:30")]
    [InlineData(2, "10:00", "10:15")]
    public void A_break_outside_working_hours_is_refused(int day, string start, string end) =>
        Assert.NotNull(WeeklySchedule.FindProblem([At(1, "09:00", "13:00")], [At(day, start, end)]));

    [Fact]
    public void Overlapping_breaks_are_refused() =>
        Assert.NotNull(WeeklySchedule.FindProblem(
            [At(1, "09:00", "17:00")], [At(1, "12:00", "13:00"), At(1, "12:30", "13:30")]));
}
