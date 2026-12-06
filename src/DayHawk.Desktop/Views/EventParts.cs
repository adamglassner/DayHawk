using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>Pieces shared by Home, Month and Agenda: event rows, linked-app badges and the mini month.</summary>
public static class EventParts
{
    /// <summary>A small rounded label naming the Bytehawk app an item came from, in that app's color.</summary>
    public static Border AppBadge(LinkedApp app, double size = 11)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock { Text = app.Glyph, Style = Ui.S("Icon"), FontSize = size, Foreground = Ui.Hex(app.Color), Margin = new Thickness(0, 0, 5, 0) });
        row.Children.Add(new TextBlock { Text = app.Name, FontSize = size, FontWeight = FontWeights.SemiBold, Foreground = Ui.Hex(app.Color), VerticalAlignment = VerticalAlignment.Center });
        var tint = (Color)ColorConverter.ConvertFromString(app.Color);
        return new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(7, 2, 8, 2),
            Background = new SolidColorBrush(Color.FromArgb(34, tint.R, tint.G, tint.B)),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = row,
            ToolTip = $"Linked from {app.Name}",
        };
    }

    /// <summary>A clickable event row: colored bar, title, time (and day), where, and the app it came from.</summary>
    public static Button Row(CalendarEvent ev, bool showDay = false, DateTime? onDay = null, bool compact = false, Action<CalendarEvent>? onClick = null, bool selected = false)
    {
        var b = new Button
        {
            Style = Ui.S("BaseButton"), HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(10, compact ? 6 : 8, 10, compact ? 6 : 8), Margin = new Thickness(-10, 0, -10, 0),
            ToolTip = "Open on the Month page",
        };
        var row = new DockPanel();
        row.Children.Add(new Border { Width = 4, CornerRadius = new CornerRadius(2), Background = Ui.Hex(ev.Color), Margin = new Thickness(0, 1, 12, 1) }
            .Also(x => DockPanel.SetDock(x, Dock.Left)));

        // Time column
        var time = new StackPanel { Width = compact ? 74 : 92, VerticalAlignment = VerticalAlignment.Top };
        if (showDay) time.Children.Add(Ui.Text(Dates.DayName(ev.Start), size: 12, weight: FontWeights.SemiBold));
        time.Children.Add(Ui.Text(ev.AllDay ? "All day" : EventTime(ev, onDay), muted: !showDay, size: 12));
        DockPanel.SetDock(time, Dock.Left);
        row.Children.Add(time);

        if (ev.App is LinkedApp app && !compact)
            row.Children.Add(AppBadge(app).Also(x => { x.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(x, Dock.Right); }));

        var texts = new StackPanel();
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        if (ev.Glyph != null)
            titleRow.Children.Add(Ui.Icon(ev.Icon, 13).Also(i => { i.Foreground = Ui.Hex(ev.Color); i.Margin = new Thickness(0, 0, 7, 0); }));
        var title = Ui.Text(ev.Title, size: 13.5, weight: FontWeights.SemiBold);
        if (ev.IsDone) { title.TextDecorations = TextDecorations.Strikethrough; title.Opacity = 0.6; }
        titleRow.Children.Add(title);
        if (ev.IsOverdue) titleRow.Children.Add(Ui.Text("Overdue", size: 11.5, weight: FontWeights.SemiBold, brushKey: "Brush.Danger").Also(t => t.Margin = new Thickness(8, 0, 0, 0)));
        texts.Children.Add(titleRow);
        string sub = ev.Location ?? ev.Calendar.Name;
        if (ev.Repeat != null && !compact) sub += "  ·  " + ev.Repeat;
        texts.Children.Add(Ui.Text(sub, muted: true, size: 12).Also(t => t.Margin = new Thickness(0, 2, 0, 0)));
        row.Children.Add(texts);

        b.Content = row;
        if (selected) b.SetResourceReference(Control.BackgroundProperty, "Brush.RowSelected");
        b.ContextMenu = Menu(ev);
        if (onClick != null) { b.ToolTip = "Show details"; b.Click += (_, _) => onClick(ev); }
        else b.Click += (_, _) => MainWindow.Instance?.OpenDay(onDay ?? ev.Start, ev);
        System.Windows.Automation.AutomationProperties.SetName(b, ev.Title);
        return b;
    }

    /// <summary>Right-click menu for an event: Open, Edit, Duplicate, Delete (Open only for read-only items).</summary>
    public static ContextMenu Menu(CalendarEvent e)
    {
        var menu = new ContextMenu();
        MenuItem Item(string header, string glyph, Action click)
        {
            var mi = new MenuItem { Header = header, Icon = Ui.Icon(glyph, 14) };
            mi.Click += (_, _) => click();
            menu.Items.Add(mi);
            return mi;
        }
        Item("Show on Month", Ic.Month, () => MainWindow.Instance?.OpenDay(e.Start, e));
        if (e.ReadOnly)
        {
            Item("Details", Ic.Info, () => EventInfoDialog.Show(e));
            return menu;
        }
        Item("Edit…", Ic.CalendarClock, () => EventDialog.Edit(e));
        Item("Duplicate", Ic.Add, () => Duplicate(e));
        menu.Items.Add(new Separator());
        Item("Delete", Ic.Delete, () => EventDialog.Delete(e));
        return menu;
    }

    /// <summary>Opens a copy of an event (as a one-off) in the editor.</summary>
    public static void Duplicate(CalendarEvent e)
    {
        var copy = e.Item.Copy();
        copy.Start = e.Start;
        copy.End = e.End;
        copy.Repeat = null;
        copy.Skipped = [];
        copy.IsSample = false;
        copy.Title += " (copy)";
        EventDialog.New(copy);
    }

    /// <summary>The hover text for an event: title, when, where, calendar, repeat.</summary>
    public static string Tip(CalendarEvent e) =>
        $"{e.Title}\n{e.Start:ddd, MMM d} · {e.TimeText}" + (e.Location != null ? $"\n{e.Location}" : "") +
        $"\n{e.Calendar.Name}" + (e.Repeat != null ? $"\n{e.Repeat}" : "") + (e.App != null ? $"\nFrom {e.App.Name}" : "");

    /// <summary>Start time, or "Until 3:00 PM" / "Continues" on the later days of an event that runs past midnight.</summary>
    public static string EventTime(CalendarEvent ev, DateTime? onDay)
    {
        if (onDay is DateTime d && ev.Start.Date < d.Date)
            return ev.End.Date == d.Date ? "Until " + CalendarEvent.Time(ev.End) : "Continues";
        return CalendarEvent.Time(ev.Start);
    }

    /// <summary>A small month calendar. Days with events get a dot; clicking a day opens it on the Month page.</summary>
    public static FrameworkElement MiniMonth(DateTime month, DateTime? selected = null)
    {
        var sp = new StackPanel();
        var days = new UniformGrid { Columns = 7 };
        foreach (var name in Dates.WeekDays.Select(d => d.ToString()[..1]))
            days.Children.Add(Ui.Text(name, muted: true, size: 11, weight: FontWeights.SemiBold).Also(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 0, 0, 6); }));
        var start = Dates.GridStart(month);
        for (int i = 0; i < 42; i++)
        {
            var day = start.AddDays(i);
            bool inMonth = day.Month == month.Month;
            bool isToday = day == DateTime.Today;
            bool isSelected = selected is DateTime s && s.Date == day;
            int count = CalendarStore.On(day).Count;

            var cell = new Grid { Height = 30 };
            var circle = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), HorizontalAlignment = HorizontalAlignment.Center };
            if (isToday) circle.SetResourceReference(Border.BackgroundProperty, "Brush.Accent");
            else if (isSelected) circle.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
            cell.Children.Add(circle);
            var num = Ui.Text(day.Day.ToString(), size: 12, weight: isToday || isSelected ? FontWeights.SemiBold : FontWeights.Normal,
                brushKey: isToday ? "Brush.AccentText" : inMonth ? "Brush.Text" : "Brush.TextMuted");
            num.HorizontalAlignment = HorizontalAlignment.Center;
            if (!inMonth) num.Opacity = 0.55;
            cell.Children.Add(num);
            if (count > 0 && !isToday)
            {
                var dot = new Border { Width = 4, Height = 4, CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 1) };
                dot.SetResourceReference(Border.BackgroundProperty, "Brush.Accent");
                cell.Children.Add(dot);
            }
            var b = new Button { Style = Ui.S("BaseButton"), Padding = new Thickness(0), Content = cell, ToolTip = $"{day:dddd, MMMM d}: {(count == 0 ? "nothing planned" : count == 1 ? "1 event" : $"{count} events")}" };
            System.Windows.Automation.AutomationProperties.SetName(b, day.ToString("MMMM d"));
            b.Click += (_, _) => MainWindow.Instance?.OpenDay(day);
            days.Children.Add(b);
        }
        sp.Children.Add(days);
        return sp;
    }
}
