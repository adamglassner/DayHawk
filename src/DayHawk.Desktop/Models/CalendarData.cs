namespace DayHawk.Models;

/// <summary>One calendar: either one of your own (Personal, Work…) or one that comes from another Bytehawk app
/// (TaskHawk due dates, PlanHawk milestones…). Hidden calendars keep their events but don't show them.</summary>
public sealed class CalendarInfo
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    /// <summary>Hex color for dots, chips and bars.</summary>
    public required string Color { get; init; }
    public string Glyph { get; init; } = Ic.Calendar;
    /// <summary>The Bytehawk app this calendar is linked from, or null for your own calendars.</summary>
    public LinkedApp? App { get; init; }
    public bool IsVisible { get; set; } = true;
    public bool IsLinked => App != null;
}

/// <summary>Something on the calendar. Linked-app items (tasks, bills, inspections…) are events too, from their app's calendar.</summary>
public sealed class CalendarEvent
{
    public required string Title { get; init; }
    public required CalendarInfo Calendar { get; init; }
    public required DateTime Start { get; init; }
    public required DateTime End { get; init; }
    public bool AllDay { get; init; }
    public string? Location { get; init; }
    public string? Notes { get; init; }
    /// <summary>"Every week" and so on, or null for one-off events.</summary>
    public string? Repeat { get; init; }
    /// <summary>Overrides the calendar's icon (a task box, a bill…).</summary>
    public string? Glyph { get; init; }
    /// <summary>For linked items that can be finished (tasks, inspections): already done?</summary>
    public bool IsDone { get; init; }

    public string Color => Calendar.Color;
    public string Icon => Glyph ?? Calendar.Glyph;
    public LinkedApp? App => Calendar.App;
    public bool IsOverdue => App?.CanBeDone == true && !IsDone && End.Date < DateTime.Today;

    /// <summary>True if any part of the event falls on <paramref name="day"/>.</summary>
    public bool Overlaps(DateTime day) => AllDay
        ? Start.Date <= day.Date && End.Date >= day.Date
        : Start < day.Date.AddDays(1) && End > day.Date;

    public bool IsMultiDay => AllDay ? End.Date > Start.Date : End.Date > Start.Date && End.TimeOfDay > TimeSpan.Zero;

    /// <summary>"All day", "9:30 AM" or "9:30 – 10:00 AM" (12-hour time).</summary>
    public string TimeText
    {
        get
        {
            if (AllDay) return IsMultiDay ? $"All day · {Start:MMM d} – {End:MMM d}" : "All day";
            if (End <= Start) return Time(Start);
            if (Start.Date != End.Date) return $"{Start:MMM d} {Time(Start)} – {End:MMM d} {Time(End)}";
            bool sameHalf = (Start.Hour < 12) == (End.Hour < 12);
            return sameHalf ? $"{Start:h:mm} – {Time(End)}" : $"{Time(Start)} – {Time(End)}";
        }
    }

    /// <summary>The short time shown in a month square: "9:30a", "2p".</summary>
    public string ShortTime => AllDay ? "" : (Start.Minute == 0 ? Start.ToString("%h") : Start.ToString("h:mm")) + (Start.Hour < 12 ? "a" : "p");

    public static string Time(DateTime t) => t.ToString("h:mm tt");

