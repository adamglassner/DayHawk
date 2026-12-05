using System.Windows;
using System.Windows.Controls;
using DayHawk.Models;

namespace DayHawk.Views;

public enum AgendaFilter { All, MyCalendars, LinkedApps }

/// <summary>Agenda: the next 30 days as one list grouped by day, filtered to everything, just your calendars or just
/// what linked apps bring in, with repeating events optionally hidden.</summary>
public sealed class AgendaView : UserControl
{
    public const int Days = 30;

    private readonly StackPanel _list = new();
    private readonly TextBlock _count = new();

    public AgendaFilter Filter { get; private set; } = AgendaFilter.All;
    public bool HideRepeating { get; private set; }

    /// <summary>For the self-test: how many events and day headings are listed.</summary>
    public int RowCount { get; private set; }
    public int DayCount { get; private set; }

    public AgendaView()
    {
        var root = new StackPanel();

        // Title
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 20) };
        var tile = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 16, 0) };
        tile.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
        tile.Child = Ui.Icon(Ic.Agenda, 24, "Brush.Accent").Also(i => i.HorizontalAlignment = HorizontalAlignment.Center);
        header.Children.Add(tile);
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock { Text = "Agenda", Style = Ui.S("PageTitle") });
        _count.Style = Ui.S("Muted");
        _count.FontSize = 14;
        _count.Margin = new Thickness(0, 4, 0, 0);
        titles.Children.Add(_count);
        header.Children.Add(titles);
        root.Children.Add(header);

        // Filters
        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        var repeat = new CheckBox { Content = "Hide repeating events", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 16, 0) };
        repeat.SetResourceReference(ForegroundProperty, "Brush.Text");
        repeat.Click += (_, _) => SetHideRepeating(repeat.IsChecked == true);
        right.Children.Add(repeat);
        right.Children.Add(Ui.SoonButton("Printing the agenda", Ic.Print, "Print"));
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        var chips = new WrapPanel();
        foreach (var (filter, label) in new[] { (AgendaFilter.All, "Everything"), (AgendaFilter.MyCalendars, "My calendars"), (AgendaFilter.LinkedApps, "From Bytehawk apps") })
        {
            var chip = new RadioButton { Style = Ui.S("ChipRadio"), Content = label, GroupName = "AgendaFilter", IsChecked = filter == Filter };
            chip.Checked += (_, _) => SetFilter(filter);
            chips.Children.Add(chip);
        }
        bar.Children.Add(chips);
        root.Children.Add(bar);

        root.Children.Add(Ui.Card(_list, new Thickness(24, 18, 24, 18)));
        Content = root;
        Build();
    }

    public void SetFilter(AgendaFilter filter)
    {
        Filter = filter;
        Build();
    }

    public void SetHideRepeating(bool hide)
    {
        HideRepeating = hide;
        Build();
    }

    /// <summary>The events the list shows for one day, after the filters.</summary>
    public List<CalendarEvent> EventsOn(DateTime day) => SampleData.On(day)
        .Where(e => Filter switch { AgendaFilter.MyCalendars => e.App == null, AgendaFilter.LinkedApps => e.App != null, _ => true })
        .Where(e => !HideRepeating || e.Repeat == null)
        .ToList();

    private void Build()
    {
        _list.Children.Clear();
        RowCount = 0;
        DayCount = 0;
        for (int i = 0; i < Days; i++)
        {
            var day = DateTime.Today.AddDays(i);
            var events = EventsOn(day);
            if (events.Count == 0) continue;
            if (DayCount > 0) _list.Children.Add(Ui.Separator(vertical: false).Also(s => s.Margin = new Thickness(0, 12, 0, 12)));
            DayCount++;

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var head = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 0, 0) };
            var big = new StackPanel { Orientation = Orientation.Horizontal };
            big.Children.Add(Ui.Text(day.Day.ToString(), size: 26, weight: FontWeights.Bold, brushKey: day == DateTime.Today ? "Brush.Accent" : "Brush.Text")
                .Also(t => t.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont")));
            big.Children.Add(Ui.Text(day.ToString("MMM"), muted: true, size: 13).Also(t => { t.Margin = new Thickness(6, 6, 0, 0); }));
            head.Children.Add(big);
            head.Children.Add(Ui.Text(SampleData.DayName(day) is "Today" or "Tomorrow" ? SampleData.DayName(day) : day.ToString("dddd"), muted: true, size: 12.5));
            grid.Children.Add(head.At(0));

            var rows = new StackPanel();
            foreach (var ev in events) { rows.Children.Add(EventParts.Row(ev, onDay: day)); RowCount++; }
            grid.Children.Add(rows.At(1));
            _list.Children.Add(grid);
        }
        if (RowCount == 0)
        {
            var empty = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 30, 0, 30) };
            empty.Children.Add(Ui.Icon(Ic.CalendarCheck, 26, "Brush.Accent").Also(i => i.HorizontalAlignment = HorizontalAlignment.Center));
            empty.Children.Add(Ui.Text("Nothing coming up", size: 15, weight: FontWeights.SemiBold).Also(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 8, 0, 2); }));
            empty.Children.Add(Ui.Text("Try another filter, or show more calendars in the sidebar.", muted: true).Also(t => t.HorizontalAlignment = HorizontalAlignment.Center));
            _list.Children.Add(empty);
        }
        _count.Text = $"Next {Days} days · {HomeView.Plural(RowCount, "event")} on {HomeView.Plural(DayCount, "day")}";
    }
}
