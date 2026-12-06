using System.Text.Json.Serialization;

namespace DayHawk.Models;

/// <summary>One calendar: one of your own (Personal, Work…), a subscription to an online .ics calendar, or one that
/// comes from another Bytehawk app (TaskHawk due dates, PlanHawk milestones…). Hidden calendars keep their events but
/// don't show them.</summary>
public sealed class CalendarInfo
{
    public string Key { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = "Calendar";
    /// <summary>Hex color for dots, chips and bars.</summary>
    public string Color { get; set; } = "#E0533D";
    public string Glyph { get; set; } = Ic.Calendar;
    public bool IsVisible { get; set; } = true;

    /// <summary>For a subscribed calendar: the address of its .ics file (refreshed every few hours). Read-only.</summary>
    public string? Url { get; set; }
    public DateTime? LastRefresh { get; set; }
    public string? RefreshError { get; set; }

    /// <summary>The Bytehawk app this calendar is linked from (by name), or null for your own calendars.</summary>
    public string? AppName { get; set; }

    [JsonIgnore] public LinkedApp? App => AppName == null ? null : LinkedApps.Find(AppName);
    [JsonIgnore] public bool IsLinked => AppName != null;
    [JsonIgnore] public bool IsSubscription => Url != null;
    /// <summary>Events can't be added or changed here (linked and subscribed calendars).</summary>
    [JsonIgnore] public bool ReadOnly => IsLinked || IsSubscription;
}

/// <summary>An event as it's saved: once, or a repeating series (with a <see cref="RepeatRule"/> and skipped dates).
/// All-day events run from <see cref="Start"/>'s date to <see cref="End"/>'s date, both included.</summary>
public sealed class EventItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public string CalendarKey { get; set; } = "personal";
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public bool AllDay { get; set; }
    public string? Location { get; set; }
    public string? Notes { get; set; }
    public RepeatRule? Repeat { get; set; }
    /// <summary>Dates (of an occurrence's start) that were deleted from the series.</summary>
    public List<DateTime> Skipped { get; set; } = [];
    /// <summary>Minutes before the start to remind you; for all-day events, counted back from the reminder time on the
    /// day (9:00 AM by default). Null = no reminder.</summary>
    public int? ReminderMinutes { get; set; }
    /// <summary>Overrides the calendar's icon (a task box, a bill…).</summary>
    public string? Glyph { get; set; }
    /// <summary>For linked items that can be finished (tasks, inspections): already done?</summary>
    public bool IsDone { get; set; }
    /// <summary>Added with "Load sample events" (so they can be removed again).</summary>
    public bool IsSample { get; set; }
    /// <summary>The id in the .ics file it was imported or subscribed from.</summary>
    public string? Uid { get; set; }
    public DateTime Created { get; set; } = DateTime.Now;
    public DateTime Updated { get; set; } = DateTime.Now;

    [JsonIgnore] public TimeSpan Length => AllDay ? End.Date - Start.Date : End - Start;

    public EventItem Clone() => new()
    {
        Id = Id, Title = Title, CalendarKey = CalendarKey, Start = Start, End = End, AllDay = AllDay, Location = Location,
        Notes = Notes, Repeat = Repeat?.Clone(), Skipped = [.. Skipped], ReminderMinutes = ReminderMinutes, Glyph = Glyph,
        IsDone = IsDone, IsSample = IsSample, Uid = Uid, Created = Created, Updated = Updated,
    };

    /// <summary>A copy with a new id (for "only this event" and "this and following" edits, and duplicates).</summary>
    public EventItem Copy()
    {
        var c = Clone();
        c.Id = Guid.NewGuid().ToString("N");
        c.Uid = null;
        c.Created = c.Updated = DateTime.Now;
        return c;
    }
}

/// <summary>Something on the calendar on a given day: one event, or one occurrence of a repeating event. Two
/// occurrences are equal when they're the same event at the same start. This is what every page draws.</summary>
public sealed class CalendarEvent : IEquatable<CalendarEvent>
{
    public required EventItem Item { get; init; }
    public required CalendarInfo Calendar { get; init; }
    public required DateTime Start { get; init; }
    public required DateTime End { get; init; }

    public string Title => Item.Title;
    public bool AllDay => Item.AllDay;
    public string? Location => Item.Location;
    public string? Notes => Item.Notes;
    public bool IsRepeating => Item.Repeat != null;
    /// <summary>"Every week on Monday", or null for one-off events.</summary>
    public string? Repeat => Item.Repeat?.Describe(Item.Start);
    public string? Glyph => Item.Glyph;
    public bool IsDone => Item.IsDone;
    public int? ReminderMinutes => Item.ReminderMinutes;

    public string Color => Calendar.Color;
    public string Icon => Glyph ?? Calendar.Glyph;
    public LinkedApp? App => Calendar.App;
    public bool ReadOnly => Calendar.ReadOnly;
    public bool IsOverdue => App?.CanBeDone == true && !IsDone && !IsRepeating && End.Date < DateTime.Today;

