using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using DayHawk.Models;

namespace DayHawk.Services;

/// <summary>
/// Reads and writes iCalendar (.ics) files: the format Google Calendar, Outlook and Apple Calendar import and export.
/// Handles one-off and repeating events (daily, weekly, monthly, yearly with INTERVAL, BYDAY, UNTIL, COUNT, EXDATE),
/// all-day events, time zones, and the first reminder (VALARM).
/// </summary>
public static class Ics
{
    // ===================================================================
    // Reading
    // ===================================================================

    public sealed record ReadResult(List<EventItem> Events, string? CalendarName, int Skipped);

    public static ReadResult Read(string text, string calendarKey)
    {
        var lines = Unfold(text);
        var events = new List<EventItem>();
        string? calName = null;
        int skipped = 0;
        Dictionary<string, (string Params, string Value)>? ev = null;
        List<string> exdates = [];
        bool inAlarm = false;
        string? trigger = null;

        foreach (var raw in lines)
        {
            var (name, prms, value) = Split(raw);
            if (name == "BEGIN" && value == "VEVENT") { ev = []; exdates = []; trigger = null; continue; }
            if (name == "BEGIN" && value == "VALARM") { inAlarm = true; continue; }
            if (name == "END" && value == "VALARM") { inAlarm = false; continue; }
            if (name == "X-WR-CALNAME" && ev == null) { calName = Unescape(value); continue; }
            if (ev == null) continue;
            if (inAlarm) { if (name == "TRIGGER" && trigger == null) trigger = value; continue; }
            if (name == "END" && value == "VEVENT")
            {
                try
                {
                    var item = ToItem(ev, exdates, trigger, calendarKey);
                    if (item != null) events.Add(item); else skipped++;
                }
                catch { skipped++; }
                ev = null;
                continue;
            }
            if (name == "EXDATE") { exdates.Add(prms + ":" + value); continue; }
            ev.TryAdd(name, (prms, value));
        }
        return new ReadResult(events, calName, skipped);
    }

    private static EventItem? ToItem(Dictionary<string, (string Params, string Value)> ev, List<string> exdates, string? trigger, string calendarKey)
    {
        if (!ev.TryGetValue("DTSTART", out var ds)) return null;
        if (ev.TryGetValue("STATUS", out var status) && status.Value.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase)) return null;
        var (start, allDay) = ParseDate(ds.Params, ds.Value);
        DateTime end;
        if (ev.TryGetValue("DTEND", out var de)) end = ParseDate(de.Params, de.Value).Value;
        else if (ev.TryGetValue("DURATION", out var du)) end = start + ParseDuration(du.Value);
        else end = allDay ? start.AddDays(1) : start;
        if (allDay) end = end.Date.AddDays(-1); // .ics all-day ends are exclusive; DayHawk's are inclusive
        if (allDay && end < start) end = start;
        if (!allDay && end < start) end = start;

        var item = new EventItem
        {
            Title = ev.TryGetValue("SUMMARY", out var sum) ? Unescape(sum.Value) : "(No title)",
            CalendarKey = calendarKey,
            Start = allDay ? start.Date : start,
            End = allDay ? end.Date : end,
            AllDay = allDay,
            Location = ev.TryGetValue("LOCATION", out var loc) && loc.Value.Length > 0 ? Unescape(loc.Value) : null,
            Notes = ev.TryGetValue("DESCRIPTION", out var desc) && desc.Value.Length > 0 ? Unescape(desc.Value) : null,
            Uid = ev.TryGetValue("UID", out var uid) ? uid.Value : null,
        };
        if (ev.TryGetValue("RRULE", out var rr)) item.Repeat = ParseRule(rr.Value, item.Start);
        foreach (var x in exdates)
        {
            int colon = x.IndexOf(':');
            string p = x[..colon];
            foreach (var v in x[(colon + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries))
                try { item.Skipped.Add(ParseDate(p, v).Value.Date); } catch { }
        }
        // .ics triggers count from the start (midnight for all-day events); DayHawk's all-day reminders count back
        // from the reminder time on the day.
        if (trigger != null && TryTrigger(trigger, out int before))
            item.ReminderMinutes = allDay ? RoundAllDay(before + App.Settings.AllDayReminderHour * 60) : Math.Max(0, before);
        return item;
    }

    /// <summary>All-day reminders in DayHawk are whole days before; round anything else to the nearest day.</summary>
    private static int RoundAllDay(int minutes) => minutes <= 0 ? 0 : (int)Math.Round(minutes / 1440.0) * 1440;