    public string DurationText
    {
        get
        {
            if (AllDay) { int days = (End.Date - Start.Date).Days + 1; return days == 1 ? "1 day" : $"{days} days"; }
            var d = End - Start;
            if (d.TotalMinutes < 60) return $"{d.TotalMinutes:0} min";
            return d.Minutes == 0 ? $"{d.TotalHours:0} hr" : $"{(int)d.TotalHours} hr {d.Minutes} min";
        }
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

/// <summary>The made-up calendars and events the preview shows. Dates are worked out from today, so there's always
/// something this week. Nothing is saved yet.</summary>
public static class SampleData
{
    // ----- Bytehawk apps that can be linked -----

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

    /// <summary>Every Bytehawk app DayHawk can link with, in the order the Linked apps page shows them.</summary>
    public static readonly LinkedApp[] Apps = [TaskHawk, PlanHawk, NoteHawk, InboxHawk, GuardHawk, LedgerHawk, BoardHawk, DeskHawk, RingHawk, DawnHawk];

    // ----- Calendars -----

    public static readonly CalendarInfo Personal = new() { Key = "personal", Name = "Personal", Color = "#E0533D", Glyph = Ic.Person };
    public static readonly CalendarInfo Work = new() { Key = "work", Name = "Work", Color = "#3A6FD8", Glyph = Ic.Briefcase };
    public static readonly CalendarInfo Family = new() { Key = "family", Name = "Family", Color = "#2E9B76", Glyph = Ic.People };
    public static readonly CalendarInfo Birthdays = new() { Key = "birthdays", Name = "Birthdays", Color = "#D9468F", Glyph = Ic.Gift };

    public static readonly CalendarInfo[] MyCalendars = [Personal, Work, Family, Birthdays];

    /// <summary>One calendar per linked app that has sample items.</summary>
    public static readonly CalendarInfo[] LinkedCalendars =
    [
        FromApp(TaskHawk, "TaskHawk tasks"),
        FromApp(PlanHawk, "PlanHawk milestones"),
        FromApp(NoteHawk, "NoteHawk reminders"),
        FromApp(InboxHawk, "InboxHawk calendar"),
        FromApp(GuardHawk, "GuardHawk inspections"),
        FromApp(LedgerHawk, "LedgerHawk bills"),
        FromApp(BoardHawk, "BoardHawk cards"),
    ];

    private static CalendarInfo FromApp(LinkedApp app, string name) =>
        new() { Key = app.Name.ToLowerInvariant(), Name = name, Color = app.Color, Glyph = app.Glyph, App = app };

    public static IEnumerable<CalendarInfo> AllCalendars => MyCalendars.Concat(LinkedCalendars);

    public static CalendarInfo? CalendarFor(LinkedApp app) => LinkedCalendars.FirstOrDefault(c => c.App == app);

    // ----- Events -----

    public static readonly List<CalendarEvent> Events = Build(DateTime.Today);

    /// <summary>Events on calendars that are showing.</summary>
    public static IEnumerable<CalendarEvent> Visible => Events.Where(e => e.Calendar.IsVisible);

    /// <summary>Showing events that touch <paramref name="day"/>: all-day ones first, then by start time.</summary>
    public static List<CalendarEvent> On(DateTime day) =>
        Visible.Where(e => e.Overlaps(day)).OrderByDescending(e => e.AllDay).ThenBy(e => e.Start).ThenBy(e => e.Title).ToList();

    /// <summary>Linked items that should have been done by now.</summary>
    public static IEnumerable<CalendarEvent> Overdue => Visible.Where(e => e.IsOverdue).OrderBy(e => e.End);

    private static List<CalendarEvent> Build(DateTime today)
    {
        var list = new List<CalendarEvent>();
        // The sample covers the month before this one to the month after next, so Month can be paged around a bit.
        var first = new DateTime(today.Year, today.Month, 1).AddMonths(-1);
        var last = first.AddMonths(4).AddDays(-1);

        void At(CalendarInfo cal, DateTime day, int hour, int minute, int minutes, string title, string? where = null, string? notes = null, string? repeat = null, string? glyph = null, bool done = false)
        {
            var start = day.Date.AddHours(hour).AddMinutes(minute);
            list.Add(new CalendarEvent { Title = title, Calendar = cal, Start = start, End = start.AddMinutes(minutes), Location = where, Notes = notes, Repeat = repeat, Glyph = glyph, IsDone = done });
        }
        void AllDay(CalendarInfo cal, DateTime day, string title, int days = 1, string? notes = null, string? repeat = null, string? glyph = null, bool done = false, string? where = null) =>
            list.Add(new CalendarEvent { Title = title, Calendar = cal, Start = day.Date, End = day.Date.AddDays(days - 1), AllDay = true, Notes = notes, Repeat = repeat, Glyph = glyph, IsDone = done, Location = where });
        DateTime D(int offset) => today.AddDays(offset);

        CalendarInfo task = LinkedCalendars[0], plan = LinkedCalendars[1], note = LinkedCalendars[2], inbox = LinkedCalendars[3],
            guard = LinkedCalendars[4], ledger = LinkedCalendars[5], board = LinkedCalendars[6];

        // Repeating events across the whole sample range
        for (var d = first; d <= last; d = d.AddDays(1))
        {
            switch (d.DayOfWeek)
            {
                case DayOfWeek.Monday:
                    At(Work, d, 9, 30, 15, "Team stand-up", "RingHawk call", repeat: "Every Monday, Wednesday and Friday");
                    break;
                case DayOfWeek.Tuesday:
                    At(Personal, d, 18, 30, 60, "Gym", "Riverside Fitness", repeat: "Every Tuesday and Thursday");
                    break;
                case DayOfWeek.Wednesday:
                    At(Work, d, 9, 30, 15, "Team stand-up", "RingHawk call", repeat: "Every Monday, Wednesday and Friday");
                    break;
                case DayOfWeek.Thursday:
                    At(Personal, d, 18, 30, 60, "Gym", "Riverside Fitness", repeat: "Every Tuesday and Thursday");
                    At(Work, d, 14, 0, 30, "1:1 with Jordan", "Jordan's office", "Bring the hiring plan.", "Every Thursday");
                    break;
                case DayOfWeek.Friday:
                    At(Work, d, 9, 30, 15, "Team stand-up", "RingHawk call", repeat: "Every Monday, Wednesday and Friday");
                    At(Family, d, 19, 30, 150, "Movie night", "Living room", "Kids pick this week.", "Every Friday");
                    break;
                case DayOfWeek.Saturday:
                    At(Family, d, 10, 0, 90, "Soccer practice", "Maple Park field 2", "Bring orange slices.", "Every Saturday");
                    break;
            }
            if (d.Day == 1)
                AllDay(ledger, d, "Rent due · $1,450", notes: "Paid from checking.", repeat: "Monthly on the 1st", glyph: Ic.Money, done: d < today);
            if (d.Day == 15)
                AllDay(ledger, d, "Payday", notes: "From LedgerHawk: expected income.", repeat: "Twice a month", glyph: Ic.Wallet, done: d < today);
        }

        // One-off events, near today
        At(Personal, D(-6), 9, 0, 45, "Oil change", "Quick Lube on 5th St");
        At(Personal, D(-3), 11, 0, 45, "Haircut", "Shear Delight");
        At(Work, D(1), 12, 30, 60, "Lunch with Priya", "Corner Bistro");
        At(Work, D(3), 10, 0, 120, "Quarterly planning", "Big conference room", "Agenda in the shared notebook.");
        At(Personal, D(5), 8, 0, 60, "Dentist", "Bright Smile Dental", "Cleaning and checkup.");
        At(Family, D(6), 18, 0, 150, "Mom and Dad over for dinner", "Home", "Making the lasagna.");
        At(Work, D(8), 15, 0, 60, "Design review", "Room 4B");
        At(Family, D(9), 18, 30, 90, "School holiday concert", "Lincoln Elementary gym");
        At(Personal, D(11), 19, 0, 120, "Book club", "Dana's house", "This month: a mystery novel.");
        AllDay(Work, D(15), "Out of office", 3, "Back on the " + D(18).Day + Suffix(D(18).Day) + ".", where: "Lake cabin");
        At(Work, D(22), 13, 0, 60, "Interview: front-end developer", "RingHawk call");
        At(Personal, D(25), 10, 0, 240, "Volunteer at the food bank", "Community Food Bank");
        AllDay(Birthdays, D(-10), "Alex's birthday", repeat: "Every year", glyph: Ic.Gift);
        AllDay(Birthdays, D(4), "Sam's birthday", notes: "Gift is in the hall closet.", repeat: "Every year", glyph: Ic.Gift);
        AllDay(Birthdays, D(19), "Grandma's birthday", notes: "Call her in the morning.", repeat: "Every year", glyph: Ic.Gift);

        // Linked apps
        AllDay(task, D(-1), "Order holiday cards", notes: "List: Holiday prep.", glyph: Ic.Unchecked);
        AllDay(task, D(-4), "Return library books", glyph: Ic.Checked, done: true);
        AllDay(task, D(0), "Call the plumber", notes: "List: House.", glyph: Ic.Unchecked);
        AllDay(task, D(2), "Renew car registration", notes: "List: Errands. Needs the inspection slip.", glyph: Ic.Unchecked);
        AllDay(task, D(7), "Send RSVP for the wedding", notes: "List: Personal.", glyph: Ic.Unchecked);
        AllDay(task, D(12), "Clean the gutters", notes: "List: House.", glyph: Ic.Unchecked);
        AllDay(plan, D(10), "Kitchen remodel: cabinets installed", notes: "Milestone in the Kitchen remodel project.", glyph: Ic.Milestone);
        AllDay(plan, D(18), "Website launch", notes: "Milestone in the Website relaunch project.", glyph: Ic.Milestone);
        At(note, D(3), 8, 30, 0, "Read the notes before planning", notes: "Reminder on the note \"Q1 planning\".", glyph: Ic.AlertOn);
        At(note, D(6), 16, 0, 0, "Buy lasagna ingredients", notes: "Checklist in the note \"Recipes\".", glyph: Ic.AlertOn);
        At(inbox, D(2), 13, 0, 30, "Call with the print vendor", "RingHawk call", "Invite from InboxHawk. You said Yes.");
        At(inbox, D(13), 12, 0, 60, "Webinar: budgeting basics", "Online", "Invite from InboxHawk. You said Maybe.");
        At(guard, D(4), 8, 0, 30, "Forklift inspection", "Warehouse, dock 3", "Daily pre-use checklist.", glyph: Ic.Clipboard);
        At(guard, D(16), 10, 0, 30, "Fire drill", "Main building", glyph: Ic.Warning);
        AllDay(guard, D(-2), "Ladder inspection", notes: "Monthly inspection.", glyph: Ic.Clipboard);
        AllDay(guard, D(21), "Forklift training certification due", glyph: Ic.School);
        AllDay(ledger, D(9), "Electric bill · $96.40", glyph: Ic.Receipt);
        AllDay(ledger, D(14), "Car payment · $312.00", glyph: Ic.Receipt);
        AllDay(board, D(5), "Fix the sign-in bug", notes: "Board: Website relaunch · column: In progress.", glyph: Ic.Board);
        AllDay(board, D(11), "Write the launch blog post", notes: "Board: Website relaunch · column: To do.", glyph: Ic.Board);

        return list.OrderBy(e => e.Start).ToList();
    }

    public static string Suffix(int day) => (day % 100) is 11 or 12 or 13 ? "th" : (day % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };

    /// <summary>"Today", "Tomorrow", "Yesterday", "Wednesday" (this week) or "Wed, Dec 9".</summary>
    public static string DayName(DateTime day)
    {
        int diff = (day.Date - DateTime.Today).Days;
        return diff switch
        {
            0 => "Today",
            1 => "Tomorrow",
            -1 => "Yesterday",
            > 1 and < 7 => day.ToString("dddd"),
            _ => day.ToString(day.Year == DateTime.Today.Year ? "ddd, MMM d" : "ddd, MMM d, yyyy"),
        };
    }

    /// <summary>The Sunday on or before <paramref name="day"/> (weeks start on Sunday).</summary>
    public static DateTime WeekStart(DateTime day) => day.Date.AddDays(-(int)day.DayOfWeek);

    /// <summary>The first square of a month grid: the Sunday on or before the 1st.</summary>
    public static DateTime GridStart(DateTime month) => WeekStart(new DateTime(month.Year, month.Month, 1));
}
