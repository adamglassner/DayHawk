namespace DayHawk.Models;

public enum RepeatFrequency { Daily, Weekly, Monthly, Yearly }

/// <summary>
/// How an event repeats: every N days / weeks (on chosen weekdays) / months (on the same date, or the same weekday such
/// as "the 2nd Tuesday" or "the last Friday") / years, forever, until a date, or a number of times.
/// </summary>
public sealed class RepeatRule
{
    public RepeatFrequency Frequency { get; set; } = RepeatFrequency.Weekly;

    /// <summary>Every 1, 2, 3… days / weeks / months / years.</summary>
    public int Interval { get; set; } = 1;

    /// <summary>Weekly: the weekdays it happens on. Empty means the start's weekday.</summary>
    public List<DayOfWeek> Days { get; set; } = [];

    /// <summary>Monthly: 0 = on the same date each month; 1-4 = that week's weekday ("2nd Tuesday"); -1 = the last one.</summary>
    public int MonthWeek { get; set; }

    /// <summary>The last day it can happen on (inclusive), or null.</summary>
    public DateTime? Until { get; set; }

    /// <summary>How many times it happens in total, or null.</summary>
    public int? Count { get; set; }

    public RepeatRule Clone() => new()
    {
        Frequency = Frequency, Interval = Interval, Days = [.. Days], MonthWeek = MonthWeek, Until = Until, Count = Count,
    };

    public static RepeatRule Simple(RepeatFrequency f, DateTime start) => new()
    {
        Frequency = f,
        Days = f == RepeatFrequency.Weekly ? new List<DayOfWeek> { start.DayOfWeek } : new List<DayOfWeek>(),
    };

    /// <summary>"2nd" / "last" week of the month that <paramref name="day"/> falls in, as used by <see cref="MonthWeek"/>.</summary>
    public static int WeekOfMonth(DateTime day) => (day.Day - 1) / 7 + 1;

    public static bool IsLastWeek(DateTime day) => day.Day + 7 > DateTime.DaysInMonth(day.Year, day.Month);

    /// <summary>
    /// Start times of every occurrence that begins before <paramref name="to"/> and could still be running at
    /// <paramref name="from"/> (an occurrence lasting <paramref name="length"/>), in order.
    /// </summary>
    public IEnumerable<DateTime> Starts(DateTime seriesStart, TimeSpan length, DateTime from, DateTime to)
    {
        int n = 0;
        var lastDay = Until?.Date;
        var earliest = from - length;
        foreach (var s in All(seriesStart, earliest))
        {
            if (s >= to) yield break;
            if (lastDay is DateTime u && s.Date > u) yield break;
            n++;
            if (Count is int c && n > c) yield break;
            if (s + length > from || (length == TimeSpan.Zero && s >= from)) yield return s;
        }
    }

    /// <summary>Every occurrence from the series start, endlessly. <paramref name="hint"/> lets daily and weekly rules
    /// skip ahead when there's no count to keep.</summary>
    private IEnumerable<DateTime> All(DateTime start, DateTime hint)
    {
        int every = Math.Max(1, Interval);
        var time = start.TimeOfDay;
        switch (Frequency)
        {
            case RepeatFrequency.Daily:
            {
                long k = 0;
                if (Count == null && hint > start) k = Math.Max(0, (long)((hint - start).TotalDays / every) - 1);
                for (; k < 200_000; k++) yield return start.AddDays(k * every);
                break;
            }
            case RepeatFrequency.Weekly:
            {
                var days = (Days.Count == 0 ? new List<DayOfWeek> { start.DayOfWeek } : Days).Distinct().OrderBy(d => (int)d).ToList();
                var week0 = start.Date.AddDays(-(int)start.DayOfWeek); // Sunday of the first week
                long w = 0;
                if (Count == null && hint > start) w = Math.Max(0, (long)((hint - week0).TotalDays / 7 / every) - 1);
                for (; w < 40_000; w++)
                {
                    var week = week0.AddDays(w * 7 * every);
                    foreach (var d in days)
                    {
                        var s = week.AddDays((int)d) + time;
                        if (s >= start) yield return s;
                    }
                }
                break;
            }
            case RepeatFrequency.Monthly:
            {
                var first = new DateTime(start.Year, start.Month, 1);
                for (int m = 0; m < 12_000; m += every)
                {
                    var month = first.AddMonths(m);
                    DateTime? day;
                    if (MonthWeek == 0)
                        day = start.Day <= DateTime.DaysInMonth(month.Year, month.Month) ? month.AddDays(start.Day - 1) : null;
                    else
                        day = NthWeekday(month, start.DayOfWeek, MonthWeek);
                    if (day is DateTime dd && dd + time >= start) yield return dd + time;
                }
                break;
            }
            case RepeatFrequency.Yearly:
            {
                for (int y = 0; y < 1_000; y += every)
                {
                    int year = start.Year + y;
                    if (year > 9998) yield break;
                    if (start.Month == 2 && start.Day == 29 && !DateTime.IsLeapYear(year)) continue;
                    yield return new DateTime(year, start.Month, start.Day) + time;
                }
                break;
            }
        }
    }