    private static bool TryTrigger(string value, out int minutesBefore)
    {
        minutesBefore = 0;
        if (value.Contains('T') && !value.StartsWith("-P") && !value.StartsWith("P") && !value.StartsWith("+P")) return false; // absolute time
        bool before = value.StartsWith('-');
        var d = ParseDuration(value.TrimStart('-', '+'));
        minutesBefore = (int)Math.Round(before ? d.TotalMinutes : -d.TotalMinutes);
        return true;
    }

    private static RepeatRule? ParseRule(string value, DateTime start)
    {
        var parts = value.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2)).Where(p => p.Length == 2)
            .ToDictionary(p => p[0].ToUpperInvariant(), p => p[1], StringComparer.OrdinalIgnoreCase);
        if (!parts.TryGetValue("FREQ", out var freq)) return null;
        var rule = new RepeatRule
        {
            Frequency = freq.ToUpperInvariant() switch
            {
                "DAILY" => RepeatFrequency.Daily,
                "WEEKLY" => RepeatFrequency.Weekly,
                "MONTHLY" => RepeatFrequency.Monthly,
                "YEARLY" => RepeatFrequency.Yearly,
                _ => throw new FormatException("unsupported FREQ"),
            },
        };
        if (parts.TryGetValue("INTERVAL", out var iv) && int.TryParse(iv, out int interval)) rule.Interval = Math.Max(1, interval);
        if (parts.TryGetValue("COUNT", out var cnt) && int.TryParse(cnt, out int count)) rule.Count = count;
        if (parts.TryGetValue("UNTIL", out var until)) rule.Until = ParseDate("", until).Value.Date;
        if (parts.TryGetValue("BYDAY", out var byday))
        {
            foreach (var token in byday.Split(','))
            {
                var t = token.Trim().ToUpperInvariant();
                if (t.Length < 2) continue;
                var day = Day(t[^2..]);
                if (day == null) continue;
                string num = t[..^2];
                if (rule.Frequency == RepeatFrequency.Monthly && num.Length > 0 && int.TryParse(num, out int n))
                    rule.MonthWeek = n < 0 ? -1 : Math.Clamp(n, 1, 4);
                else if (rule.Frequency == RepeatFrequency.Weekly)
                    rule.Days.Add(day.Value);
            }
        }
        if (rule.Frequency == RepeatFrequency.Monthly && rule.MonthWeek == 0 && parts.TryGetValue("BYSETPOS", out var pos) && int.TryParse(pos, out int sp))
            rule.MonthWeek = sp < 0 ? -1 : Math.Clamp(sp, 1, 4);
        if (rule.Frequency == RepeatFrequency.Weekly && rule.Days.Count == 0) rule.Days.Add(start.DayOfWeek);
        return rule;
    }

    private static DayOfWeek? Day(string two) => two switch
    {
        "SU" => DayOfWeek.Sunday, "MO" => DayOfWeek.Monday, "TU" => DayOfWeek.Tuesday, "WE" => DayOfWeek.Wednesday,
        "TH" => DayOfWeek.Thursday, "FR" => DayOfWeek.Friday, "SA" => DayOfWeek.Saturday, _ => null,
    };

    private static string Two(DayOfWeek d) => d switch
    {
        DayOfWeek.Sunday => "SU", DayOfWeek.Monday => "MO", DayOfWeek.Tuesday => "TU", DayOfWeek.Wednesday => "WE",
        DayOfWeek.Thursday => "TH", DayOfWeek.Friday => "FR", _ => "SA",
    };

    /// <summary>Parses a DATE or DATE-TIME value (UTC "Z", a TZID parameter, or floating local time) to local time.</summary>
    private static (DateTime Value, bool AllDay) ParseDate(string prms, string value)
    {
        value = value.Trim();
        if (prms.Contains("VALUE=DATE", StringComparison.OrdinalIgnoreCase) && !prms.Contains("DATE-TIME", StringComparison.OrdinalIgnoreCase) || value.Length == 8)
            return (DateTime.ParseExact(value[..8], "yyyyMMdd", CultureInfo.InvariantCulture), true);
        bool utc = value.EndsWith('Z');
        var dt = DateTime.ParseExact(value.TrimEnd('Z')[..15], "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture);
        if (utc) return (DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime(), false);
        var tzid = prms.Split(';').Select(p => p.Split('=', 2)).FirstOrDefault(p => p.Length == 2 && p[0].Equals("TZID", StringComparison.OrdinalIgnoreCase))?[1].Trim('"');
        if (tzid != null)
        {
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(tzid);
                return (TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(dt, DateTimeKind.Unspecified), tz, TimeZoneInfo.Local), false);
            }
            catch { /* unknown zone: treat as local time */ }
        }
        return (dt, false);
    }

    private static TimeSpan ParseDuration(string value)
    {
        // P1W, P1DT2H30M, PT15M
        value = value.Trim().TrimStart('+', '-').ToUpperInvariant();
        if (!value.StartsWith('P')) return TimeSpan.Zero;
        var span = TimeSpan.Zero;
        bool time = false;
        var num = new StringBuilder();
        foreach (char ch in value[1..])
        {
            if (char.IsDigit(ch)) { num.Append(ch); continue; }
            if (ch == 'T') { time = true; continue; }
            int n = num.Length > 0 ? int.Parse(num.ToString(), CultureInfo.InvariantCulture) : 0;
            num.Clear();
            span += ch switch
            {
                'W' => TimeSpan.FromDays(7 * n),
                'D' => TimeSpan.FromDays(n),
                'H' => TimeSpan.FromHours(n),
                'M' when time => TimeSpan.FromMinutes(n),
                'S' => TimeSpan.FromSeconds(n),
                _ => TimeSpan.Zero,
            };
        }
        return span;
    }

    private static List<string> Unfold(string text)
    {
        var result = new List<string>();
        foreach (var line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            if ((line.StartsWith(' ') || line.StartsWith('\t')) && result.Count > 0) result[^1] += line[1..];
            else if (line.Length > 0) result.Add(line);
        }
        return result;
    }

    /// <summary>"DTSTART;TZID=America/New_York:20261205T090000" → ("DTSTART", "TZID=America/New_York", "20261205T090000").</summary>
    private static (string Name, string Params, string Value) Split(string line)
    {
        // The value starts at the first colon that isn't inside a quoted parameter.
        bool quoted = false;
        int colon = -1;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '"') quoted = !quoted;
            else if (line[i] == ':' && !quoted) { colon = i; break; }
        }
        if (colon < 0) return (line.ToUpperInvariant(), "", "");
        string head = line[..colon], value = line[(colon + 1)..];
        int semi = head.IndexOf(';');
        return semi < 0 ? (head.ToUpperInvariant(), "", value) : (head[..semi].ToUpperInvariant(), head[(semi + 1)..], value);
    }

    private static string Unescape(string s) =>
        s.Replace("\\n", "\n").Replace("\\N", "\n").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\").Trim();

    // ===================================================================
    // Writing
    // ===================================================================

    public static string Write(IEnumerable<EventItem> events, string calendarName)
    {
        var sb = new StringBuilder();
        void Line(string s)
        {
            // Fold lines longer than 75 octets (close enough with chars).
            while (s.Length > 74) { sb.Append(s[..74]).Append("\r\n "); s = s[74..]; }
            sb.Append(s).Append("\r\n");
        }
        Line("BEGIN:VCALENDAR");
        Line("VERSION:2.0");
        Line($"PRODID:-//Bytehawk Studio//DayHawk {App.VersionText}//EN");
        Line("CALSCALE:GREGORIAN");
        Line("X-WR-CALNAME:" + Escape(calendarName));
        string stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        foreach (var e in events)
        {
            Line("BEGIN:VEVENT");
            Line("UID:" + (e.Uid ?? e.Id + "@dayhawk"));
            Line("DTSTAMP:" + stamp);
            if (e.AllDay)
            {
                Line("DTSTART;VALUE=DATE:" + e.Start.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                Line("DTEND;VALUE=DATE:" + e.End.Date.AddDays(1).ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            }
            else
            {
                Line("DTSTART:" + Utc(e.Start));
                Line("DTEND:" + Utc(e.End));
            }
            Line("SUMMARY:" + Escape(e.Title));
            if (e.Location != null) Line("LOCATION:" + Escape(e.Location));
            if (e.Notes != null) Line("DESCRIPTION:" + Escape(e.Notes));
            if (e.Repeat is RepeatRule r) Line("RRULE:" + Rule(r, e.Start));
            if (e.Skipped.Count > 0)
            {
                if (e.AllDay) Line("EXDATE;VALUE=DATE:" + string.Join(",", e.Skipped.Select(d => d.ToString("yyyyMMdd", CultureInfo.InvariantCulture))));
                else Line("EXDATE:" + string.Join(",", e.Skipped.Select(d => Utc(d.Date + e.Start.TimeOfDay))));
            }
            if (e.ReminderMinutes is int m)
            {
                int before = e.AllDay ? m - App.Settings.AllDayReminderHour * 60 : m; // all-day: from midnight of the day
                Line("BEGIN:VALARM");
                Line("ACTION:DISPLAY");
                Line("DESCRIPTION:" + Escape(e.Title));
                Line("TRIGGER:" + (before >= 0 ? "-" : "") + "PT" + Math.Abs(before) + "M");
                Line("END:VALARM");
            }
            Line("END:VEVENT");
        }
        Line("END:VCALENDAR");
        return sb.ToString();
    }

    private static string Utc(DateTime local) => local.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    private static string Rule(RepeatRule r, DateTime start)
    {
        var parts = new List<string> { "FREQ=" + r.Frequency.ToString().ToUpperInvariant() };
        if (r.Interval > 1) parts.Add("INTERVAL=" + r.Interval);
        if (r.Frequency == RepeatFrequency.Weekly)
            parts.Add("BYDAY=" + string.Join(",", (r.Days.Count == 0 ? new List<DayOfWeek> { start.DayOfWeek } : r.Days).Select(Two)));
        if (r.Frequency == RepeatFrequency.Monthly && r.MonthWeek != 0)
            parts.Add("BYDAY=" + (r.MonthWeek < 0 ? "-1" : r.MonthWeek.ToString(CultureInfo.InvariantCulture)) + Two(start.DayOfWeek));
        if (r.Until is DateTime u) parts.Add("UNTIL=" + u.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "T235959");
        else if (r.Count is int c) parts.Add("COUNT=" + c);
        return string.Join(";", parts);
    }

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r\n", "\\n").Replace("\n", "\\n");

    // ===================================================================
    // Importing, exporting and subscriptions
    // ===================================================================

    /// <summary>Adds a file's events to a calendar, skipping ones already imported (same id). Returns how many were added.</summary>
    public static (int Added, int Skipped) ImportFile(string path, CalendarInfo into)
    {
        var result = Read(File.ReadAllText(path), into.Key);
        var existing = CalendarStore.Items.Where(e => e.CalendarKey == into.Key && e.Uid != null).Select(e => e.Uid!).ToHashSet();
        int added = 0;
        foreach (var e in result.Events)
        {
            if (e.Uid != null && existing.Contains(e.Uid)) continue;
            CalendarStore.Items.Add(e);
            added++;
        }
        CalendarStore.Touch();
        return (added, result.Skipped);
    }

    public static void ExportFile(string path, IEnumerable<CalendarInfo> calendars)
    {
        var keys = calendars.Select(c => c.Key).ToHashSet();
        string name = calendars.Count() == 1 ? calendars.First().Name : "DayHawk";
        File.WriteAllText(path, Write(CalendarStore.Items.Where(e => keys.Contains(e.CalendarKey)), name), new UTF8Encoding(false));
    }

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>Downloads a subscribed calendar and replaces its events. webcal:// addresses are fetched over https.</summary>
    public static async Task<string?> RefreshAsync(CalendarInfo cal)
    {
        if (cal.Url == null) return null;
        try
        {
            var url = cal.Url.Trim();
            if (url.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) url = "https://" + url[9..];
            var text = await Http.GetStringAsync(url);
            if (!text.Contains("BEGIN:VCALENDAR")) throw new FormatException("That address isn't an .ics calendar.");
            var result = Read(text, cal.Key);
            CalendarStore.Items.RemoveAll(e => e.CalendarKey == cal.Key);
            CalendarStore.Items.AddRange(result.Events);
            cal.LastRefresh = DateTime.Now;
            cal.RefreshError = null;
            CalendarStore.Touch();
            return null;
        }
        catch (Exception ex)
        {
            cal.RefreshError = ex.Message;
            CalendarStore.Touch();
            return ex.Message;
        }
    }

    /// <summary>Refreshes subscriptions older than three hours (called at start-up and every hour).</summary>
    public static async Task RefreshDueAsync()
    {
        foreach (var cal in CalendarStore.Subscriptions.ToList())
            if (cal.LastRefresh == null || DateTime.Now - cal.LastRefresh > TimeSpan.FromHours(3))
                await RefreshAsync(cal);
    }
}
