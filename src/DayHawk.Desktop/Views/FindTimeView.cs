using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>
/// Find a time: pick how long you need and how far ahead to look, and DayHawk lists the free times in your work hours
/// across the calendars that are showing. Click a time to book it. Inviting other people (their free/busy times and
/// booking links) needs DayHawk Server and comes later.
/// </summary>
public sealed class FindTimeView : UserControl
{
    private readonly StackPanel _results = new();
    private readonly TextBlock _summary = new();
    private readonly CheckBox _includeTasks = new() { Content = "Count all-day events as busy", Margin = new Thickness(0, 0, 18, 0) };

    public int SlotCount { get; private set; }

    public FindTimeView()
    {
        var s = App.Settings;
        var root = new StackPanel();
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 20) };
        var tile = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 16, 0) };
        tile.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
        tile.Child = Ui.Icon(Ic.CalendarPerson, 24, "Brush.Accent").Also(i => i.HorizontalAlignment = HorizontalAlignment.Center);
        header.Children.Add(tile);
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock { Text = "Find a time", Style = Ui.S("PageTitle") });
        titles.Children.Add(new TextBlock { Text = $"Free times in your work hours ({Fmt.Time(DateTime.Today.AddHours(s.WorkStartHour))} – {Fmt.Time(DateTime.Today.AddHours(s.WorkEndHour))}), from the calendars that are showing.", Style = Ui.S("Muted"), FontSize = 14, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
        header.Children.Add(titles);
        root.Children.Add(header);

        // Options
        var opts = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        opts.Children.Add(Ui.Text("I need", size: 13.5).Also(t => t.Margin = new Thickness(0, 0, 10, 8)));
        foreach (var (label, minutes) in new[] { ("15 min", 15), ("30 min", 30), ("1 hour", 60), ("90 min", 90), ("2 hours", 120), ("3 hours", 180) })
        {
            var chip = new RadioButton { Style = Ui.S("ChipRadio"), Content = label, GroupName = "FindLength", IsChecked = s.FindDurationMinutes == minutes, Margin = new Thickness(0, 0, 6, 8) };
            chip.Checked += (_, _) => { s.FindDurationMinutes = minutes; s.Save(); Run(); };
            opts.Children.Add(chip);
        }
        opts.Children.Add(Ui.Text("in the next", size: 13.5).Also(t => t.Margin = new Thickness(14, 0, 10, 8)));
        foreach (var (label, days) in new[] { ("3 days", 3), ("week", 7), ("2 weeks", 14), ("month", 30) })
        {
            var chip = new RadioButton { Style = Ui.S("ChipRadio"), Content = label, GroupName = "FindDays", IsChecked = s.FindDays == days, Margin = new Thickness(0, 0, 6, 8) };
            chip.Checked += (_, _) => { s.FindDays = days; s.Save(); Run(); };
            opts.Children.Add(chip);
        }
        root.Children.Add(opts);
        var row2 = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        var invite = Ui.SoonButton("Inviting people (needs DayHawk Server)", Ic.People, "Invite people");
        DockPanel.SetDock(invite, Dock.Right);
        row2.Children.Add(invite);
        var link = Ui.SoonButton("Booking links (needs DayHawk Server)", Ic.Link, "Booking link");
        link.Margin = new Thickness(0, 0, 8, 0);
        DockPanel.SetDock(link, Dock.Right);
        row2.Children.Add(link);
        _includeTasks.Click += (_, _) => Run();
        row2.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { _includeTasks, _summary.Also(t => { t.Style = Ui.S("Muted"); t.VerticalAlignment = VerticalAlignment.Center; }) } });
        root.Children.Add(row2);
        root.Children.Add(_results);
        Content = root;
        Run();
    }

    /// <summary>Free stretches of at least <paramref name="length"/> in work hours from now on, for <paramref name="days"/> days.</summary>
    public static List<(DateTime Start, DateTime End)> FreeTimes(TimeSpan length, int days, bool allDayBusy)
    {
        var s = App.Settings;
        var result = new List<(DateTime, DateTime)>();
        var now = DateTime.Now;
        for (int i = 0; i < days; i++)
        {
            var day = DateTime.Today.AddDays(i);
            if (!s.WorkDays.Contains(day.DayOfWeek)) continue;
            var events = CalendarStore.On(day);
            if (allDayBusy && events.Any(e => e.AllDay && !e.IsLinked())) continue;
            var busy = events.Where(e => !e.AllDay && e.End > e.Start).Select(e => (e.Start, e.End)).OrderBy(b => b.Start).ToList();
            var cursor = day.AddHours(s.WorkStartHour);
            var end = day.AddHours(s.WorkEndHour);
            if (day == DateTime.Today && now > cursor) cursor = now.Date.AddMinutes(Math.Ceiling(now.TimeOfDay.TotalMinutes / 15) * 15);
            foreach (var (bs, be) in busy)
            {
                if (be <= cursor) continue;
                if (bs >= end) break;
                if (bs - cursor >= length) result.Add((cursor, bs));
                if (be > cursor) cursor = be;
            }
            if (end - cursor >= length) result.Add((cursor, end));
        }
        return result;
    }

    public void Run()
    {
        var s = App.Settings;
        var length = TimeSpan.FromMinutes(s.FindDurationMinutes);
        var free = FreeTimes(length, s.FindDays, _includeTasks.IsChecked == true);
        SlotCount = free.Count;
        _summary.Text = free.Count == 0 ? "No free time found." : $"{Dates.Plural(free.Count, "free stretch")}".Replace("stretchs", "stretches");
        _results.Children.Clear();
        if (free.Count == 0)
        {
            _results.Children.Add(Ui.Card(Ui.Wrap("Nothing free that long in your work hours. Try a shorter time, look further ahead, or change your work hours in Settings.", muted: true)));
            return;
        }
        var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, -16, 0) };
        foreach (var g in free.GroupBy(f => f.Start.Date))
        {
            var sp = new StackPanel();
            sp.Children.Add(Ui.Text(Dates.DayName(g.Key) + (g.Key.Date >= DateTime.Today.AddDays(2) && g.Key.Date < DateTime.Today.AddDays(7) ? "" : $" · {g.Key:MMM d}"), size: 15, weight: FontWeights.SemiBold).Also(t => t.Margin = new Thickness(0, 0, 0, 8)));
            var wrap = new WrapPanel();
            foreach (var (fs, fe) in g)
            {
                // Offer each free stretch as bookable slots on the half hour.
                var slot = fs;
                int shown = 0;
                while (slot + length <= fe && shown < 8)
                {
                    var start = slot;
                    var b = new Button { Style = Ui.S("GhostButton"), Margin = new Thickness(0, 0, 8, 8), Content = Fmt.Range(start, start + length), ToolTip = $"Book {Fmt.Duration(length)} at {Fmt.Time(start)}" };
                    b.Click += (_, _) => EventDialog.New(EventDialog.Draft(start, start + length));
                    wrap.Children.Add(b);
                    shown++;
                    slot = slot.AddMinutes(slot.Minute % 30 == 0 ? 30 : 30 - slot.Minute % 30);
                }
                if (shown == 0) continue;
            }
            sp.Children.Add(wrap);
            sp.Children.Add(Ui.Text(string.Join("   ", g.Select(f => $"Free {Fmt.Range(f.Start, f.End)}")), muted: true, size: 12).Also(t => t.TextWrapping = TextWrapping.Wrap));
            grid.Children.Add(Ui.Card(sp, new Thickness(20, 16, 20, 12)).Also(c => c.Margin = new Thickness(0, 0, 16, 16)));
        }
        _results.Children.Add(grid);
    }
}

internal static class EventExtensions
{
    public static bool IsLinked(this CalendarEvent e) => e.App != null;
}
