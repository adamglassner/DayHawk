namespace DayHawk.Models;

/// <summary>
/// Every section of DayHawk. Home, Month, Agenda and Linked apps have their own preview pages; everything else uses the
/// generic ComingSoonView built from this data. Add a module here and it appears in the sidebar automatically.
/// </summary>
public static class ModuleCatalog
{
    public static readonly ModuleInfo Home = new()
    {
        Key = "home", Title = "Home", Glyph = Ic.Home, IsComingSoon = false,
        Tagline = "Today, the week ahead and what your linked apps have due.",
    };

    public static readonly ModuleInfo Month = new()
    {
        Key = "month", Title = "Month", Glyph = Ic.Month, IsComingSoon = false,
        Tagline = "The whole month at a glance, with the picked day's events beside it.",
    };

    public static readonly ModuleInfo Agenda = new()
    {
        Key = "agenda", Title = "Agenda", Glyph = Ic.Agenda, IsComingSoon = false,
        Tagline = "Everything coming up, as one list grouped by day.",
    };

    public static readonly ModuleInfo Linked = new()
    {
        Key = "linked", Title = "Linked apps", Glyph = Ic.CalendarLink, IsComingSoon = false,
        Tagline = "Show dates from your other Bytehawk apps, and keep them in sync.",
    };

    public static readonly IReadOnlyList<ModuleInfo> Sidebar =
    [
        Home,
        new()
        {
            Key = "day", Title = "Day", Glyph = Ic.Today,
            Tagline = "One day hour by hour.",
            Description = "See one day as a timeline from morning to night, with all-day events and linked tasks across the top. Drag to make an event, drag its edges to change the time, and see DawnHawk alarms at the start of the day.",
            PrimaryAction = "New event",
            Kpis = ["Events today", "Free time", "Tasks due"],
            Columns = ["Time", "Event", "Calendar", "Where"],
            Features =
            [
                "Hour-by-hour timeline",
                "Drag to create and move events",
                "Drag edges to change the time",
                "All-day events and tasks on top",
                "A line for the current time",
                "Zoom from 15 minutes to 2 hours",
                "Work hours shaded",
                "DawnHawk alarms shown",
            ],
        },
        new()
        {
            Key = "week", Title = "Week", Glyph = Ic.Week,
            Tagline = "Seven days side by side, or just the work week.",
            Description = "Seven columns of hours, so a busy week is easy to read. Switch to the work week, show week numbers, and drag events between days. Overlapping events sit side by side.",
            PrimaryAction = "New event",
            Kpis = ["Events this week", "Busiest day", "Free evenings"],
            Columns = ["Day", "Event", "Time", "Calendar"],
            Features =
            [
                "Full week or work week",
                "Week numbers",
                "Drag events between days",
                "Overlapping events side by side",
                "Pick the first day of the week",
                "Show several time zones",
            ],
        },
        Month,
        new()
        {
            Key = "year", Title = "Year", Glyph = Ic.CalendarMultiple,
            Tagline = "Twelve months on one page.",
            Description = "Every month of the year as a small calendar, with busy days shaded darker. Click a day to open it, or print the year as a wall planner.",
            PrimaryAction = "Print year",
            Kpis = ["Events this year", "Holidays", "Days off"],
            Columns = ["Month", "Events", "Busiest day"],
            Features =
            [
                "Twelve mini months",
                "Busy days shaded",
                "Holidays and birthdays marked",
                "Click a day to open it",
                "Print as a wall planner",
            ],
        },
        Agenda,
        new()
        {
            Key = "schedule", Title = "Find a time", Glyph = Ic.CalendarPerson,
            Tagline = "Find a time that works for everyone.",
            Description = "Pick the people and how long you need, and DayHawk shows the times everyone is free, from their shared DayHawk or InboxHawk calendars. Or send a booking link so others can pick a time with you.",
            PrimaryAction = "New meeting",
            Kpis = ["People", "Suggested times", "Booking links"],
            Columns = ["Time", "Free", "Busy", "Suggested"],
            Features =
            [
                "Free and busy times side by side",
                "Suggested times",
                "Booking links others can use",
                "Send invites through InboxHawk",
                "Add a RingHawk call link",
                "Respect everyone's work hours",
            ],
        },
        Linked,
    ];

    public static readonly ModuleInfo Settings = new()
    {
        Key = "settings", Title = "Settings", Glyph = Ic.Settings,
        Tagline = "Appearance, calendars, reminders, import and sync.",
        Description = "Choose light or dark mode, the first day of the week and your work hours, set default reminders, add holiday calendars, and import or subscribe to calendars from Google, Outlook and iCloud (.ics). DayHawk Server (self-hosted) keeps DayHawk the same on every PC.",
        PrimaryAction = "Save",
        Columns = ["Setting", "Value"],
        Features =
        [
            "Light, dark or match Windows",
            "First day of the week",
            "Work hours and days",
            "Default reminders",
            "Holiday calendars",
            "Import and export .ics files",
            "Subscribe to Google, Outlook and iCloud calendars",
            "DayHawk Server sync (self-hosted)",
            "12- or 24-hour time",
            "Keyboard shortcuts",
        ],
    };

    public static IEnumerable<ModuleInfo> All => Sidebar.Append(Settings);

    public static ModuleInfo? Find(string key) => All.FirstOrDefault(m => m.Key == key);
}
