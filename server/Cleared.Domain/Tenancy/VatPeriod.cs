namespace Cleared.Domain.Tenancy;

// A two-month SARS tax period, from the first day of its first month to the last day of its second.
public sealed record VatPeriod(DateOnly Start, DateOnly End)
{
    // Category A periods end in odd months (Dec-Jan, Feb-Mar, ...), category B in even months
    // (Jan-Feb, Mar-Apr, ...). A date in a month the category does not end in belongs to the
    // period that ends next month, which for A in December is January of the following year.
    public static VatPeriod Containing(DateOnly date, VatCategory category)
    {
        var endsInOddMonths = category == VatCategory.A;
        var monthIsOdd = date.Month % 2 == 1;
        var endMonth = new DateOnly(date.Year, date.Month, 1).AddMonths(monthIsOdd == endsInOddMonths ? 0 : 1);

        return new VatPeriod(endMonth.AddMonths(-1), endMonth.AddMonths(1).AddDays(-1));
    }

    // Returns filed on eFiling are due on the last business day of the month after the period.
    // Only weekends are skipped. Public holidays are not, so a due date can fall on one.
    public DateOnly EfilingDueDate
    {
        get
        {
            var dueDate = new DateOnly(End.Year, End.Month, 1).AddMonths(2).AddDays(-1);

            while (dueDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                dueDate = dueDate.AddDays(-1);
            }

            return dueDate;
        }
    }
}
