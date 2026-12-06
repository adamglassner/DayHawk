using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>The reminder card in the bottom-right corner of the screen: each due event with Snooze, Open and Dismiss.
/// Stays on top without taking the keyboard away from what you're doing.</summary>
public sealed class ReminderWindow : Window
{
    private readonly StackPanel _list = new();
    private readonly TextBlock _heading = new() { FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _dismissAll;
    private List<CalendarEvent> _items = [];

    public ReminderWindow()
    {
        Title = "DayHawk reminder";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        Width = 400;
        SizeToContent = SizeToContent.Height;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13.5;
        UseLayoutRounding = true;
        SetResourceReference(ForegroundProperty, "Brush.Text");

        var card = new Border
        {
            CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 14, 18, 14), Margin = new Thickness(16), BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 5, Opacity = 0.3, Direction = 270 },
        };
        card.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
        card.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        var root = new StackPanel();
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        _dismissAll = new Button { Style = Ui.S("LinkButton"), Content = "Dismiss all", Visibility = Visibility.Collapsed };
        _dismissAll.Click += (_, _) => { foreach (var e in _items.ToList()) Reminders.Dismiss(e); };
        DockPanel.SetDock(_dismissAll, Dock.Right);
        head.Children.Add(_dismissAll);
        head.Children.Add(new Image { Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/dayhawk.png")), Width = 20, Height = 20, Margin = new Thickness(0, 0, 9, 0) }
            .Also(i => DockPanel.SetDock(i, Dock.Left)));
        head.Children.Add(_heading);
        root.Children.Add(head);
        root.Children.Add(_list);
        card.Child = root;
        Content = card;

        Loaded += (_, _) => { Place(); BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))); };
        SizeChanged += (_, _) => Place();
    }

    private void Place()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - 4;
        Top = area.Bottom - ActualHeight - 4;
    }

    public void Show(List<CalendarEvent> items)
    {
        _items = items;
        _heading.Text = items.Count == 1 ? "Reminder" : $"{items.Count} reminders";
        _dismissAll.Visibility = items.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        _list.Children.Clear();
        foreach (var e in items.Take(4)) _list.Children.Add(Item(e));
        if (items.Count > 4) _list.Children.Add(Ui.Text($"and {items.Count - 4} more", muted: true, size: 12));
        if (!IsVisible) Show();
    }

    private static string When(CalendarEvent e)
    {
        if (e.AllDay) return e.Start.Date == DateTime.Today ? "Today, all day" : $"{Dates.DayName(e.Start)}, all day";
        var mins = (int)Math.Round((e.Start - DateTime.Now).TotalMinutes);
        string rel = mins switch
        {
            > 1440 => Dates.DayName(e.Start),
            >= 60 => $"In {Fmt.Duration(TimeSpan.FromMinutes(mins))}",
            > 0 => $"In {mins} min",
            > -1 => "Now",
            _ => $"Started {Fmt.Duration(TimeSpan.FromMinutes(-mins))} ago",
        };
        return $"{rel} · {Fmt.Time(e.Start)}";
    }

    private FrameworkElement Item(CalendarEvent e)
    {
        var box = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 0, 0, 8) };
        box.SetResourceReference(Border.BackgroundProperty, "Brush.SurfaceAlt");
        var sp = new StackPanel();
        var top = new DockPanel();
        top.Children.Add(new Border { Width = 4, CornerRadius = new CornerRadius(2), Background = Ui.Hex(e.Color), Margin = new Thickness(0, 1, 10, 1) }.Also(b => DockPanel.SetDock(b, Dock.Left)));
        var texts = new StackPanel();
        texts.Children.Add(Ui.Text(e.Title, size: 14.5, weight: FontWeights.SemiBold));
        texts.Children.Add(Ui.Text(When(e), muted: true, size: 12.5));
        if (e.Location != null) texts.Children.Add(Ui.Text(e.Location, muted: true, size: 12.5));
        top.Children.Add(texts);
        sp.Children.Add(top);

        var buttons = new DockPanel { Margin = new Thickness(0, 10, 0, 0), LastChildFill = false };
        var snooze = new ComboBox { Width = 120, MinHeight = 32, Padding = new Thickness(10, 5, 28, 5), ToolTip = "Snooze" };
        foreach (var (label, minutes) in new[] { ("Snooze 5 min", 5), ("Snooze 10 min", 10), ("Snooze 15 min", 15), ("Snooze 30 min", 30), ("Snooze 1 hour", 60), ("Snooze 1 day", 1440) })
            snooze.Items.Add(new ComboBoxItem { Content = label, Tag = minutes });
        snooze.Items.Insert(0, new ComboBoxItem { Content = "Snooze…", Tag = 0, Visibility = Visibility.Collapsed });
        snooze.SelectedIndex = 0;
        snooze.SelectionChanged += (_, _) => { if (snooze.SelectedItem is ComboBoxItem { Tag: int m } && m > 0) Reminders.Snooze(e, TimeSpan.FromMinutes(m)); };
        DockPanel.SetDock(snooze, Dock.Left);
        buttons.Children.Add(snooze);
        var dismiss = new Button { Style = Ui.S("PrimaryButton"), Content = "Dismiss", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(8, 0, 0, 0) };
        dismiss.Click += (_, _) => Reminders.Dismiss(e);
        DockPanel.SetDock(dismiss, Dock.Right);
        buttons.Children.Add(dismiss);
        var open = new Button { Style = Ui.S("GhostButton"), Content = "Open", Padding = new Thickness(14, 6, 14, 6) };
        open.Click += (_, _) => { MainWindow.Instance?.BringToFront(); MainWindow.Instance?.OpenDay(e.Start, e); };
        DockPanel.SetDock(open, Dock.Right);
        buttons.Children.Add(open);
        sp.Children.Add(buttons);
        box.Child = sp;
        return box;
    }
}
