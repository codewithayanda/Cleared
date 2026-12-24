using Cleared.Domain.Tenancy;

namespace Cleared.Domain.Tests.Tenancy;

public class VatPeriodTests
{
    [Theory]
    [InlineData(VatCategory.B, "2026-12-10", "2026-11-01", "2026-12-31")]
    [InlineData(VatCategory.B, "2026-11-01", "2026-11-01", "2026-12-31")]
    [InlineData(VatCategory.B, "2026-01-15", "2026-01-01", "2026-02-28")]
    [InlineData(VatCategory.B, "2028-02-29", "2028-01-01", "2028-02-29")]
    [InlineData(VatCategory.A, "2026-12-10", "2026-12-01", "2027-01-31")]
    [InlineData(VatCategory.A, "2027-01-31", "2026-12-01", "2027-01-31")]
    [InlineData(VatCategory.A, "2026-02-01", "2026-02-01", "2026-03-31")]
    [InlineData(VatCategory.A, "2026-11-30", "2026-10-01", "2026-11-30")]
    public void Containing_FindsTheTwoMonthPeriodTheDateFallsIn(
        VatCategory category, string date, string start, string end)
    {
        var period = VatPeriod.Containing(DateOnly.Parse(date), category);

        Assert.Equal(DateOnly.Parse(start), period.Start);
        Assert.Equal(DateOnly.Parse(end), period.End);
    }

    [Theory]
    // 31 Jan 2027 is a Sunday, so the return is due on Friday the 29th.
    [InlineData("2026-11-01", "2026-12-31", "2027-01-29")]
    // 30 Apr 2027 is a Friday, a business day.
    [InlineData("2027-02-01", "2027-03-31", "2027-04-30")]
    // 31 Jul 2027 is a Saturday.
    [InlineData("2027-05-01", "2027-06-30", "2027-07-30")]
    public void EfilingDueDate_IsTheLastWeekdayOfTheFollowingMonth(string start, string end, string due)
    {
        var period = new VatPeriod(DateOnly.Parse(start), DateOnly.Parse(end));

        Assert.Equal(DateOnly.Parse(due), period.EfilingDueDate);
    }
}
