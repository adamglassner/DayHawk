using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>Search: finds events by title, place, notes or calendar name as you type. Upcoming ones first, then past.</summary>
public sealed class SearchView : UserControl
{
    public readonly TextBox Box = new() { FontSize = 16, Padding = new Thickness(40, 10, 12, 10) };
    private readonly StackPanel _results = new();
    private readonly TextBlock _count = new();
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(180) };

    /// <summary>The last search text, kept while DayHawk is open.</summary>
    public static string LastQuery { get; set; } = "";

    public int ResultCount { get; private set; }

    public SearchView()
    {
        var root = new StackPanel();
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 18) };
        var tile = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 16, 0) };
        tile.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
        tile.Child = Ui.Icon(Ic.Search, 24, "Brush.Accent").Also(i => i.HorizontalAlignment = HorizontalAlignment.Center);
        header.Children.Add(tile);
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock { Text = "Search", Style = Ui.S("PageTitle") });
        _count.Style = Ui.S("Muted");
        _count.FontSize = 14;
        _count.Margin = new Thickness(0, 4, 0, 0);
        titles.Children.Add(_count);
        header.Children.Add(titles);
        root.Children.Add(header);

        var boxGrid = new Grid { Margin = new Thickness(0, 0, 0, 18) };
        System.Windows.Automation.AutomationProperties.SetName(Box, "Search events");
        boxGrid.Children.Add(Box);
        boxGrid.Children.Add(Ui.Icon(Ic.Search, 16, "Brush.TextMuted").Also(i => { i.HorizontalAlignment = HorizontalAlignment.Left; i.Margin = new Thickness(14, 0, 0, 0); i.IsHitTestVisible = false; }));
        root.Children.Add(boxGrid);
        root.Children.Add(_results);
        Content = root;

        Box.Text = LastQuery;
        Box.TextChanged += (_, _) => { _debounce.Stop(); _debounce.Start(); };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Run(); };
        Loaded += (_, _) => { Box.Focus(); Box.SelectAll(); };
        Run();
    }

    public void Run()
    {
        LastQuery = Box.Text;
        _results.Children.Clear();
        var text = Box.Text.Trim();
        if (text.Length == 0)
        {
            ResultCount = 0;
            _count.Text = "Type a word from an event's title, place, notes or calendar.";
            return;
        }
        var hits = CalendarStore.Search(text);
        ResultCount = hits.Count;
        _count.Text = hits.Count == 0 ? $"Nothing found for \"{text}\"." : $"{Dates.Plural(hits.Count, "event")} found";
        var upcoming = hits.Where(e => e.End.Date >= DateTime.Today).ToList();
        var past = hits.Where(e => e.End.Date < DateTime.Today).ToList();
        void Group(string heading, List<CalendarEvent> list)
        {
            if (list.Count == 0) return;
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = heading, Style = Ui.S("SectionLabel") });
            foreach (var e in list.Take(100)) sp.Children.Add(EventParts.Row(e, showDay: true, onDay: e.Start.Date));
            _results.Children.Add(Ui.Card(sp, new Thickness(24, 16, 24, 16)).Also(c => c.Margin = new Thickness(0, 0, 0, 16)));
        }
        Group("UPCOMING", upcoming);
        Group("PAST", past);
    }
}
