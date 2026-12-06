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
        lower.Children.Add((CalendarStore.Items.Count == 0 ? Welcome() : CalendarStore.Linked.Count > 0 ? FromApps() : LinkPrompt()).At(0));
        lower.Children.Add((CalendarStore.Linked.Count > 0 ? Overdue() : ThisWeek()).At(2));
        root.Children.Add(lower);

        Content = root;
    }

    private static FrameworkElement Hero()
    {
        var hero = new Border { CornerRadius = new CornerRadius(18), Padding = new Thickness(30, 26, 30, 26), Margin = new Thickness(0, 0, 0, 22) };
        hero.SetResourceReference(Border.BackgroundProperty, "Brush.Hero");
        var dock = new DockPanel();

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        actions.Children.Add(HeroAction(Ic.CalendarAdd, "New event", () => MonthView.NewOn(DateTime.Today)));
        actions.Children.Add(HeroAction(Ic.Calendar, "New calendar", () => CalendarDialog.New()));
        actions.Children.Add(HeroAction(Ic.CalendarLink, "Link an app", () => MainWindow.Instance?.GoTo("linked")));
        actions.Children.Add(HeroAction(Ic.Import, "Import .ics", SettingsView.ImportIcs));
        DockPanel.SetDock(actions, Dock.Right);
        dock.Children.Add(actions);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        int hour = DateTime.Now.Hour;
        string greeting = hour < 12 ? "Good morning" : hour < 17 ? "Good afternoon" : "Good evening";
        var title = new TextBlock { Text = greeting, FontSize = 27, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
        title.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        title.SetResourceReference(TextBlock.ForegroundProperty, "Brush.HeroText");
        text.Children.Add(title);
        var today = CalendarStore.On(DateTime.Today);
        int events = today.Count(e => e.App == null);
        int due = today.Count(e => e.App != null);
        int linked = CalendarStore.Linked.Count(c => c.IsVisible);
        text.Children.Add(Ui.Text($"{DateTime.Now:dddd, MMMM d}", size: 14, brushKey: "Brush.HeroMuted").Also(t => t.Margin = new Thickness(0, 6, 0, 0)));
        text.Children.Add(Ui.Text($"{Plural(events, "event")} today" + (linked > 0 ? $" · {Plural(due, "item")} from linked apps" : "") + (NextUp() is CalendarEvent next ? $" · next: {next.Title} at {Fmt.Time(next.Start)}" : ""),
            size: 13, brushKey: "Brush.HeroMuted").Also(t => { t.Margin = new Thickness(0, 3, 0, 0); t.TextWrapping = TextWrapping.Wrap; }));
        dock.Children.Add(text);
        hero.Child = dock;
        return hero;
    }

    /// <summary>The next timed event today that hasn't started.</summary>
    private static CalendarEvent? NextUp() => CalendarStore.On(DateTime.Today).FirstOrDefault(e => !e.AllDay && e.Start > DateTime.Now);

    private static Button BigAction(string glyph, string title, string sub, Action onClick)
    {
        var b = new Button { Style = Ui.S("CardButton"), Margin = new Thickness(0, 0, 12, 12), Padding = new Thickness(16, 14, 16, 14), HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var row = new DockPanel();
        row.Children.Add(Ui.Icon(glyph, 20, "Brush.Accent").Also(i => { i.Margin = new Thickness(0, 0, 14, 0); DockPanel.SetDock(i, Dock.Left); }));
        var texts = new StackPanel();
        texts.Children.Add(Ui.Text(title, size: 14, weight: FontWeights.SemiBold));
        texts.Children.Add(Ui.Wrap(sub, muted: true, size: 12));
        row.Children.Add(texts);
        b.Content = row;
        b.Click += (_, _) => onClick();
        System.Windows.Automation.AutomationProperties.SetName(b, title);
        return b;
    }

    /// <summary>Shown while the calendar is empty: ways to get started.</summary>
    private static FrameworkElement Welcome()
    {
        var sp = new StackPanel();
        sp.Children.Add(Ui.CardHeader(Ic.Sparkle, "Welcome to DayHawk"));
        sp.Children.Add(Ui.Wrap("Your calendar is empty. Add your first event, bring events in from another calendar, or try DayHawk with some sample events (you can remove them again in Settings).", muted: true, lineHeight: 20).Also(t => t.Margin = new Thickness(0, 0, 0, 14)));
        var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, -12, -12) };
        grid.Children.Add(BigAction(Ic.CalendarAdd, "Add an event", "Or double-click any day on the Month page.", () => MonthView.NewOn(DateTime.Today)));
        grid.Children.Add(BigAction(Ic.Import, "Import an .ics file", "From Google Calendar, Outlook or Apple Calendar.", SettingsView.ImportIcs));
        grid.Children.Add(BigAction(Ic.Globe, "Subscribe to a calendar", "Holidays, sports, school, or your Google Calendar's iCal address.", () => CalendarDialog.Subscribe()));
        grid.Children.Add(BigAction(Ic.Sparkle, "Load sample events", "See what a busy month looks like.", CalendarStore.LoadSamples));
        sp.Children.Add(grid);
        return Ui.Card(sp);
    }

    /// <summary>Shown when no Bytehawk app is linked yet.</summary>
    private static FrameworkElement LinkPrompt()
    {
        var sp = new StackPanel();
        sp.Children.Add(Ui.CardHeader(Ic.CalendarLink, "Your Bytehawk apps, on one calendar", "SOON"));
        sp.Children.Add(Ui.Wrap("Soon DayHawk can show TaskHawk due dates, PlanHawk milestones, LedgerHawk bills, GuardHawk inspections and more, in their own colors, kept in sync both ways. Preview how it'll look with sample dates.", muted: true, lineHeight: 20).Also(t => t.Margin = new Thickness(0, 0, 0, 14)));
        var row = new WrapPanel();
        var preview = new Button { Style = Ui.S("PrimaryButton"), Content = "Preview with sample dates", Margin = new Thickness(0, 0, 8, 0) };
        preview.Click += (_, _) => { App.Settings.ShowLinkedSamples = true; App.Settings.Save(); CalendarStore.RefreshLinked(); };
        var open = new Button { Style = Ui.S("GhostButton"), Content = "Linked apps" };
        open.Click += (_, _) => MainWindow.Instance?.GoTo("linked");
        row.Children.Add(preview);
        row.Children.Add(open);
        sp.Children.Add(row);
        return Ui.Card(sp);
    }

    /// <summary>This week in numbers.</summary>
    private static FrameworkElement ThisWeek()
    {
        var sp = new StackPanel();
        sp.Children.Add(Ui.CardHeader(Ic.Week, "This week"));
        var start = Dates.WeekStart(DateTime.Today);
        var days = Enumerable.Range(0, 7).Select(i => start.AddDays(i)).ToList();
        int total = CalendarStore.Between(start, start.AddDays(7)).Count;
        var busiest = days.OrderByDescending(d => CalendarStore.On(d).Count(e => !e.AllDay)).First();
        int busiestCount = CalendarStore.On(busiest).Count(e => !e.AllDay);
        var free = days.Where(d => d >= DateTime.Today && !CalendarStore.On(d).Any(e => !e.AllDay && e.End.TimeOfDay > TimeSpan.FromHours(17) || (!e.AllDay && e.End.Date > d))).ToList();
        void Stat(string big, string label)
        {
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            row.Children.Add(new TextBlock { Text = big, Style = Ui.S("BigNumber"), FontSize = 24 });
            row.Children.Add(Ui.Text(label, muted: true, size: 12));
            sp.Children.Add(row);
        }
        Stat(total.ToString(), total == 1 ? "event this week" : "events this week");
        Stat(busiestCount == 0 ? "—" : busiest.ToString("dddd"), busiestCount == 0 ? "no busy days" : $"busiest day ({Plural(busiestCount, "event")})");
        Stat(free.Count.ToString(), free.Count == 1 ? "free evening left" : "free evenings left");
        return Ui.Card(sp);
    }

    public static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";

    private static Button HeroAction(string glyph, string label, Action onClick)
    {
        var b = new Button { Style = Ui.S("BaseButton"), Width = 94, Padding = new Thickness(6, 12, 6, 10), Margin = new Thickness(8, 0, 0, 0) };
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
        var list = CalendarStore.On(DateTime.Today);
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
        var list = CalendarStore.Between(DateTime.Today.AddDays(1), DateTime.Today.AddDays(8))
            .Where(e => e.Repeat == null)
            .OrderBy(e => e.Start).Take(7).ToList();
        if (list.Count == 0) sp.Children.Add(Empty("Nothing else this week."));
        foreach (var ev in list) sp.Children.Add(EventParts.Row(ev, showDay: true, compact: true));
        return Ui.Card(sp);
    }

    private static FrameworkElement MiniMonthCard()
    {
        var sp = new StackPanel();
        sp.Children.Add(Ui.CardHeader(Ic.Month, DateTime.Today.ToString("MMM yyyy"), null, new Button { Style = Ui.S("LinkButton"), Content = "Month" }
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
        var groups = CalendarStore.Between(DateTime.Today, end.AddDays(1))
            .Where(e => e.App != null)
            .GroupBy(e => e.App!)
            .OrderBy(g => Array.IndexOf(LinkedApps.All, g.Key))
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
                row.Children.Add(Ui.Text(Dates.DayName(ev.Start) + (ev.AllDay ? "" : " · " + CalendarEvent.Time(ev.Start)), muted: true, size: 11.5));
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
        var list = CalendarStore.Overdue.Take(5).ToList();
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
