namespace ModularBlazor.Module.ERP.Tax.Core.ReturnCalculation;

/// <summary>The periods of a return: months or quarters of a calendar year, by the date of the document.</summary>
public static class Periods
{
    public const int MaxChain = 240;

    public static int Count(string frequency) => frequency == "quarterly" ? 4 : 12;

    /// <summary>The period (1 to 12, or 1 to 4) a date falls in.</summary>
    public static int Of(string frequency, DateOnly date) => frequency == "quarterly" ? (date.Month - 1) / 3 + 1 : date.Month;

    public static (DateOnly Start, DateOnly End) Range(string frequency, int year, int number)
    {
        if (year is < 2000 or > 2100) throw new DomainException("The year is a four digit year.");
        if (number < 1 || number > Count(frequency)) throw new DomainException($"The period is a number from 1 to {Count(frequency)}.");
        var months = frequency == "quarterly" ? 3 : 1;
        var start = new DateOnly(year, (number - 1) * months + 1, 1);
        return (start, start.AddMonths(months).AddDays(-1));
    }

    /// <summary>The due date: <paramref name="dueDay"/> of the month after the period (31 means its last day; a day the month does not have is its last day).</summary>
    public static DateOnly DueDate(DateOnly periodEnd, int dueDay)
    {
        var next = new DateOnly(periodEnd.Year, periodEnd.Month, 1).AddMonths(1);
        return new DateOnly(next.Year, next.Month, Math.Min(dueDay, DateTime.DaysInMonth(next.Year, next.Month)));
    }

    /// <summary>The period before (year, number), or null before the year 2000.</summary>
    public static (int Year, int Number)? Previous(string frequency, int year, int number) =>
        number > 1 ? (year, number - 1) : year > 2000 ? (year - 1, Count(frequency)) : null;
}
