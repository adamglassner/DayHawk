using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>Home: greeting with quick actions, today's events, the next few days, a mini month, what linked apps have
/// due and anything overdue. Uses the sample calendars.</summary>
public sealed class HomeView : UserControl
{
    public HomeView()
    {
        var root = new StackPanel();
        root.Children.Add(Hero());

        var top = new Grid { Margin = new Thickness(0, 0, 0, 18) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.85, GridUnitType.Star) });
        top.Children.Add(Today().At(0));
        top.Children.Add(ComingUp().At(2));
        top.Children.Add(MiniMonthCard().At(4));
        root.Children.Add(top);

        var lower = new Grid();
        lower.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.3, GridUnitType.Star) });
        lower.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        lower.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.85, GridUnitType.Star) });
        lower.Children.Add(FromApps().At(0));
        lower.Children.Add(Overdue().At(2));
        root.Children.Add(lower);

        Content = root;
    }

    private static FrameworkElement Hero()
    {
        var hero = new Border { CornerRadius = new CornerRadius(18), Padding = new Thickness(30, 26, 30, 26), Margin = new Thickness(0, 0, 0, 22) };
        hero.SetResourceReference(Border.BackgroundProperty, "Brush.Hero");
        var dock = new DockPanel();

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        actions.Children.Add(HeroAction(Ic.CalendarAdd, "New event", () => Toaster.Soon("Adding events")));
        actions.Children.Add(HeroAction(Ic.Calendar, "New calendar", () => Toaster.Soon("New calendars")));
        actions.Children.Add(HeroAction(Ic.CalendarLink, "Link an app", () => MainWindow.Instance?.GoTo("linked")));
        actions.Children.Add(HeroAction(Ic.Import, "Import .ics", () => Toaster.Soon("Importing .ics calendars")));
        DockPanel.SetDock(actions, Dock.Right);
        dock.Children.Add(actions);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        int hour = DateTime.Now.Hour;
        string greeting = hour < 12 ? "Good morning" : hour < 17 ? "Good afternoon" : "Good evening";
        var title = new TextBlock { Text = greeting, FontSize = 30, FontWeight = FontWeights.Bold };
        title.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        title.SetResourceReference(TextBlock.ForegroundProperty, "Brush.HeroText");
        text.Children.Add(title);
        var today = SampleData.On(DateTime.Today);
        int events = today.Count(e => e.App == null);
        int due = today.Count(e => e.App != null);
        int linked = SampleData.LinkedCalendars.Count(c => c.IsVisible);
        text.Children.Add(Ui.Text($"{DateTime.Now:dddd, MMMM d}", size: 14, brushKey: "Brush.HeroMuted").Also(t => t.Margin = new Thickness(0, 6, 0, 0)));
        text.Children.Add(Ui.Text($"{Plural(events, "event")} today · {Plural(due, "item")} from linked apps · {Plural(linked, "app calendar")} showing",
            size: 13, brushKey: "Brush.HeroMuted").Also(t => { t.Margin = new Thickness(0, 3, 0, 0); t.TextWrapping = TextWrapping.Wrap; }));
        dock.Children.Add(text);
        hero.Child = dock;
        return hero;
    }

    public static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";

    private static Button HeroAction(string glyph, string label, Action onClick)
    {
        var b = new Button { Style = Ui.S("BaseButton"), Width = 104, Padding = new Thickness(8, 12, 8, 10), Margin = new Thickness(8, 0, 0, 0) };
        b.SetResourceReference(BackgroundProperty, "Brush.SidebarCard");
        var sp = new StackPanel();
        sp.Children.Add(Ui.Icon(glyph, 22, "Brush.Highlight").Also(i => i.HorizontalAlignment = HorizontalAlignment.Center));
        sp.Children.Add(Ui.Text(label, size: 12.5, brushKey: "Brush.HeroText").Also(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 7, 0, 0); }));
        b.Content = sp;
        b.Click += (_, _) => onClick();
        System.Windows.Automation.AutomationProperties.SetName(b, label);
        return b;
    }

    private static FrameworkElement Empty(string text) => Ui.Text(text, muted: true, size: 13).Also(t => t.Margin = new Thickness(0, 6, 0, 6));

    private static FrameworkElement Today()
    {
        var sp = new StackPanel();
        sp.Children.Add(Ui.CardHeader(Ic.Today, "Today", null, new Button { Style = Ui.S("LinkButton"), Content = "Open day" }
            .Also(b => b.Click += (_, _) => MainWindow.Instance?.OpenDay(DateTime.Today))));
        var list = SampleData.On(DateTime.Today);
        if (list.Count == 0) sp.Children.Add(Empty("Nothing planned today."));
        foreach (var ev in list.Take(7)) sp.Children.Add(EventParts.Row(ev, onDay: DateTime.Today, compact: true));
        if (list.Count > 7) sp.Children.Add(Ui.Text($"and {list.Count - 7} more", muted: true, size: 12).Also(t => t.Margin = new Thickness(0, 6, 0, 0)));
        return Ui.Card(sp);
    }

    private static FrameworkElement ComingUp()
    {
        var sp = new StackPanel();
        sp.Children.Add(Ui.CardHeader(Ic.Agenda, "Next 7 days", null, new Button { Style = Ui.S("LinkButton"), Content = "Agenda" }
            .Also(b => b.Click += (_, _) => MainWindow.Instance?.GoTo("agenda"))));
        // Skip the repeating events so the one-offs stand out.
        var list = SampleData.Visible
            .Where(e => e.Start.Date > DateTime.Today && e.Start.Date <= DateTime.Today.AddDays(7) && e.Repeat == null)
            .OrderBy(e => e.Start).Take(7).ToList();
        if (list.Count == 0) sp.Children.Add(Empty("Nothing else this week."));
        foreach (var ev in list) sp.Children.Add(EventParts.Row(ev, showDay: true, compact: true));
        return Ui.Card(sp);
    }

    private static FrameworkElement MiniMonthCard()
    {
        var sp = new StackPanel();
        sp.Children.Add(Ui.CardHeader(Ic.Month, DateTime.Today.ToString("MMMM yyyy"), null, new Button { Style = Ui.S("LinkButton"), Content = "Month" }
            .Also(b => b.Click += (_, _) => MainWindow.Instance?.GoTo("month"))));
        sp.Children.Add(EventParts.MiniMonth(DateTime.Today));
        return Ui.Card(sp);
    }

    /// <summary>Linked-app items in the next two weeks, one column per app that has any.</summary>
    private static FrameworkElement FromApps()
    {
        var sp = new StackPanel();
        sp.Children.Add(Ui.CardHeader(Ic.CalendarLink, "From your Bytehawk apps", "PREVIEW", new Button { Style = Ui.S("LinkButton"), Content = "Linked apps" }
            .Also(b => b.Click += (_, _) => MainWindow.Instance?.GoTo("linked"))));
        var end = DateTime.Today.AddDays(14);
        var groups = SampleData.Visible
            .Where(e => e.App != null && e.Start.Date >= DateTime.Today && e.Start.Date <= end)
            .GroupBy(e => e.App!)
            .OrderBy(g => Array.IndexOf(SampleData.Apps, g.Key))
            .ToList();
        if (groups.Count == 0)
        {
            sp.Children.Add(Empty("Nothing due in the next two weeks. Show a linked app's calendar in the sidebar to see its dates here."));
            return Ui.Card(sp);
        }
        var grid = new UniformGrid { Columns = Math.Min(4, groups.Count), Margin = new Thickness(0, 0, -16, 0) };
        foreach (var g in groups)
        {
            var col = new StackPanel { Margin = new Thickness(0, 0, 16, 12) };
            col.Children.Add(EventParts.AppBadge(g.Key, 12).Also(x => x.Margin = new Thickness(0, 0, 0, 6)));
            foreach (var ev in g.OrderBy(e => e.Start).Take(3))
            {
                var b = new Button { Style = Ui.S("BaseButton"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(-8, 0, -8, 0) };
                var row = new StackPanel();
                row.Children.Add(Ui.Text(ev.Title, size: 13));
                row.Children.Add(Ui.Text(SampleData.DayName(ev.Start) + (ev.AllDay ? "" : " · " + CalendarEvent.Time(ev.Start)), muted: true, size: 11.5));
                b.Content = row;
                b.ToolTip = ev.Notes ?? ev.Title;
                b.Click += (_, _) => MainWindow.Instance?.OpenDay(ev.Start, ev);
                System.Windows.Automation.AutomationProperties.SetName(b, ev.Title);
                col.Children.Add(b);
            }
            int more = g.Count() - 3;
            if (more > 0) col.Children.Add(Ui.Text($"and {more} more", muted: true, size: 11.5).Also(t => t.Margin = new Thickness(0, 4, 0, 0)));
            grid.Children.Add(col);
        }
        sp.Children.Add(grid);
        return Ui.Card(sp);
    }

    private static FrameworkElement Overdue()
    {
        var sp = new StackPanel();
        sp.Children.Add(Ui.CardHeader(Ic.Warning, "Overdue"));
        var list = SampleData.Overdue.Take(5).ToList();
        if (list.Count == 0) sp.Children.Add(Empty("Nothing overdue."));
        foreach (var ev in list)
        {
            var b = new Button { Style = Ui.S("BaseButton"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(-10, 0, -10, 0) };
            var row = new DockPanel();
            row.Children.Add(Ui.Icon(ev.Icon, 15, "Brush.Danger").Also(i => { i.Margin = new Thickness(0, 0, 11, 0); DockPanel.SetDock(i, Dock.Left); }));
            var texts = new StackPanel();
            texts.Children.Add(Ui.Text(ev.Title, size: 13.5));
            int ago = (DateTime.Today - ev.End.Date).Days;
            texts.Children.Add(Ui.Text($"{ev.App!.Name} · due {(ago == 1 ? "yesterday" : $"{ago} days ago")}", muted: true, size: 11.5));
            row.Children.Add(texts);
            b.Content = row;
            b.Click += (_, _) => MainWindow.Instance?.OpenDay(ev.End, ev);
            System.Windows.Automation.AutomationProperties.SetName(b, ev.Title);
            sp.Children.Add(b);
        }
        if (list.Count > 0)
            sp.Children.Add(Ui.Wrap("Items from TaskHawk, GuardHawk and other linked apps stay here until they're done in their app.", muted: true, size: 12, lineHeight: 17).Also(w => w.Margin = new Thickness(0, 8, 0, 0)));
        return Ui.Card(sp);
    }
}