    /// <summary>True if any part of the event falls on <paramref name="day"/>.</summary>
    public bool Overlaps(DateTime day) => AllDay
        ? Start.Date <= day.Date && End.Date >= day.Date
        : (Start < day.Date.AddDays(1) && End > day.Date) || (Start == End && Start.Date == day.Date);

    public bool IsMultiDay => AllDay ? End.Date > Start.Date : End.Date > Start.Date && End.TimeOfDay > TimeSpan.Zero;

    /// <summary>"All day", "9:30 AM" or "9:30 – 10:00 AM".</summary>
    public string TimeText
    {
        get
        {
            if (AllDay) return IsMultiDay ? $"All day · {Start:MMM d} – {End:MMM d}" : "All day";
            if (End <= Start) return Time(Start);
            if (Start.Date != End.Date) return $"{Start:MMM d} {Time(Start)} – {End:MMM d} {Time(End)}";
            return Fmt.Range(Start, End);
        }
    }

    /// <summary>The short time shown in a month square: "9:30a", "2p" (or "14:00").</summary>
    public string ShortTime => AllDay ? "" : Fmt.Short(Start);

    public static string Time(DateTime t) => Fmt.Time(t);

    public string DurationText
    {
        get
        {
            if (AllDay) { int days = (End.Date - Start.Date).Days + 1; return days == 1 ? "1 day" : $"{days} days"; }
            return Fmt.Duration(End - Start);
        }
    }

    public bool Equals(CalendarEvent? other) => other is not null && other.Item.Id == Item.Id && other.Start == Start;
    public override bool Equals(object? obj) => Equals(obj as CalendarEvent);
    public override int GetHashCode() => HashCode.Combine(Item.Id, Start);
    public static bool operator ==(CalendarEvent? a, CalendarEvent? b) => a is null ? b is null : a.Equals(b);
    public static bool operator !=(CalendarEvent? a, CalendarEvent? b) => !(a == b);
}

/// <summary>Time formatting that follows the 12-/24-hour setting.</summary>
public static class Fmt
{
    /// <summary>Set from Settings at start-up and when it changes.</summary>
    public static bool Use24Hour { get; set; }

    public static string Time(DateTime t) => Use24Hour ? t.ToString("HH:mm") : t.ToString("h:mm tt");

    /// <summary>An hour label for the Day and Week views: "9 AM" or "09:00".</summary>
    public static string Hour(int hour) => Use24Hour ? $"{hour:00}:00" : DateTime.Today.AddHours(hour).ToString("h tt");

    public static string Short(DateTime t) => Use24Hour
        ? t.ToString("HH:mm")
        : (t.Minute == 0 ? t.ToString("%h") : t.ToString("h:mm")) + (t.Hour < 12 ? "a" : "p");

    public static string Range(DateTime a, DateTime b)
    {
        if (Use24Hour) return $"{a:HH:mm} – {b:HH:mm}";
        bool sameHalf = (a.Hour < 12) == (b.Hour < 12);
        return sameHalf ? $"{a:h:mm} – {Time(b)}" : $"{Time(a)} – {Time(b)}";
    }

    public static string Duration(TimeSpan d)
    {
        if (d.TotalMinutes < 60) return $"{d.TotalMinutes:0} min";
        if (d.TotalHours >= 24 && d.TotalHours % 24 == 0) return d.TotalDays == 1 ? "1 day" : $"{d.TotalDays:0} days";
        return d.Minutes == 0 ? $"{(int)d.TotalHours} hr" : $"{(int)d.TotalHours} hr {d.Minutes} min";
    }

    /// <summary>"At the time", "15 minutes before", "1 day before" (all-day: "On the day", "1 day before").</summary>
    public static string Reminder(int? minutes, bool allDay)
    {
        if (minutes is not int m) return "No reminder";
        if (m == 0) return allDay ? "On the day" : "At the time";
        if (m % 10080 == 0) return m == 10080 ? "1 week before" : $"{m / 10080} weeks before";
        if (m % 1440 == 0) return m == 1440 ? "1 day before" : $"{m / 1440} days before";
        if (m % 60 == 0) return m == 60 ? "1 hour before" : $"{m / 60} hours before";
        return $"{m} minutes before";
    }
}

/// <summary>A Bytehawk app that has dates DayHawk can show: its calendar, or due dates, milestones, bills and so on.</summary>
public sealed class LinkedApp
{
    public required string Name { get; init; }
    public required string Glyph { get; init; }
    public required string Color { get; init; }
    /// <summary>What kind of app it is, for the Linked apps page.</summary>
    public required string Kind { get; init; }
    /// <summary>What shows up in DayHawk once it's linked.</summary>
    public required string BringsIn { get; init; }
    /// <summary>What a change in DayHawk does back in the app (two-way sync), or null if it's read-only.</summary>
    public string? SendsBack { get; init; }
    public required string Repo { get; init; }
    /// <summary>Items that can be checked off (tasks, inspections, bills).</summary>
    public bool CanBeDone { get; init; }
    public bool TwoWay => SendsBack != null;
}