    /// <summary>The 1st-4th (or last, when <paramref name="week"/> is -1) <paramref name="weekday"/> of a month.</summary>
    public static DateTime NthWeekday(DateTime month, DayOfWeek weekday, int week)
    {
        if (week < 0)
        {
            var last = new DateTime(month.Year, month.Month, DateTime.DaysInMonth(month.Year, month.Month));
            return last.AddDays(-(((int)last.DayOfWeek - (int)weekday + 7) % 7));
        }
        var first = new DateTime(month.Year, month.Month, 1);
        var d = first.AddDays(((int)weekday - (int)first.DayOfWeek + 7) % 7);
        return d.AddDays(7 * (Math.Clamp(week, 1, 5) - 1));
    }

    private static readonly string[] Ordinals = ["", "1st", "2nd", "3rd", "4th", "5th"];

    /// <summary>"Every week on Tuesday and Thursday", "Every 2 months on the last Friday", "Every year on March 3, 5 times".</summary>
    public string Describe(DateTime start)
    {
        int every = Math.Max(1, Interval);
        string unit = Frequency switch { RepeatFrequency.Daily => "day", RepeatFrequency.Weekly => "week", RepeatFrequency.Monthly => "month", _ => "year" };
        string text = every == 1 ? (Frequency == RepeatFrequency.Daily ? "Every day" : $"Every {unit}") : $"Every {every} {unit}s";
        switch (Frequency)
        {
            case RepeatFrequency.Weekly:
                var days = (Days.Count == 0 ? new List<DayOfWeek> { start.DayOfWeek } : Days).Distinct().OrderBy(d => (int)d).ToList();
                if (days.Count == 7) text += " on every day";
                else if (days.Count == 5 && !days.Contains(DayOfWeek.Saturday) && !days.Contains(DayOfWeek.Sunday)) text += " on weekdays";
                else text += " on " + JoinAnd(days.Select(d => d.ToString()).ToList());
                break;
            case RepeatFrequency.Monthly:
                text += MonthWeek == 0 ? $" on the {start.Day}{Suffix(start.Day)}"
                    : MonthWeek < 0 ? $" on the last {start.DayOfWeek}" : $" on the {Ordinals[Math.Clamp(MonthWeek, 1, 5)]} {start.DayOfWeek}";
                break;
            case RepeatFrequency.Yearly:
                text += $" on {start:MMMM d}";
                break;
        }
        if (Until is DateTime u) text += $", until {u:MMM d, yyyy}";
        else if (Count is int c) text += c == 1 ? ", once" : $", {c} times";
        return text;
    }

    public static string JoinAnd(IReadOnlyList<string> items) => items.Count switch
    {
        0 => "",
        1 => items[0],
        2 => $"{items[0]} and {items[1]}",
        _ => string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1],
    };

    public static string Suffix(int day) => (day % 100) is 11 or 12 or 13 ? "th" : (day % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
}
