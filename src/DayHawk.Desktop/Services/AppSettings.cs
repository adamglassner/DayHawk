using System.IO;
using System.Text.Json;

namespace DayHawk.Services;

public static class AppTheme
{
    public const string System = "System";
    public const string Light = "Light";
    public const string Dark = "Dark";
}

/// <summary>Per-user preferences saved to %AppData%\DayHawk\settings.json.</summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = AppTheme.System;

    // Calendar
    public DayOfWeek FirstDayOfWeek { get; set; } = DayOfWeek.Sunday;
    public bool Use24Hour { get; set; }
    public bool ShowWeekNumbers { get; set; }
    public int WorkStartHour { get; set; } = 9;
    public int WorkEndHour { get; set; } = 17;
    public List<DayOfWeek> WorkDays { get; set; } = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];
    /// <summary>Week page: only the work days.</summary>
    public bool WorkWeekOnly { get; set; }
    /// <summary>Day and Week pages: height of one hour, in pixels (zoom).</summary>
    public double HourHeight { get; set; } = 52;

    // New events
    public string DefaultCalendar { get; set; } = "personal";
    public int DefaultDurationMinutes { get; set; } = 60;
    public int? DefaultReminderMinutes { get; set; } = 15;
    public int? DefaultAllDayReminderMinutes { get; set; }
    /// <summary>The time of day reminders for all-day events go off (hour, 0-23).</summary>
    public int AllDayReminderHour { get; set; } = 9;

    // Reminders
    public bool ReminderSound { get; set; } = true;
    public bool StartWithWindows { get; set; }
    /// <summary>Reminders already shown or dismissed ("eventId|startTicks"), so they don't come back after a restart.</summary>
    public List<string> DismissedReminders { get; set; } = [];

    // Linked apps
    /// <summary>Show the sample dates from TaskHawk, PlanHawk… until real linking arrives.</summary>
    public bool ShowLinkedSamples { get; set; }

    // Find a time
    public int FindDurationMinutes { get; set; } = 60;
    public int FindDays { get; set; } = 7;

    // Window position and size, restored on the next start.
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }
    public bool WindowMaximized { get; set; }

    public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DayHawk");
    private static string FilePath => Path.Combine(Root, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // Corrupt or unreadable settings fall back to defaults.
        }
        return new AppSettings();
    }

    public void Save()
    {
        if (SelfTest.IsRunning || Screenshots.IsRunning) return; // automated runs never touch real settings
        try
        {
            Directory.CreateDirectory(Root);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Settings are a convenience; never crash over them.
        }
    }
}
