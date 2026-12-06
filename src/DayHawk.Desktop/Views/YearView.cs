using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>Year: twelve small months, with busier days shaded darker and birthdays and multi-day events marked.
/// Click a day to open it; click a month's name to open the month. Print makes a one-page wall planner.</summary>
public sealed class YearView : UserControl
{
    private readonly TextBlock _title = new();
    private readonly UniformGrid _months = new() { Columns = 4 };
    private readonly TextBlock _summary = new();
    public int Year { get; private set; }

    /// <summary>For the self-test: how many days had events.</summary>
    public int BusyDays { get; private set; }

    public YearView()
    {
        Year = (MainWindow.Instance?.SelectedDay ?? DateTime.Today).Year;
        Focusable = true;
        FocusVisualStyle = null;
        var root = new DockPanel { Margin = new Thickness(32, 26, 28, 24) };

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var print = new Button { Style = Ui.S("GhostButton"), Margin = new Thickness(0, 0, 14, 0), Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Icon(Ic.Print, 14).Also(i => i.Margin = new Thickness(0, 0, 7, 0)), new TextBlock { Text = "Print year", VerticalAlignment = VerticalAlignment.Center } } } };
        print.Click += (_, _) => Printing.Print(_months, $"DayHawk · {Year}");
        right.Children.Add(print);
        right.Children.Add(ViewChips.Make("year"));
        DockPanel.SetDock(right, Dock.Right);
        header.Children.Add(right);
        var nav = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var today = new Button { Style = Ui.S("GhostButton"), Content = "This year", Margin = new Thickness(0, 0, 10, 0) };
        today.Click += (_, _) => Show(DateTime.Today.Year);
        nav.Children.Add(today);
        nav.Children.Add(ViewChips.Nav(Ic.ChevronLeft, "Previous year (←)", () => Show(Year - 1)));
        nav.Children.Add(ViewChips.Nav(Ic.ChevronRight, "Next year (→)", () => Show(Year + 1)));
        _title.Style = Ui.S("PageTitle");
        _title.Margin = new Thickness(16, 0, 0, 0);
        nav.Children.Add(_title);
        header.Children.Add(nav);
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        _summary.Style = Ui.S("Muted");
        _summary.Margin = new Thickness(2, -8, 0, 14);
        DockPanel.SetDock(_summary, Dock.Top);
        root.Children.Add(_summary);

        root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = _months });
        Content = root;
        SizeChanged += (_, e) => _months.Columns = e.NewSize.Width > 1350 ? 4 : e.NewSize.Width > 900 ? 3 : 2;
        Show(Year);
        Loaded += (_, _) =>
        {
            Focus();
            // Bring this month into view.
            if (Year == DateTime.Today.Year && _months.Children.Count >= DateTime.Today.Month)
                Dispatcher.BeginInvoke(() => (_months.Children[DateTime.Today.Month - 1] as FrameworkElement)?.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
        };
    }

    public void Show(int year)
    {
        Year = Math.Clamp(year, 1900, 9000);
        _title.Text = Year.ToString();
        _months.Children.Clear();
        var start = new DateTime(Year, 1, 1);
        var events = CalendarStore.Between(start, start.AddYears(1));
        var counts = new Dictionary<DateTime, int>();
        foreach (var e in events)
            for (var d = e.Start.Date; d <= (e.AllDay ? e.End.Date : (e.End > e.Start ? e.End.AddTicks(-1).Date : e.Start.Date)) && d < start.AddYears(1); d = d.AddDays(1))
                if (d.Year == Year) counts[d] = counts.GetValueOrDefault(d) + 1;
        BusyDays = counts.Count;
        int max = counts.Count == 0 ? 1 : Math.Max(3, counts.Values.OrderByDescending(v => v).Skip(counts.Count / 20).FirstOrDefault());
        _summary.Text = $"{Dates.Plural(events.Count, "event")} · {Dates.Plural(BusyDays, "busy day")}";
        for (int m = 1; m <= 12; m++) _months.Children.Add(Month(new DateTime(Year, m, 1), counts, max));
    }

    private static FrameworkElement Month(DateTime month, Dictionary<DateTime, int> counts, int max)
    {
        var sp = new StackPanel();
        var name = new Button { Style = Ui.S("BaseButton"), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(-6, 0, 0, 8), ToolTip = "Open this month" };
        bool thisMonth = month.Year == DateTime.Today.Year && month.Month == DateTime.Today.Month;
        name.Content = Ui.Text(month.ToString("MMMM"), size: 15, weight: FontWeights.SemiBold, brushKey: thisMonth ? "Brush.Accent" : "Brush.Text");
        name.Click += (_, _) => MainWindow.Instance?.OpenDay(thisMonth ? DateTime.Today : month);
        sp.Children.Add(name);

        var grid = new UniformGrid { Columns = 7 };
        foreach (var d in Dates.WeekDays)
            grid.Children.Add(Ui.Text(d.ToString()[..1], muted: true, size: 10.5, weight: FontWeights.SemiBold).Also(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 0, 0, 4); }));
        var first = Dates.GridStart(month);
        var accent = (Color)ColorConverter.ConvertFromString(App.IsDark ? "#FF7A62" : "#D8412F");
        for (int i = 0; i < 42; i++)
        {
            var day = first.AddDays(i);
            bool inMonth = day.Month == month.Month;
            if (!inMonth) { grid.Children.Add(new Border { Height = 26 }); continue; }
            int n = counts.GetValueOrDefault(day);
            bool isToday = day == DateTime.Today;
            var cell = new Border { Height = 26, Width = 26, CornerRadius = new CornerRadius(7), Margin = new Thickness(1), Cursor = Cursors.Hand };
            if (isToday) cell.SetResourceReference(Border.BackgroundProperty, "Brush.Accent");
            else if (n > 0)
            {
                double level = Math.Min(1, (double)n / max);
                cell.Background = new SolidColorBrush(Color.FromArgb((byte)(40 + 150 * level), accent.R, accent.G, accent.B));
            }
            var text = Ui.Text(day.Day.ToString(), size: 11.5, weight: isToday || n > 0 ? FontWeights.SemiBold : FontWeights.Normal,
                brushKey: isToday ? "Brush.AccentText" : n > 0 && (double)n / max > 0.55 ? "Brush.AccentText" : "Brush.Text");
            text.HorizontalAlignment = HorizontalAlignment.Center;
            cell.Child = text;
            cell.ToolTip = $"{day:dddd, MMMM d}: " + (n == 0 ? "nothing planned" : Dates.Plural(n, "event"));
            cell.MouseLeftButtonUp += (_, _) => MainWindow.Instance?.OpenDay(day);
            System.Windows.Automation.AutomationProperties.SetName(cell, day.ToString("MMMM d"));
            grid.Children.Add(cell);
        }
        sp.Children.Add(grid);
        var card = Ui.Card(sp, new Thickness(18, 14, 18, 14));
        card.Margin = new Thickness(0, 0, 16, 16);
        return card;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.None)
        {
            if (e.Key == Key.Left) { Show(Year - 1); e.Handled = true; }
            else if (e.Key == Key.Right) { Show(Year + 1); e.Handled = true; }
        }
        base.OnPreviewKeyDown(e);
    }
}

/// <summary>Prints part of a page (Month, Year, Agenda) scaled to fit one sheet, with a title.</summary>
public static class Printing
{
    public static void Print(FrameworkElement what, string title)
    {
        var dlg = new PrintDialog();
        if (dlg.ShowDialog() != true) return;
        try
        {
            double pw = dlg.PrintableAreaWidth, ph = dlg.PrintableAreaHeight;
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Max(1, what.ActualWidth * 2), (int)Math.Max(1, what.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
            bmp.Render(what);
            var page = new Grid { Width = pw, Height = ph, Background = Brushes.White };
            var sp = new StackPanel { Margin = new Thickness(36) };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, Margin = new Thickness(0, 0, 0, 12), FontFamily = new FontFamily("Segoe UI") });
            sp.Children.Add(new Image { Source = bmp, Stretch = Stretch.Uniform, MaxWidth = pw - 72, MaxHeight = ph - 120 });
            page.Children.Add(sp);
            page.Measure(new Size(pw, ph));
            page.Arrange(new Rect(0, 0, pw, ph));
            page.UpdateLayout();
            dlg.PrintVisual(page, title);
        }
        catch (Exception ex)
        {
            HawkDialog.Info("Couldn't print", ex.Message, Ic.Print);
        }
    }
}
