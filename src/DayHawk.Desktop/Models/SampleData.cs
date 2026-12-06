namespace DayHawk.Models;

/// <summary>
/// Made-up events, worked out from today so there's always something this week. Used by Settings → "Load sample
/// events", by the Linked apps preview (sample TaskHawk tasks, PlanHawk milestones…) and by the self-test.
/// </summary>
public static class SampleData
{
    /// <summary>The calendars a new DayHawk starts with.</summary>
    public static List<CalendarInfo> DefaultCalendars() =>
    [
        new() { Key = "personal", Name = "Personal", Color = "#E0533D", Glyph = Ic.Person },
        new() { Key = "work", Name = "Work", Color = "#3A6FD8", Glyph = Ic.Briefcase },
        new() { Key = "family", Name = "Family", Color = "#2E9B76", Glyph = Ic.People },
        new() { Key = "birthdays", Name = "Birthdays", Color = "#D9468F", Glyph = Ic.Gift },
    ];

    /// <summary>Colors offered for new calendars.</summary>
    public static readonly string[] Colors =
    [
        "#E0533D", "#E07B2E", "#C99A10", "#5E9E2F", "#2E9B76", "#0E8A9C",
        "#3A6FD8", "#5966C9", "#7B5CD6", "#B04FC2", "#D9468F", "#7A6F66",
    ];

    /// <summary>Icons offered for calendars.</summary>
    public static readonly string[] Glyphs =
    [
        Ic.Calendar, Ic.Person, Ic.Briefcase, Ic.People, Ic.Team, Ic.Gift, Ic.Heart, Ic.Sport, Ic.School, Ic.Book,
        Ic.Music, Ic.Food, Ic.Airplane, Ic.Health, Ic.Money, Ic.Star, Ic.Flag, Ic.Globe,
    ];

    /// <summary>Sample events for the default calendars (Personal, Work, Family, Birthdays).</summary>
    public static List<EventItem> MyEvents(DateTime today)
    {
        var list = new List<EventItem>();
        DateTime D(int offset) => today.AddDays(offset);
        var since = today.AddDays(-60);
        DateTime Back(DayOfWeek d) { var x = since; while (x.DayOfWeek != d) x = x.AddDays(1); return x; }

        void At(string cal, DateTime day, int hour, int minute, int minutes, string title, string? where = null, string? notes = null,
                RepeatRule? repeat = null, int? remind = null)
        {
            var start = day.Date.AddHours(hour).AddMinutes(minute);
            list.Add(new EventItem
            {
                Title = title, CalendarKey = cal, Start = start, End = start.AddMinutes(minutes), Location = where, Notes = notes,
                Repeat = repeat, ReminderMinutes = remind, IsSample = true,
            });
        }
        void AllDay(string cal, DateTime day, string title, int days = 1, string? notes = null, RepeatRule? repeat = null, string? glyph = null, string? where = null) =>
            list.Add(new EventItem
            {
                Title = title, CalendarKey = cal, Start = day.Date, End = day.Date.AddDays(days - 1), AllDay = true, Notes = notes,
                Repeat = repeat, Glyph = glyph, Location = where, IsSample = true,
            });

        At("work", Back(DayOfWeek.Monday), 9, 30, 15, "Team stand-up", "RingHawk call",
            repeat: new RepeatRule { Frequency = RepeatFrequency.Weekly, Days = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday] }, remind: 5);
        At("personal", Back(DayOfWeek.Tuesday), 18, 30, 60, "Gym", "Riverside Fitness",
            repeat: new RepeatRule { Frequency = RepeatFrequency.Weekly, Days = [DayOfWeek.Tuesday, DayOfWeek.Thursday] });
        At("work", Back(DayOfWeek.Thursday), 14, 0, 30, "1:1 with Jordan", "Jordan's office", "Bring the hiring plan.",
            RepeatRule.Simple(RepeatFrequency.Weekly, Back(DayOfWeek.Thursday)), 10);
        At("family", Back(DayOfWeek.Friday), 19, 30, 150, "Movie night", "Living room", "Kids pick this week.",
            RepeatRule.Simple(RepeatFrequency.Weekly, Back(DayOfWeek.Friday)));
        At("family", Back(DayOfWeek.Saturday), 10, 0, 90, "Soccer practice", "Maple Park field 2", "Bring orange slices.",
            RepeatRule.Simple(RepeatFrequency.Weekly, Back(DayOfWeek.Saturday)), 30);
        var club = RepeatRule.NthWeekday(new DateTime(today.Year, today.Month, 1).AddMonths(-1), DayOfWeek.Wednesday, 2);
        At("personal", club, 19, 0, 120, "Book club", "Dana's house", "Second Wednesday of the month.",
            new RepeatRule { Frequency = RepeatFrequency.Monthly, MonthWeek = 2 });

