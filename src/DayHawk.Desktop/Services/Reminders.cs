using System.Media;
using System.Windows.Threading;
using DayHawk.Models;
using DayHawk.Views;

namespace DayHawk.Services;

/// <summary>
/// Shows reminders while DayHawk is open (or minimized): checks every 20 seconds, and pops up a small reminder card in
/// the corner of the screen with Snooze, Open and Dismiss. Reminders missed while DayHawk was closed show once when
/// it starts, if the event hasn't ended yet. Dismissed reminders are remembered so they don't come back.
/// </summary>
public static class Reminders
{
    private static readonly DispatcherTimer Timer = new() { Interval = TimeSpan.FromSeconds(20) };
    private static readonly Dictionary<string, DateTime> Snoozed = [];
    private static readonly HashSet<string> Showing = [];
    private static ReminderWindow? _window;

    public static void Start()
    {
        Timer.Tick += (_, _) => Check();
        Timer.Start();
        Check();
    }

    public static string Key(CalendarEvent e) => $"{e.Item.Id}|{e.Start.Ticks}";

    /// <summary>When the reminder for an occurrence goes off, or null if it has none.</summary>
    public static DateTime? FireTime(CalendarEvent e)
    {
        if (e.ReminderMinutes is not int m) return null;
        return e.AllDay ? e.Start.Date.AddHours(App.Settings.AllDayReminderHour).AddMinutes(-m) : e.Start.AddMinutes(-m);
    }

    /// <summary>Reminders that should be showing at <paramref name="now"/>.</summary>
    public static List<CalendarEvent> Due(DateTime now)
    {
        var dismissed = App.Settings.DismissedReminders.ToHashSet();
        var due = new List<CalendarEvent>();
        // Reminders can be up to 4 weeks ahead of the event.
        foreach (var e in CalendarStore.Between(now.AddDays(-1), now.AddDays(29)))
        {
            if (FireTime(e) is not DateTime fire) continue;
            string key = Key(e);
            if (dismissed.Contains(key)) continue;
            if (Snoozed.TryGetValue(key, out var until)) { if (until > now) continue; fire = until; }
            bool ended = e.AllDay ? e.End.Date < now.Date : e.End < now && e.Start < now;
            if (fire <= now && now - fire < TimeSpan.FromHours(12) && !ended) due.Add(e);
        }
        return due;
    }

    private static void Check()
    {
        if (SelfTest.IsRunning || Screenshots.IsRunning) return;
        var due = Due(DateTime.Now);
        bool anyNew = due.Any(e => !Showing.Contains(Key(e)));
        Showing.Clear();
        foreach (var e in due) Showing.Add(Key(e));
        if (due.Count == 0) { _window?.Close(); _window = null; return; }
        if (_window == null || !_window.IsLoaded)
        {
            _window = new ReminderWindow();
            _window.Closed += (_, _) => _window = null;
        }
        _window.Show(due);
        if (anyNew && App.Settings.ReminderSound) SystemSounds.Asterisk.Play();
    }

    public static void Snooze(CalendarEvent e, TimeSpan by)
    {
        Snoozed[Key(e)] = DateTime.Now + by;
        Check();
    }

    public static void Dismiss(CalendarEvent e)
    {
        var list = App.Settings.DismissedReminders;
        list.Add(Key(e));
        if (list.Count > 500) list.RemoveRange(0, list.Count - 500);
        App.Settings.Save();
        Snoozed.Remove(Key(e));
        Check();
    }

    /// <summary>Re-checks right away (after events change).</summary>
    public static void Refresh() { if (Timer.IsEnabled) Check(); }
}