/// <summary>Every Bytehawk app DayHawk can link with.</summary>
public static class LinkedApps
{
    public static readonly LinkedApp TaskHawk = new()
    {
        Name = "TaskHawk", Glyph = Ic.Task, Color = "#2F7DD1", Kind = "To-do list", Repo = "adamglassner/taskflare", CanBeDone = true,
        BringsIn = "Tasks with a due date, on the day they're due. Overdue tasks stay on today until they're done.",
        SendsBack = "Check off a task or drag it to another day and TaskHawk updates too.",
    };
    public static readonly LinkedApp PlanHawk = new()
    {
        Name = "PlanHawk", Glyph = Ic.Gantt, Color = "#0E8577", Kind = "Project planner", Repo = "adamglassner/PlanHawk",
        BringsIn = "Milestones and task start and finish dates from the projects you pick.",
        SendsBack = "Move a milestone here and PlanHawk reschedules the tasks that depend on it.",
    };
    public static readonly LinkedApp NoteHawk = new()
    {
        Name = "NoteHawk", Glyph = Ic.Note, Color = "#7B5CD6", Kind = "Notes", Repo = "adamglassner/notehawk", CanBeDone = true,
        BringsIn = "Note reminders and checklist items with due dates. Open the note right from the event.",
        SendsBack = "Snooze or finish a reminder here and the note follows.",
    };
    public static readonly LinkedApp InboxHawk = new()
    {
        Name = "InboxHawk", Glyph = Ic.Mail, Color = "#1F8FB8", Kind = "Email", Repo = "adamglassner/InboxHawk",
        BringsIn = "Your InboxHawk calendars and meeting invites, with Accept, Tentative and Decline.",
        SendsBack = "Events you add or change here are saved to the InboxHawk account they belong to.",
    };
    public static readonly LinkedApp GuardHawk = new()
    {
        Name = "GuardHawk", Glyph = Ic.Shield, Color = "#C27A0E", Kind = "Safety (EHS)", Repo = "adamglassner/guardrailehs", CanBeDone = true,
        BringsIn = "Inspections, drills, training and certifications that are due, for the sites you choose.",
        SendsBack = "Mark an inspection done here to open it in GuardHawk and fill it in.",
    };
    public static readonly LinkedApp LedgerHawk = new()
    {
        Name = "LedgerHawk", Glyph = Ic.Wallet, Color = "#2E9B5F", Kind = "Budgeting", Repo = "adamglassner/CoinPilot", CanBeDone = true,
        BringsIn = "Bills and paydays on the days they're due, with the amount.",
        SendsBack = "Mark a bill paid here and LedgerHawk records the payment.",
    };
    public static readonly LinkedApp BoardHawk = new()
    {
        Name = "BoardHawk", Glyph = Ic.Board, Color = "#C2477A", Kind = "Kanban boards", Repo = "adamglassner/boardwalk", CanBeDone = true,
        BringsIn = "Cards with due dates from the boards you pick.",
        SendsBack = "Drag a card to another day to change its due date.",
    };
    public static readonly LinkedApp DeskHawk = new()
    {
        Name = "DeskHawk", Glyph = Ic.Ticket, Color = "#5966C9", Kind = "Help desk", Repo = "adamglassner/DeskHawk", CanBeDone = true,
        BringsIn = "Tickets assigned to you, on the day they're due.",
    };
    public static readonly LinkedApp RingHawk = new()
    {
        Name = "RingHawk", Glyph = Ic.Video, Color = "#00A3A3", Kind = "Video calls", Repo = "adamglassner/waylo",
        BringsIn = "Scheduled calls, with a Join button when it's time.",
        SendsBack = "Add a RingHawk call to any event so everyone gets a link.",
    };
    public static readonly LinkedApp DawnHawk = new()
    {
        Name = "DawnHawk", Glyph = Ic.Alarm, Color = "#E07B2E", Kind = "Alarm clock", Repo = "adamglassner/dawnhawk",
        BringsIn = "Your alarms on the Day and Week views, so you can see the morning at a glance.",
        SendsBack = "Turn on \"Wake me up for this\" on an early event to set a DawnHawk alarm.",
    };

    /// <summary>In the order the Linked apps page shows them.</summary>
    public static readonly LinkedApp[] All = [TaskHawk, PlanHawk, NoteHawk, InboxHawk, GuardHawk, LedgerHawk, BoardHawk, DeskHawk, RingHawk, DawnHawk];

    public static LinkedApp? Find(string name) => All.FirstOrDefault(a => a.Name == name);
}
