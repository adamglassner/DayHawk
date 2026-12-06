using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>
/// Day and Week: hours down the side, one column per day, all-day events along the top. Click or drag in an empty
/// spot to add an event there; drag an event to move it (to another day too), drag its bottom edge to change when it
/// ends. A red line marks the current time. Ctrl+scroll (or the − / + buttons) zooms.
/// </summary>
public sealed class TimelineView : UserControl
{
    public enum Mode { Day, Week }

    private const double Gutter = 64;
    private const int Snap = 15;

    public Mode ViewMode { get; }
    /// <summary>The day the view is built around (Day: that day; Week: any day in the week).</summary>
    public DateTime Anchor { get; private set; }
    public List<DateTime> Days { get; private set; } = [];

    private readonly TextBlock _title = new();
    private readonly Grid _headers = new();
    private readonly Grid _allDay = new();
    private readonly Grid _columns = new();
    private readonly Grid _gutter = new();
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    private readonly List<DayPanel> _panels = [];
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(30) };
    private double H => App.Settings.HourHeight;

    /// <summary>For the self-test: how many events are drawn.</summary>
    public int EventCount { get; private set; }

    public TimelineView(Mode mode)
    {
        ViewMode = mode;
        Anchor = MainWindow.Instance?.SelectedDay ?? DateTime.Today;
        Focusable = true;
        FocusVisualStyle = null;

        var root = new DockPanel { Margin = new Thickness(28, 24, 24, 20) };
        root.Children.Add(Header().Also(h => DockPanel.SetDock(h, Dock.Top)));

        var frame = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), ClipToBounds = true };
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        var inner = new DockPanel();
        _headers.Margin = new Thickness(Gutter, 10, 12, 6);
        DockPanel.SetDock(_headers, Dock.Top);
        inner.Children.Add(_headers);
        var allDayRow = new DockPanel { Margin = new Thickness(0, 0, 12, 0) };
        var allDayLabel = Ui.Text("all day", muted: true, size: 11).Also(t => { t.Width = Gutter; t.TextAlignment = TextAlignment.Right; t.Padding = new Thickness(0, 0, 10, 0); t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(0, 4, 0, 0); });
        DockPanel.SetDock(allDayLabel, Dock.Left);
        allDayRow.Children.Add(allDayLabel);
        allDayRow.Children.Add(_allDay);
        DockPanel.SetDock(allDayRow, Dock.Top);
        inner.Children.Add(allDayRow);
        var line = new Border { Height = 1 };
        line.SetResourceReference(Border.BackgroundProperty, "Brush.Border");
        DockPanel.SetDock(line, Dock.Top);
        inner.Children.Add(line);

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Gutter) });
        body.ColumnDefinitions.Add(new ColumnDefinition());
        body.Children.Add(_gutter.At(0));
        body.Children.Add(_columns.At(1));
        _scroll.Content = body;
        inner.Children.Add(_scroll);
        frame.Child = inner;
        root.Children.Add(frame);
        Content = root;

        _columns.Background = Brushes.Transparent; // so empty space gets the mouse
        _columns.MouseLeftButtonDown += Columns_MouseDown;
        _columns.MouseMove += Columns_MouseMove;
        _columns.MouseLeftButtonUp += Columns_MouseUp;
        _columns.LostMouseCapture += (_, _) => EndDrag(cancel: true);
        _scroll.PreviewMouseWheel += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            e.Handled = true;
            Zoom(e.Delta > 0 ? 1.15 : 1 / 1.15);
        };

        Build();
        _clock.Tick += (_, _) => DrawNowLine();
        Loaded += (_, _) => { _clock.Start(); Focus(); ScrollToStart(); };
        Unloaded += (_, _) => _clock.Stop();
    }

    // ===================================================================
    // Header
    // ===================================================================

    private FrameworkElement Header()
    {
        var dock = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        var views = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (ViewMode == Mode.Week)
        {
            var work = new CheckBox { Content = "Work week", IsChecked = App.Settings.WorkWeekOnly, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0), ToolTip = "Only show your work days (set them in Settings)" };
            work.Click += (_, _) => { App.Settings.WorkWeekOnly = work.IsChecked == true; App.Settings.Save(); Build(); };
            views.Children.Add(work);
        }
        views.Children.Add(ViewChips.Make(ViewMode == Mode.Day ? "day" : "week"));
        DockPanel.SetDock(views, Dock.Right);
        dock.Children.Add(views);

        var nav = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var today = new Button { Style = Ui.S("GhostButton"), Content = "Today", Margin = new Thickness(0, 0, 10, 0), ToolTip = "Go to today (T)" };
        today.Click += (_, _) => GoToday();
        nav.Children.Add(today);
        nav.Children.Add(ViewChips.Nav(Ic.ChevronLeft, ViewMode == Mode.Day ? "Previous day (←)" : "Previous week (←)", Previous));
        nav.Children.Add(ViewChips.Nav(Ic.ChevronRight, ViewMode == Mode.Day ? "Next day (→)" : "Next week (→)", Next));
        _title.Style = Ui.S("PageTitle");
        _title.FontSize = 24;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        _title.Margin = new Thickness(14, 0, 12, 0);
        nav.Children.Add(_title);
        dock.Children.Add(nav);
        return dock;
    }

    private static Button Small(string text, string tip, Action onClick)
    {
        var b = new Button { Style = Ui.S("GhostButton"), Content = text, MinWidth = 34, Padding = new Thickness(8, 4, 8, 4), FontSize = 16, ToolTip = tip };
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        b.Click += (_, _) => onClick();
        return b;
    }

    private void Zoom(double factor)
    {
        double center = (_scroll.VerticalOffset + _scroll.ViewportHeight / 2) / H;
        App.Settings.HourHeight = Math.Clamp(H * factor, 28, 140);
        App.Settings.Save();
        Build();
        Dispatcher.BeginInvoke(() => _scroll.ScrollToVerticalOffset(center * H - _scroll.ViewportHeight / 2), DispatcherPriority.Loaded);
    }

    // ===================================================================
    // Navigation
    // ===================================================================

    public void Next() => Go(Anchor.AddDays(ViewMode == Mode.Day ? 1 : 7));
    public void Previous() => Go(Anchor.AddDays(ViewMode == Mode.Day ? -1 : -7));
    public void GoToday() => Go(DateTime.Today);

    public void Go(DateTime day)
    {
        Anchor = day.Date;
        if (MainWindow.Instance is { } w) { w.SelectedDay = Anchor; w.SelectedEvent = null; }
        Build();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.None && Keyboard.FocusedElement is not TextBox)
        {
            switch (e.Key)
            {
                case Key.Left: Previous(); e.Handled = true; break;
                case Key.Right: Next(); e.Handled = true; break;
                case Key.T: GoToday(); e.Handled = true; break;
            }
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.OemPlus or Key.Add) { Zoom(1.2); e.Handled = true; }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.OemMinus or Key.Subtract) { Zoom(1 / 1.2); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    // ===================================================================
    // Building
    // ===================================================================

    private void Build()
    {
        if (ViewMode == Mode.Day) Days = [Anchor];
        else
        {
            var start = Dates.WeekStart(Anchor);
            var week = Enumerable.Range(0, 7).Select(i => start.AddDays(i)).ToList();
            Days = App.Settings.WorkWeekOnly && App.Settings.WorkDays.Count > 0 ? week.Where(d => App.Settings.WorkDays.Contains(d.DayOfWeek)).ToList() : week;
            if (Days.Count == 0) Days = week;
        }
        _title.Text = ViewMode == Mode.Day
            ? Anchor.ToString(Anchor.Year == DateTime.Today.Year ? "dddd, MMM d" : "ddd, MMM d, yyyy")
            : Days[0].Month == Days[^1].Month ? $"{Days[0]:MMM d} – {Days[^1].Day}, {Days[^1].Year}" : $"{Days[0]:MMM d} – {Days[^1]:MMM d, yyyy}";
        if (App.Settings.ShowWeekNumbers) _title.Text += $"  ·  Week {Dates.WeekNumber(Days[0])}";

        int n = Days.Count;
        foreach (var g in new[] { _headers, _allDay, _columns })
        {
            g.Children.Clear();
            g.ColumnDefinitions.Clear();
            for (int i = 0; i < n; i++) g.ColumnDefinitions.Add(new ColumnDefinition());
        }
        _panels.Clear();
        EventCount = 0;

        // Day headers
        for (int i = 0; i < n; i++)
        {
            var day = Days[i];
            bool isToday = day == DateTime.Today;
            var b = new Button { Style = Ui.S("BaseButton"), Padding = new Thickness(4), HorizontalContentAlignment = HorizontalAlignment.Center, ToolTip = ViewMode == Mode.Week ? "Open this day" : null };
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(Ui.Text(day.ToString("ddd").ToUpperInvariant(), size: 11, weight: FontWeights.SemiBold, brushKey: isToday ? "Brush.Accent" : "Brush.TextMuted").Also(t => t.HorizontalAlignment = HorizontalAlignment.Center));
            var circle = new Border { MinWidth = 36, Height = 36, CornerRadius = new CornerRadius(18), Margin = new Thickness(0, 2, 0, 0), Padding = new Thickness(6, 0, 6, 0) };
            if (isToday) circle.SetResourceReference(Border.BackgroundProperty, "Brush.Accent");
            circle.Child = Ui.Text(day.Day.ToString(), size: 20, weight: FontWeights.SemiBold, brushKey: isToday ? "Brush.AccentText" : "Brush.Text").Also(t => t.HorizontalAlignment = HorizontalAlignment.Center);
            sp.Children.Add(circle);
            b.Content = sp;
            if (ViewMode == Mode.Week) b.Click += (_, _) => { MainWindow.Instance!.SelectedDay = day; MainWindow.Instance.GoTo("day", force: true); };
            System.Windows.Automation.AutomationProperties.SetName(b, day.ToString("dddd, MMMM d"));
            _headers.Children.Add(b.At(i));
        }

        // All-day row
        var events = CalendarStore.Between(Days[0], Days[^1].AddDays(1));
        for (int i = 0; i < n; i++)
        {
            var day = Days[i];
            var cell = new StackPanel { Margin = new Thickness(2, 2, 2, 4), MinHeight = 26, Background = Brushes.Transparent };
            var all = events.Where(x => x.AllDay && x.Overlaps(day)).ToList();
            foreach (var e in all.Take(4)) { cell.Children.Add(AllDayChip(e, day)); EventCount++; }
            if (all.Count > 4) cell.Children.Add(Ui.Text($"+{all.Count - 4} more", muted: true, size: 11).Also(t => t.Margin = new Thickness(6, 0, 0, 0)));
            cell.ToolTip = "Double-click to add an all-day event";
            cell.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount == 2 && e.OriginalSource == cell) { e.Handled = true; NewEvent(day, day, allDay: true); }
            };
            _allDay.Children.Add(cell.At(i));
        }

        // Hour gutter
        _gutter.Children.Clear();
        _gutter.Height = 24 * H;
        for (int h = 1; h < 24; h++)
        {
            var label = Ui.Text(Fmt.Hour(h), muted: true, size: 11);
            label.TextAlignment = TextAlignment.Right;
            label.Width = Gutter - 10;
            label.HorizontalAlignment = HorizontalAlignment.Left;
            label.VerticalAlignment = VerticalAlignment.Top;
            label.Margin = new Thickness(0, h * H - 8, 0, 0);
            _gutter.Children.Add(label);
        }

        // Day columns
        _columns.Height = 24 * H;
        var s = App.Settings;
        for (int i = 0; i < n; i++)
        {
            var day = Days[i];
            var col = new Grid();
            // Off-hours shading, hour and half-hour lines
            bool workDay = s.WorkDays.Contains(day.DayOfWeek);
            var shadeTop = new Border { Height = Math.Max(0, (workDay ? s.WorkStartHour : 24) * H), VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
            shadeTop.SetResourceReference(Border.BackgroundProperty, "Brush.Weekend");
            col.Children.Add(shadeTop);
            if (workDay && s.WorkEndHour < 24)
            {
                var shadeBottom = new Border { Height = (24 - s.WorkEndHour) * H, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
                shadeBottom.SetResourceReference(Border.BackgroundProperty, "Brush.Weekend");
                col.Children.Add(shadeBottom);
            }
            for (int h = 1; h < 24; h++)
            {
                var hl = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, h * H, 0, 0), IsHitTestVisible = false };
                hl.SetResourceReference(Border.BackgroundProperty, "Brush.GridLine");
                col.Children.Add(hl);
                if (H >= 44)
                {
                    var half = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, h * H - H / 2, 0, 0), IsHitTestVisible = false, Opacity = 0.45 };
                    half.SetResourceReference(Border.BackgroundProperty, "Brush.GridLine");
                    col.Children.Add(half);
                }
            }
            var left = new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };
            left.SetResourceReference(Border.BackgroundProperty, "Brush.GridLine");
            col.Children.Add(left);

            var panel = new DayPanel(day, H);
            foreach (var e in events.Where(x => !x.AllDay && x.Overlaps(day)))
            {
                panel.Children.Add(EventBlock(e, day));
                EventCount++;
            }
            panel.Layout();
            _panels.Add(panel);
            col.Children.Add(panel);
            _columns.Children.Add(col.At(i));
        }
        DrawNowLine();
    }

    private Border? _nowLine;

    private void DrawNowLine()
    {
        if (_nowLine != null && _nowLine.Parent is Panel p) p.Children.Remove(_nowLine);
        _nowLine = null;
        int i = Days.IndexOf(DateTime.Today);
        if (i < 0 || i >= _columns.Children.Count || _columns.Children[i] is not Grid col) return;
        double y = DateTime.Now.TimeOfDay.TotalHours * H;
        _nowLine = new Border { Height = 2, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, y - 1, 0, 0), IsHitTestVisible = false };
        _nowLine.SetResourceReference(Border.BackgroundProperty, "Brush.Accent");
        var dot = new Ellipse { Width = 10, Height = 10, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-5, -4, 0, -4) };
        dot.SetResourceReference(Shape.FillProperty, "Brush.Accent");
        _nowLine.Child = new Canvas { Children = { dot } };
        col.Children.Add(_nowLine);
    }

    private void ScrollToStart()
    {
        double hour = Days.Contains(DateTime.Today) ? Math.Max(0, DateTime.Now.TimeOfDay.TotalHours - 1.5) : App.Settings.WorkStartHour - 0.5;
        var first = _panels.SelectMany(p => p.Children.OfType<FrameworkElement>()).Select(b => b.Tag).OfType<CalendarEvent>().Select(e => e.Start.TimeOfDay.TotalHours).DefaultIfEmpty(hour).Min();
        _scroll.ScrollToVerticalOffset(Math.Max(0, Math.Min(hour, first - 0.5)) * H);
    }

    // ===================================================================
    // Events
    // ===================================================================

    private Border AllDayChip(CalendarEvent e, DateTime day)
    {
        var chip = new Border { Height = 22, Margin = new Thickness(0, 0, 0, 2), CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 0, 7, 0), Background = Ui.Hex(e.Color), Cursor = Cursors.Hand, Tag = e };
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (e.Glyph != null) row.Children.Add(new TextBlock { Text = e.Icon, Style = Ui.S("Icon"), FontSize = 11, Foreground = Brushes.White, Margin = new Thickness(0, 0, 5, 0) });
        var label = new TextBlock { Text = e.Title, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        if (e.IsDone) { label.TextDecorations = TextDecorations.Strikethrough; chip.Opacity = 0.55; }
        row.Children.Add(label);
        chip.Child = row;
        chip.ToolTip = EventParts.Tip(e);
        chip.MouseLeftButtonUp += (_, args) => { args.Handled = true; Open(e); };
        return chip;
    }

    private Border EventBlock(CalendarEvent e, DateTime day)
    {
        var tint = (Color)ColorConverter.ConvertFromString(e.Color);
        var block = new Border
        {
            CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = Ui.Hex(e.Color),
            Background = new SolidColorBrush(Color.FromArgb(App.IsDark ? (byte)70 : (byte)38, tint.R, tint.G, tint.B)),
            Padding = new Thickness(6, 3, 4, 2), Margin = new Thickness(1, 1, 2, 1), Cursor = e.ReadOnly ? Cursors.Hand : Cursors.SizeAll,
            Tag = e, ClipToBounds = true,
        };
        var sp = new StackPanel();
        double minutes = (e.End.Date > day ? day.AddDays(1) : e.End) - (e.Start.Date < day ? day : e.Start) is var span && span.TotalMinutes > 0 ? span.TotalMinutes : 0;
        bool compact = minutes / 60 * H < 38;
        if (compact) block.Padding = new Thickness(6, 0, 4, 0);
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (e.Glyph != null) titleRow.Children.Add(Ui.Icon(e.Icon, 11).Also(i => { i.Foreground = Ui.Hex(e.Color); i.Margin = new Thickness(0, 0, 5, 0); }));
        titleRow.Children.Add(Ui.Text(e.Title, size: compact ? 11.5 : 12.5, weight: FontWeights.SemiBold));
        if (compact) titleRow.Children.Add(Ui.Text("  " + Fmt.Short(e.Start), muted: true, size: 11));
        if (e.ReminderMinutes != null && !e.ReadOnly) titleRow.Children.Add(Ui.Icon(Ic.Alert, 10, "Brush.TextMuted").Also(i => i.Margin = new Thickness(5, 0, 0, 0)));
        if (e.IsRepeating) titleRow.Children.Add(Ui.Icon(Ic.Repeat, 10, "Brush.TextMuted").Also(i => i.Margin = new Thickness(4, 0, 0, 0)));
        sp.Children.Add(titleRow);
        if (compact) { sp.VerticalAlignment = VerticalAlignment.Center; block.Child = sp; block.ToolTip = EventParts.Tip(e); System.Windows.Automation.AutomationProperties.SetName(block, e.Title); DayPanel.SetRange(block, e, day); return block; }
        sp.Children.Add(Ui.Text(EventParts.EventTime(e, day) + (e.End > e.Start && e.Start.Date == day ? " – " + Fmt.Time(e.End) : ""), muted: true, size: 11.5));
        if (e.Location != null) sp.Children.Add(Ui.Text(e.Location, muted: true, size: 11.5));
        block.Child = sp;
        block.ToolTip = EventParts.Tip(e);
        System.Windows.Automation.AutomationProperties.SetName(block, e.Title);
        DayPanel.SetRange(block, e, day);
        return block;
    }

    private static void Open(CalendarEvent e)
    {
        if (MainWindow.Instance is { } w) w.SelectedEvent = e;
        EventDialog.Edit(e);
    }

    private static void NewEvent(DateTime start, DateTime end, bool allDay = false) =>
        EventDialog.New(EventDialog.Draft(start, end, allDay));

    // ===================================================================
    // Dragging: create, move, resize
    // ===================================================================

    private enum DragKind { None, Create, Move, Resize }
    private DragKind _drag;
    private Point _down;
    private bool _moved;
    private CalendarEvent? _dragEvent;
    private Border? _dragBlock;
    private Border? _ghost;
    private DateTime _ghostStart, _ghostEnd;
    private TimeSpan _grabOffset;

    private (int Column, DateTime Time) Hit(Point p)
    {
        int n = Math.Max(1, Days.Count);
        double w = _columns.ActualWidth / n;
        int col = Math.Clamp((int)(p.X / Math.Max(1, w)), 0, n - 1);
        double minutes = Math.Clamp(p.Y / H * 60, 0, 24 * 60);
        return (col, Days[col].AddMinutes(minutes));
    }

    private static DateTime SnapTime(DateTime t)
    {
        var m = Math.Round(t.TimeOfDay.TotalMinutes / Snap) * Snap;
        return t.Date.AddMinutes(m);
    }

    private void Columns_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _down = e.GetPosition(_columns);
        _moved = false;
        var block = (e.OriginalSource as DependencyObject)?.FindParent<Border>(b => b.Tag is CalendarEvent && b.Parent is DayPanel);
        if (block?.Tag is CalendarEvent ev)
        {
            _dragEvent = ev;
            _dragBlock = block;
            if (ev.ReadOnly) { _drag = DragKind.Move; _columns.CaptureMouse(); e.Handled = true; return; }
            var local = e.GetPosition(block);
            _drag = local.Y > block.ActualHeight - 7 ? DragKind.Resize : DragKind.Move;
            var (_, t) = Hit(_down);
            _grabOffset = t - ev.Start;
        }
        else
        {
            _drag = DragKind.Create;
            _dragEvent = null;
        }
        _columns.CaptureMouse();
        e.Handled = true;
    }

    private void Columns_MouseMove(object sender, MouseEventArgs e)
    {
        if (_drag == DragKind.None)
        {
            // Resize cursor near an event's bottom edge.
            if ((e.OriginalSource as DependencyObject)?.FindParent<Border>(b => b.Tag is CalendarEvent && b.Parent is DayPanel) is { Tag: CalendarEvent { ReadOnly: false } } hover)
                hover.Cursor = e.GetPosition(hover).Y > hover.ActualHeight - 7 ? Cursors.SizeNS : Cursors.SizeAll;
            return;
        }
        var p = e.GetPosition(_columns);
        if (!_moved && (Math.Abs(p.X - _down.X) > 4 || Math.Abs(p.Y - _down.Y) > 4)) _moved = true;
        if (!_moved || (_dragEvent?.ReadOnly ?? false)) return;

        var (col, t) = Hit(p);
        switch (_drag)
        {
            case DragKind.Create:
            {
                var a = SnapTime(Hit(_down).Time);
                var b = SnapTime(Days[Hit(_down).Column].Date + (t - t.Date));
                if (b == a) b = a.AddMinutes(Snap);
                ShowGhost(Hit(_down).Column, a < b ? a : b, a < b ? b : a);
                break;
            }
            case DragKind.Move when _dragEvent != null:
            {
                var len = _dragEvent.End - _dragEvent.Start;
                var start = SnapTime(t - _grabOffset);
                if (start.Date != Days[col]) start = Days[col] + (start - start.Date); // keep in the column under the mouse
                ShowGhost(col, start, start + len);
                if (_dragBlock != null) _dragBlock.Opacity = 0.35;
                break;
            }
            case DragKind.Resize when _dragEvent != null:
            {
                var end = SnapTime(Days[Days.IndexOf(_dragEvent.Start.Date) is int i && i >= 0 ? i : col].Date + (t - t.Date));
                if (end <= _dragEvent.Start) end = _dragEvent.Start.AddMinutes(Snap);
                ShowGhost(Math.Max(0, Days.IndexOf(_dragEvent.Start.Date)), _dragEvent.Start, end);
                break;
            }
        }
    }

    private void ShowGhost(int column, DateTime start, DateTime end)
    {
        _ghostStart = start;
        _ghostEnd = end;
        if (_ghost == null)
        {
            _ghost = new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(2), IsHitTestVisible = false, Padding = new Thickness(6, 3, 6, 3), VerticalAlignment = VerticalAlignment.Top };
            _ghost.SetResourceReference(Border.BorderBrushProperty, "Brush.Accent");
            _ghost.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
            _ghost.Child = Ui.Text("", size: 12, weight: FontWeights.SemiBold);
            Panel.SetZIndex(_ghost, 100);
        }
        if (_ghost.Parent is Panel old && old != _columns.Children[column]) old.Children.Remove(_ghost);
        if (_ghost.Parent == null && _columns.Children[column] is Grid col) col.Children.Add(_ghost);
        double top = start.TimeOfDay.TotalHours * H;
        double bottom = (end.Date > start.Date ? 24 : end.TimeOfDay.TotalHours) * H;
        _ghost.Margin = new Thickness(2, top, 4, 0);
        _ghost.Height = Math.Max(18, bottom - top);
        ((TextBlock)_ghost.Child).Text = Fmt.Range(start, end) + (_drag == DragKind.Create ? "  ·  New event" : "");
    }

    private void Columns_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_drag == DragKind.None) return;
        var kind = _drag;
        var ev = _dragEvent;
        bool moved = _moved;
        var (gs, ge) = (_ghostStart, _ghostEnd);
        var (col, t) = Hit(e.GetPosition(_columns));
        EndDrag(cancel: false);

        if (kind == DragKind.Create)
        {
            if (moved) NewEvent(gs, ge);
            else
            {
                var start = Days[col].AddMinutes(Math.Floor(t.TimeOfDay.TotalMinutes / 30) * 30);
                NewEvent(start, start.AddMinutes(App.Settings.DefaultDurationMinutes));
            }
        }
        else if (ev != null)
        {
            if (!moved || ev.ReadOnly) Open(ev);
            else if (gs != ev.Start || ge != ev.End) MoveEvent(ev, gs, ge);
        }
    }

    private void EndDrag(bool cancel)
    {
        if (_drag == DragKind.None) return;
        _drag = DragKind.None;
        if (_ghost?.Parent is Panel p) p.Children.Remove(_ghost);
        if (_dragBlock != null) _dragBlock.Opacity = 1;
        _dragBlock = null;
        if (_columns.IsMouseCaptured) _columns.ReleaseMouseCapture();
        if (cancel) _dragEvent = null;
    }

    /// <summary>Moves an event to a new time (asking which ones for a repeating event), with Undo.</summary>
    public static bool MoveEvent(CalendarEvent ev, DateTime start, DateTime end, EditScope? scope = null)
    {
        if (ev.ReadOnly) return false;
        var s = EditScope.All;
        if (ev.IsRepeating)
        {
            s = scope ?? HawkDialog.AskScope("Move", ev.Title);
            if (s == EditScope.Cancel) return false;
        }
        var before = CalendarStore.Snapshot();
        CalendarStore.Move(ev, start, end, s);
        MainWindow.Instance?.ShowUndo($"Moved \"{ev.Title}\" to {Dates.DayName(start).ToLowerInvariant()} at {Fmt.Time(start)}", () => CalendarStore.Restore(before));
        return true;
    }

    // ===================================================================
    // A day column's events, laid out side by side where they overlap
    // ===================================================================

    private sealed class DayPanel : Panel
    {
        private readonly DateTime _day;
        private readonly double _hour;

        public DayPanel(DateTime day, double hourHeight) { _day = day; _hour = hourHeight; Background = null; }

        private static readonly DependencyProperty TopProperty = DependencyProperty.RegisterAttached("Top", typeof(double), typeof(DayPanel));
        private static readonly DependencyProperty BottomProperty = DependencyProperty.RegisterAttached("Bottom", typeof(double), typeof(DayPanel));
        private static readonly DependencyProperty LaneProperty = DependencyProperty.RegisterAttached("Lane", typeof(int), typeof(DayPanel));
        private static readonly DependencyProperty LanesProperty = DependencyProperty.RegisterAttached("Lanes", typeof(int), typeof(DayPanel), new PropertyMetadata(1));

        /// <summary>Stores where on <paramref name="day"/> an event starts and ends, in minutes.</summary>
        public static void SetRange(UIElement el, CalendarEvent e, DateTime day)
        {
            double top = e.Start.Date < day ? 0 : e.Start.TimeOfDay.TotalMinutes;
            double bottom = e.End.Date > day ? 24 * 60 : e.End.TimeOfDay.TotalMinutes;
            if (bottom < top + 25) bottom = top + 25; // tiny and zero-length events still get a clickable block
            el.SetValue(TopProperty, top);
            el.SetValue(BottomProperty, Math.Min(24 * 60, bottom));
        }

        /// <summary>Gives overlapping events lanes: each cluster of overlapping events shares the width.</summary>
        public void Layout()
        {
            var items = InternalChildren.Cast<UIElement>().OrderBy(c => (double)c.GetValue(TopProperty)).ThenByDescending(c => (double)c.GetValue(BottomProperty)).ToList();
            var cluster = new List<UIElement>();
            var laneEnds = new List<double>();
            double clusterEnd = -1;
            void Close()
            {
                foreach (var c in cluster) c.SetValue(LanesProperty, Math.Max(1, laneEnds.Count));
                cluster.Clear();
                laneEnds.Clear();
            }
            foreach (var c in items)
            {
                double top = (double)c.GetValue(TopProperty), bottom = (double)c.GetValue(BottomProperty);
                if (top >= clusterEnd) Close();
                int lane = laneEnds.FindIndex(end => end <= top);
                if (lane < 0) { lane = laneEnds.Count; laneEnds.Add(bottom); } else laneEnds[lane] = bottom;
                c.SetValue(LaneProperty, lane);
                cluster.Add(c);
                clusterEnd = Math.Max(clusterEnd, bottom);
            }
            Close();
        }

        protected override Size MeasureOverride(Size available)
        {
            foreach (UIElement c in InternalChildren)
            {
                double h = ((double)c.GetValue(BottomProperty) - (double)c.GetValue(TopProperty)) / 60 * _hour;
                int lanes = (int)c.GetValue(LanesProperty);
                double w = double.IsInfinity(available.Width) ? 200 : available.Width / Math.Max(1, lanes);
                c.Measure(new Size(Math.Max(0, w), Math.Max(0, h)));
            }
            return new Size(double.IsInfinity(available.Width) ? 0 : available.Width, 24 * _hour);
        }

        protected override Size ArrangeOverride(Size final)
        {
            foreach (UIElement c in InternalChildren)
            {
                double top = (double)c.GetValue(TopProperty) / 60 * _hour;
                double h = ((double)c.GetValue(BottomProperty) - (double)c.GetValue(TopProperty)) / 60 * _hour;
                int lanes = Math.Max(1, (int)c.GetValue(LanesProperty));
                int lane = (int)c.GetValue(LaneProperty);
                double w = final.Width / lanes;
                // The last lane takes a little extra so text has room; earlier lanes overlap slightly like Outlook.
                c.Arrange(new Rect(lane * w, top, lane == lanes - 1 ? w : w * 1.15, Math.Max(0, h)));
            }
            return final;
        }
    }

    // ===================================================================
    // Self-test helpers
    // ===================================================================

    /// <summary>Simulates dropping an event at a new start (keeps its length).</summary>
    public bool DropForTest(CalendarEvent ev, DateTime newStart, EditScope scope) =>
        MoveEvent(ev, newStart, newStart + (ev.End - ev.Start), scope);
}