        At("personal", D(-6), 9, 0, 45, "Oil change", "Quick Lube on 5th St");
        At("personal", D(-3), 11, 0, 45, "Haircut", "Shear Delight");
        At("work", D(1), 12, 30, 60, "Lunch with Priya", "Corner Bistro", remind: 15);
        At("work", D(3), 10, 0, 120, "Quarterly planning", "Big conference room", "Agenda in the shared notebook.", remind: 15);
        At("personal", D(5), 8, 0, 60, "Dentist", "Bright Smile Dental", "Cleaning and checkup.", remind: 60);
        At("family", D(6), 18, 0, 150, "Mom and Dad over for dinner", "Home", "Making the lasagna.");
        At("work", D(8), 15, 0, 60, "Design review", "Room 4B");
        At("family", D(9), 18, 30, 90, "School holiday concert", "Lincoln Elementary gym");
        AllDay("work", D(15), "Out of office", 3, "Back on " + D(18).ToString("dddd") + ".", where: "Lake cabin");
        At("work", D(22), 13, 0, 60, "Interview: front-end developer", "RingHawk call");
        At("personal", D(25), 10, 0, 240, "Volunteer at the food bank", "Community Food Bank");
        foreach (var (offset, name, notes) in new[] { (-10, "Alex's birthday", (string?)null), (4, "Sam's birthday", "Gift is in the hall closet."), (19, "Grandma's birthday", "Call her in the morning.") })
            AllDay("birthdays", D(offset), name, notes: notes, repeat: RepeatRule.Simple(RepeatFrequency.Yearly, D(offset)), glyph: Ic.Gift);
        return list;
    }

    // ----- Linked-app preview -----

    /// <summary>One calendar per linked app that has sample items (shown when Settings → "Show sample dates from
    /// Bytehawk apps" is on, until real linking arrives).</summary>
    public static List<CalendarInfo> LinkedCalendars() =>
    [
        FromApp(LinkedApps.TaskHawk, "TaskHawk tasks"),
        FromApp(LinkedApps.PlanHawk, "PlanHawk milestones"),
        FromApp(LinkedApps.NoteHawk, "NoteHawk reminders"),
        FromApp(LinkedApps.InboxHawk, "InboxHawk calendar"),
        FromApp(LinkedApps.GuardHawk, "GuardHawk inspections"),
        FromApp(LinkedApps.LedgerHawk, "LedgerHawk bills"),
        FromApp(LinkedApps.BoardHawk, "BoardHawk cards"),
    ];

    private static CalendarInfo FromApp(LinkedApp app, string name) =>
        new() { Key = app.Name.ToLowerInvariant(), Name = name, Color = app.Color, Glyph = app.Glyph, AppName = app.Name };

    public static List<EventItem> LinkedEvents(DateTime today)
    {
        var list = new List<EventItem>();
        DateTime D(int offset) => today.AddDays(offset);
        void At(string cal, DateTime day, int hour, int minute, int minutes, string title, string? where = null, string? notes = null, string? glyph = null)
        {
            var start = day.Date.AddHours(hour).AddMinutes(minute);
            list.Add(new EventItem { Title = title, CalendarKey = cal, Start = start, End = start.AddMinutes(minutes), Location = where, Notes = notes, Glyph = glyph, IsSample = true });
        }
        void AllDay(string cal, DateTime day, string title, string? notes = null, string? glyph = null, bool done = false, RepeatRule? repeat = null) =>
            list.Add(new EventItem { Title = title, CalendarKey = cal, Start = day.Date, End = day.Date, AllDay = true, Notes = notes, Glyph = glyph, IsDone = done, Repeat = repeat, IsSample = true });

        var first = new DateTime(today.Year, today.Month, 1).AddMonths(-1);
        AllDay("ledgerhawk", first, "Rent due · $1,450", "Paid from checking.", Ic.Money, repeat: new RepeatRule { Frequency = RepeatFrequency.Monthly });
        AllDay("ledgerhawk", first.AddDays(14), "Payday", "From LedgerHawk: expected income.", Ic.Wallet, repeat: new RepeatRule { Frequency = RepeatFrequency.Monthly });
        AllDay("taskhawk", D(-1), "Order holiday cards", "List: Holiday prep.", Ic.Unchecked);
        AllDay("taskhawk", D(-4), "Return library books", glyph: Ic.Checked, done: true);
        AllDay("taskhawk", D(0), "Call the plumber", "List: House.", Ic.Unchecked);
        AllDay("taskhawk", D(2), "Renew car registration", "List: Errands. Needs the inspection slip.", Ic.Unchecked);
        AllDay("taskhawk", D(7), "Send RSVP for the wedding", "List: Personal.", Ic.Unchecked);
        AllDay("taskhawk", D(12), "Clean the gutters", "List: House.", Ic.Unchecked);
        AllDay("planhawk", D(10), "Kitchen remodel: cabinets installed", "Milestone in the Kitchen remodel project.", Ic.Milestone);
        AllDay("planhawk", D(18), "Website launch", "Milestone in the Website relaunch project.", Ic.Milestone);
        At("notehawk", D(3), 8, 30, 0, "Read the notes before planning", notes: "Reminder on the note \"Q1 planning\".", glyph: Ic.AlertOn);
        At("notehawk", D(6), 16, 0, 0, "Buy lasagna ingredients", notes: "Checklist in the note \"Recipes\".", glyph: Ic.AlertOn);
        At("inboxhawk", D(2), 13, 0, 30, "Call with the print vendor", "RingHawk call", "Invite from InboxHawk. You said Yes.");
        At("inboxhawk", D(13), 12, 0, 60, "Webinar: budgeting basics", "Online", "Invite from InboxHawk. You said Maybe.");
        At("guardhawk", D(4), 8, 0, 30, "Forklift inspection", "Warehouse, dock 3", "Daily pre-use checklist.", Ic.Clipboard);
        At("guardhawk", D(16), 10, 0, 30, "Fire drill", "Main building", glyph: Ic.Warning);
        AllDay("guardhawk", D(-2), "Ladder inspection", "Monthly inspection.", Ic.Clipboard);
        AllDay("guardhawk", D(21), "Forklift training certification due", glyph: Ic.School);
        AllDay("ledgerhawk", D(9), "Electric bill · $96.40", glyph: Ic.Receipt);
        AllDay("ledgerhawk", D(14), "Car payment · $312.00", glyph: Ic.Receipt);
        AllDay("boardhawk", D(5), "Fix the sign-in bug", "Board: Website relaunch · column: In progress.", Ic.Board);
        AllDay("boardhawk", D(11), "Write the launch blog post", "Board: Website relaunch · column: To do.", Ic.Board);
        return list;
    }
}
