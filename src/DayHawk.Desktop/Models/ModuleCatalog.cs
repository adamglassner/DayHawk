namespace DayHawk.Models;

/// <summary>Every section of DayHawk. Add a module here (and its page in MainWindow.MakePage) and it appears in the
/// sidebar automatically.</summary>
public static class ModuleCatalog
{
    private static ModuleInfo M(string key, string title, string glyph, string tagline) =>
        new() { Key = key, Title = title, Glyph = glyph, Tagline = tagline, IsComingSoon = false };

    public static readonly ModuleInfo Home = M("home", "Home", Ic.Home, "Today, the week ahead and what's coming up.");
    public static readonly ModuleInfo Day = M("day", "Day", Ic.Today, "One day hour by hour (Ctrl+1).");
    public static readonly ModuleInfo Week = M("week", "Week", Ic.Week, "Seven days side by side, or just the work week (Ctrl+2).");
    public static readonly ModuleInfo Month = M("month", "Month", Ic.Month, "The whole month at a glance (Ctrl+3).");
    public static readonly ModuleInfo Year = M("year", "Year", Ic.CalendarMultiple, "Twelve months on one page (Ctrl+4).");
    public static readonly ModuleInfo Agenda = M("agenda", "Agenda", Ic.Agenda, "Everything coming up, as one list (Ctrl+5).");
    public static readonly ModuleInfo Schedule = M("schedule", "Find a time", Ic.CalendarPerson, "Free times in your work hours.");
    public static readonly ModuleInfo Linked = M("linked", "Linked apps", Ic.CalendarLink, "Show dates from your other Bytehawk apps, and keep them in sync.");

    public static readonly IReadOnlyList<ModuleInfo> Sidebar = [Home, Day, Week, Month, Year, Agenda, Schedule, Linked];

    public static readonly ModuleInfo Settings = M("settings", "Settings", Ic.Settings, "Appearance, calendars, reminders, import and export.");
    public static readonly ModuleInfo Search = M("search", "Search", Ic.Search, "Find events (Ctrl+F).");

    public static IEnumerable<ModuleInfo> All => Sidebar.Append(Settings).Append(Search);

    public static ModuleInfo? Find(string key) => All.FirstOrDefault(m => m.Key == key);
}