/// <summary>The Day / Week / Month / Year / Agenda switcher and the arrow buttons shared by the calendar pages.</summary>
public static class ViewChips
{
    /// <summary>A compact segmented switcher: Day | Week | Month | Year | Agenda.</summary>
    public static FrameworkElement Make(string current)
    {
        var frame = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(3), VerticalAlignment = VerticalAlignment.Center };
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        var views = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (key, label, keys) in new[] { ("day", "Day", "Ctrl+1"), ("week", "Week", "Ctrl+2"), ("month", "Month", "Ctrl+3"), ("year", "Year", "Ctrl+4"), ("agenda", "Agenda", "Ctrl+5") })
        {
            bool on = key == current;
            var b = new Button { Style = Ui.S(on ? "PrimaryButton" : "BaseButton"), Content = label, Padding = new Thickness(11, 4, 11, 4), MinHeight = 28, FontSize = 12.5, ToolTip = $"{label} ({keys})" };
            if (!on) { b.SetResourceReference(Control.ForegroundProperty, "Brush.Text"); b.Click += (_, _) => MainWindow.Instance?.GoTo(key, force: true); }
            System.Windows.Automation.AutomationProperties.SetName(b, label + " view");
            views.Children.Add(b);
        }
        frame.Child = views;
        return frame;
    }

    public static Button Nav(string glyph, string tip, Action onClick)
    {
        var b = new Button { Style = Ui.S("BaseButton"), Padding = new Thickness(8), MinWidth = 36, ToolTip = tip, Content = Ui.Icon(glyph, 16) };
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        b.Click += (_, _) => onClick();
        return b;
    }

    /// <summary>Walks up the visual tree to the first <typeparamref name="T"/> matching <paramref name="match"/>.</summary>
    public static T? FindParent<T>(this DependencyObject? d, Func<T, bool>? match = null) where T : DependencyObject
    {
        while (d != null)
        {
            if (d is T t && (match == null || match(t))) return t;
            d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }
}
