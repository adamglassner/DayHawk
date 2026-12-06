using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>Month: a six-week grid with each day's events, and the picked day (or event) in a panel on the right.
/// Arrow keys move the picked day, Page Up / Page Down change the month, T jumps to today.</summary>
public sealed class MonthView : UserControl
{
    private const double ChipHeight = 21;

    private readonly TextBlock _title = new();
    private readonly Grid _grid = new();
    private readonly ContentControl _side = new() { Focusable = false };
    private readonly List<Border> _cells = [];
    private Point? _dragStart;
    private DateTime? _dragFromDay;
    private int _chips;

    /// <summary>The first of the month being shown.</summary>
    public DateTime Month { get; private set; }
    public DateTime Selected { get; private set; }
    public CalendarEvent? SelectedEvent { get; private set; }

    /// <summary>For the self-test: how many day squares and event chips are drawn.</summary>
    public int CellCount => _cells.Count;
    public int ChipCount => _chips;

    public MonthView()
    {
        var main = MainWindow.Instance;
        Selected = main?.SelectedDay ?? DateTime.Today;
        SelectedEvent = main?.SelectedEvent;
        Month = new DateTime(Selected.Year, Selected.Month, 1);
        Focusable = true;
        FocusVisualStyle = null;

        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition());
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(310) });

        // ----- Left: header + grid -----
        var left = new DockPanel { Margin = new Thickness(32, 26, 24, 24) };
        left.Children.Add(Header().Also(h => DockPanel.SetDock(h, Dock.Top)));

        var weekdays = new UniformGrid { Columns = 7, Margin = new Thickness(0, 0, 0, 6) };
        foreach (var name in Dates.WeekDays.Select(d => d.ToString()[..3]))
            weekdays.Children.Add(Ui.Text(name.ToUpperInvariant(), muted: true, size: 11, weight: FontWeights.SemiBold).Also(t => t.Margin = new Thickness(10, 0, 0, 0)));
        DockPanel.SetDock(weekdays, Dock.Top);
        left.Children.Add(weekdays);

        for (int c = 0; c < 7; c++) _grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (int r = 0; r < 6; r++) _grid.RowDefinitions.Add(new RowDefinition());
        var frame = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), ClipToBounds = true, Child = _grid };
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        left.Children.Add(frame);
        root.Children.Add(left.At(0));

        // ----- Right: picked day -----
        var side = new Border { BorderThickness = new Thickness(1, 0, 0, 0) };
        side.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
        side.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        side.Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Padding = new Thickness(24, 26, 24, 24), Content = _side };
        root.Children.Add(side.At(1));

        Content = root;
        BuildGrid();
        BuildSide();
        Loaded += (_, _) => Focus();
    }

    // ----- Header -----

    private FrameworkElement Header()
    {
        // Two rows, so it fits beside the day panel: the month's name (and Print), then the controls.
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var print = new Button { Style = Ui.S("GhostButton"), ToolTip = "Print this month", VerticalAlignment = VerticalAlignment.Center, Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Icon(Ic.Print, 14).Also(i => i.Margin = new Thickness(0, 0, 7, 0)), new TextBlock { Text = "Print", VerticalAlignment = VerticalAlignment.Center } } } };
        print.Click += (_, _) => Printing.Print(_grid, Month.ToString("MMMM yyyy"));
        System.Windows.Automation.AutomationProperties.SetName(print, "Print");
        DockPanel.SetDock(print, Dock.Right);
        top.Children.Add(print);
        _title.Style = Ui.S("PageTitle");
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        top.Children.Add(_title);
        sp.Children.Add(top);

        var dock = new DockPanel();
        var views = ViewChips.Make("month");
        DockPanel.SetDock(views, Dock.Right);
        dock.Children.Add(views);
        var nav = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var today = new Button { Style = Ui.S("GhostButton"), Content = "Today", Margin = new Thickness(0, 0, 10, 0), ToolTip = "Go to today (T)" };
        today.Click += (_, _) => GoToday();
        nav.Children.Add(today);
        nav.Children.Add(NavButton(Ic.ChevronLeft, "Previous month (Page Up)", Previous));
        nav.Children.Add(NavButton(Ic.ChevronRight, "Next month (Page Down)", Next));
        dock.Children.Add(nav);
        sp.Children.Add(dock);
        return sp;
    }

    private static Button NavButton(string glyph, string tip, Action onClick)
    {
        var b = new Button { Style = Ui.S("BaseButton"), Padding = new Thickness(8), MinWidth = 36, ToolTip = tip, Content = Ui.Icon(glyph, 16) };
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        b.Click += (_, _) => onClick();
        return b;
    }

    // ----- Navigation -----

    public void ShowMonth(DateTime month)
    {
        Month = new DateTime(month.Year, month.Month, 1);
        if (Selected.Year != Month.Year || Selected.Month != Month.Month)
        {
            // Keep the same day number where the new month has it.
            Selected = new DateTime(Month.Year, Month.Month, Math.Min(Selected.Day, DateTime.DaysInMonth(Month.Year, Month.Month)));
            if (Month.Year == DateTime.Today.Year && Month.Month == DateTime.Today.Month) Selected = DateTime.Today;
            SelectedEvent = null;
        }
        Remember();
        BuildGrid();
        BuildSide();
    }

    public void Next() => ShowMonth(Month.AddMonths(1));
    public void Previous() => ShowMonth(Month.AddMonths(-1));

    public void GoToday()
    {
        Selected = DateTime.Today;
        SelectedEvent = null;
        ShowMonth(DateTime.Today);
    }

    /// <summary>Picks a day (and optionally one of its events). A day in another month switches to that month.</summary>
    public void Select(DateTime day, CalendarEvent? ev = null)
    {
        Selected = day.Date;
        SelectedEvent = ev;
        if (day.Year != Month.Year || day.Month != Month.Month)
        {
            Month = new DateTime(day.Year, day.Month, 1);
            Remember();
            BuildGrid();
        }
        else
        {
            Remember();
            UpdateSelection();
        }
        BuildSide();
    }

    private void Remember()
    {
        if (MainWindow.Instance is { } w) { w.SelectedDay = Selected; w.SelectedEvent = SelectedEvent; }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None) { base.OnPreviewKeyDown(e); return; }
        switch (e.Key)
        {
            case Key.Left: Select(Selected.AddDays(-1)); e.Handled = true; break;
            case Key.Right: Select(Selected.AddDays(1)); e.Handled = true; break;
            case Key.Up: Select(Selected.AddDays(-7)); e.Handled = true; break;
            case Key.Down: Select(Selected.AddDays(7)); e.Handled = true; break;
            case Key.PageUp: Previous(); e.Handled = true; break;
            case Key.PageDown: Next(); e.Handled = true; break;
            case Key.T: GoToday(); e.Handled = true; break;
            case Key.Escape when SelectedEvent != null: Select(Selected); e.Handled = true; break;
        }
        base.OnPreviewKeyDown(e);
    }

    // ----- Grid -----

    private void BuildGrid()
    {
        _title.Text = Month.ToString("MMMM yyyy");
        _grid.Children.Clear();
        _cells.Clear();
        _chips = 0;
        var start = Dates.GridStart(Month);
        for (int i = 0; i < 42; i++)
        {
            var day = start.AddDays(i);
            var cell = Cell(day, i % 7, i / 7);
            _cells.Add(cell);
            _grid.Children.Add(cell.At(i % 7, i / 7));
        }
        UpdateSelection();
    }

    private Border Cell(DateTime day, int column, int row)
    {
        bool inMonth = day.Month == Month.Month;
        bool isToday = day == DateTime.Today;
        var cell = new Border
        {
            Tag = day, Cursor = Cursors.Hand, ClipToBounds = true,
            BorderThickness = new Thickness(column == 0 ? 0 : 1, row == 0 ? 0 : 1, 0, 0),
            Padding = new Thickness(6, 5, 6, 4),
        };
        cell.SetResourceReference(Border.BorderBrushProperty, "Brush.GridLine");
        cell.SetResourceReference(Border.BackgroundProperty, inMonth ? (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "Brush.Weekend" : "Brush.Surface") : "Brush.OtherMonth");

        var dock = new DockPanel { LastChildFill = true };

        // Day number (today in an accent circle; the 1st shows the month name)
        var numRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 3) };
        var num = new Border { MinWidth = 24, Height = 24, CornerRadius = new CornerRadius(12), Padding = new Thickness(6, 0, 6, 0) };
        if (isToday) num.SetResourceReference(Border.BackgroundProperty, "Brush.Accent");
        var numText = Ui.Text(day.Day == 1 ? day.ToString("MMM d") : day.Day.ToString(), size: 12.5,
            weight: isToday || day.Day == 1 ? FontWeights.SemiBold : FontWeights.Normal,
            brushKey: isToday ? "Brush.AccentText" : inMonth ? "Brush.Text" : "Brush.TextMuted");
        numText.HorizontalAlignment = HorizontalAlignment.Center;
        num.Child = numText;
        numRow.Children.Add(num);
        if (column == 0 && App.Settings.ShowWeekNumbers)
            numRow.Children.Add(Ui.Text($"W{Dates.WeekNumber(day)}", muted: true, size: 10.5).Also(w => { w.Margin = new Thickness(6, 0, 0, 0); w.Opacity = 0.7; }));
        DockPanel.SetDock(numRow, Dock.Top);
        dock.Children.Add(numRow);

        var events = CalendarStore.On(day);
        var more = Ui.Text("", muted: true, size: 11.5, weight: FontWeights.SemiBold);
        more.Margin = new Thickness(6, 1, 0, 0);
        more.Visibility = Visibility.Collapsed;
        DockPanel.SetDock(more, Dock.Bottom);
        dock.Children.Add(more);

        var chips = new StackPanel();
        foreach (var ev in events) { chips.Children.Add(Chip(ev, day)); _chips++; }
        dock.Children.Add(chips);
        if (!inMonth) dock.Opacity = 0.6;
        cell.Child = dock;

        // Show as many chips as fit; the rest become "+N more".
        cell.SizeChanged += (_, _) =>
        {
            double room = cell.ActualHeight - 5 - 4 - 27;
            int fit = (int)Math.Floor(room / ChipHeight);
            if (fit >= events.Count) fit = events.Count;
            else fit = Math.Max(0, (int)Math.Floor((room - 18) / ChipHeight));
            for (int i = 0; i < chips.Children.Count; i++)
                chips.Children[i].Visibility = i < fit ? Visibility.Visible : Visibility.Collapsed;
            int hidden = events.Count - fit;
            more.Text = hidden > 0 ? $"+{hidden} more" : "";
            // Narrow squares: drop the times so titles have room.
            bool narrow = cell.ActualWidth < 125;
            foreach (var chip in chips.Children.OfType<Border>())
                if (chip.Child is DockPanel dp)
                    foreach (var t in dp.Children.OfType<TextBlock>().Where(x => Equals(x.Tag, "time"))) t.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            more.Visibility = hidden > 0 ? Visibility.Visible : Visibility.Collapsed;
        };

        cell.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) { e.Handled = true; Select(day); NewOn(day); } };
        cell.MouseLeftButtonUp += (_, e) => { e.Handled = true; Select(day); Focus(); };
        cell.MouseRightButtonUp += (_, e) => { Select(day); };
        cell.ContextMenu = DayMenu(day);
        cell.AllowDrop = true;
        cell.DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(typeof(CalendarEvent)) ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; };
        cell.Drop += (_, e) =>
        {
            if (e.Data.GetData(typeof(CalendarEvent)) is not CalendarEvent moved) return;
            e.Handled = true;
            var from = _dragFromDay ?? moved.Start.Date;
            var shift = day - from;
            if (shift == TimeSpan.Zero) return;
            if (TimelineView.MoveEvent(moved, moved.Start + shift, moved.End + shift)) { Selected = day; SelectedEvent = null; Remember(); }
        };
        cell.ToolTip = $"{day:dddd, MMMM d}" + (events.Count == 0 ? "" : $" · {Dates.Plural(events.Count, "event")}");
        System.Windows.Automation.AutomationProperties.SetName(cell, day.ToString("dddd, MMMM d"));
        return cell;
    }

    /// <summary>All-day items are filled bars in their calendar's color; timed events are a dot, a time and the title.</summary>
    private Border Chip(CalendarEvent ev, DateTime day)
    {
        var color = Ui.Hex(ev.Color);
        var chip = new Border { Height = ChipHeight - 2, Margin = new Thickness(0, 0, 0, 2), CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 0, 6, 0), Cursor = Cursors.Hand };
        var row = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        if (ev.AllDay)
        {
            chip.Background = color;
            if (ev.Glyph != null)
                row.Children.Add(new TextBlock { Text = ev.Icon, Style = Ui.S("Icon"), FontSize = 10.5, Foreground = Brushes.White, Margin = new Thickness(0, 0, 5, 0) }.Also(g => DockPanel.SetDock(g, Dock.Left)));
            var label = new TextBlock { Text = ev.Title, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            if (ev.IsDone) { label.TextDecorations = TextDecorations.Strikethrough; chip.Opacity = 0.55; }
            row.Children.Add(label);
        }
        else
        {
            var tint = (Color)ColorConverter.ConvertFromString(ev.Color);
            chip.Background = new SolidColorBrush(Color.FromArgb(30, tint.R, tint.G, tint.B));
            row.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(3.5), Background = color, Margin = new Thickness(0, 0, 6, 0) }.Also(d => DockPanel.SetDock(d, Dock.Left)));
            row.Children.Add(Ui.Text(ev.Start.Date < day ? "…" : ev.ShortTime, muted: true, size: 11).Also(x => { x.Margin = new Thickness(0, 0, 5, 0); x.Tag = "time"; DockPanel.SetDock(x, Dock.Left); }));
            row.Children.Add(Ui.Text(ev.Title, size: 11.5, weight: FontWeights.SemiBold));
        }
        chip.Child = row;
        chip.ToolTip = $"{ev.Title}\n{ev.TimeText}" + (ev.Location != null ? $"\n{ev.Location}" : "") + (ev.App != null ? $"\nFrom {ev.App.Name}" : "");
        chip.MouseLeftButtonUp += (_, e) => { e.Handled = true; Select(day, ev); Focus(); };
        chip.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2) { e.Handled = true; EventDialog.Edit(ev); return; }
            _dragStart = e.GetPosition(this);
        };
        chip.MouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || ev.ReadOnly || _dragStart == null) return;
            var p = e.GetPosition(this);
            if (Math.Abs(p.X - _dragStart.Value.X) < 5 && Math.Abs(p.Y - _dragStart.Value.Y) < 5) return;
            _dragStart = null;
            _dragFromDay = day;
            chip.Opacity = 0.4;
            DragDrop.DoDragDrop(chip, new DataObject(typeof(CalendarEvent), ev), DragDropEffects.Move);
            chip.Opacity = 1;
            _dragFromDay = null;
        };
        chip.ContextMenu = EventParts.Menu(ev);
        return chip;
    }

    private ContextMenu DayMenu(DateTime day)
    {
        var menu = new ContextMenu();
        var add = new MenuItem { Header = $"New event on {day:MMM d}", Icon = Ui.Icon(Ic.CalendarAdd, 14) };
        add.Click += (_, _) => NewOn(day);
        var allDay = new MenuItem { Header = "New all-day event", Icon = Ui.Icon(Ic.Calendar, 14) };
        allDay.Click += (_, _) => EventDialog.New(EventDialog.Draft(day, day, allDay: true));
        var open = new MenuItem { Header = "Open in Day view", Icon = Ui.Icon(Ic.Today, 14) };
        open.Click += (_, _) => { if (MainWindow.Instance is { } w) { w.SelectedDay = day; w.GoTo("day", force: true); } };
        menu.Items.Add(add);
        menu.Items.Add(allDay);
        menu.Items.Add(new Separator());
        menu.Items.Add(open);
        return menu;
    }

    /// <summary>Outlines the picked day without rebuilding the grid.</summary>
    private void UpdateSelection()
    {
        foreach (var cell in _cells)
        {
            bool sel = cell.Tag is DateTime d && d == Selected;
            if (sel)
            {
                cell.SetResourceReference(Border.BorderBrushProperty, "Brush.Accent");
                cell.BorderThickness = new Thickness(2);
                cell.Padding = new Thickness(5, 4, 5, 3);
            }
            else
            {
                int i = _cells.IndexOf(cell);
                cell.SetResourceReference(Border.BorderBrushProperty, "Brush.GridLine");
                cell.BorderThickness = new Thickness(i % 7 == 0 ? 0 : 1, i / 7 == 0 ? 0 : 1, 0, 0);
                cell.Padding = new Thickness(6, 5, 6, 4);
            }
        }
    }

    // ----- Side panel -----

    private void BuildSide()
    {
        var sp = new StackPanel();
        string near = Dates.DayName(Selected);
        string kicker = near is "Today" or "Tomorrow" or "Yesterday" ? $"{near} · {Selected:dddd}" : Selected.ToString("dddd");
        sp.Children.Add(Ui.Text(kicker.ToUpperInvariant(),
            size: 11.5, weight: FontWeights.SemiBold, brushKey: Selected == DateTime.Today ? "Brush.Accent" : "Brush.TextMuted"));
        sp.Children.Add(new TextBlock { Text = Selected.ToString("MMMM d"), Style = Ui.S("PageTitle"), FontSize = 26, Margin = new Thickness(0, 2, 0, 2) });

        var events = CalendarStore.On(Selected);
        int own = events.Count(e => e.App == null), linked = events.Count - own;
        string summary = events.Count == 0 ? "Nothing planned." : Dates.Plural(own, "event") + (linked > 0 ? $" · {Dates.Plural(linked, "item")} from linked apps" : "");
        sp.Children.Add(Ui.Text(summary, muted: true, size: 13).Also(t => t.Margin = new Thickness(0, 0, 0, 16)));

        if (SelectedEvent != null && SelectedEvent.Overlaps(Selected) && SelectedEvent.Calendar.IsVisible)
            sp.Children.Add(Details(SelectedEvent));

        var add = new Button { Style = Ui.S("GhostButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14), ToolTip = "Or double-click a day" };
        add.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Icon(Ic.Add, 14).Also(i => i.Margin = new Thickness(0, 0, 7, 0)), new TextBlock { Text = $"New event on {Selected:MMM d}", VerticalAlignment = VerticalAlignment.Center } } };
        add.Click += (_, _) => NewOn(Selected);
        sp.Children.Add(add);

        if (events.Count == 0)
        {
            sp.Children.Add(Ui.Wrap("A free day. Double-click a square to add an event there.", muted: true, size: 12.5, lineHeight: 18));
        }
        else
        {
            var allDay = events.Where(e => e.AllDay).ToList();
            var timed = events.Where(e => !e.AllDay).ToList();
            if (allDay.Count > 0)
            {
                sp.Children.Add(new TextBlock { Text = "ALL DAY", Style = Ui.S("SectionLabel") });
                foreach (var ev in allDay) sp.Children.Add(EventParts.Row(ev, onDay: Selected, compact: true, onClick: e => Select(Selected, e), selected: ev == SelectedEvent));
                sp.Children.Add(new Border { Height = 12 });
            }
            if (timed.Count > 0)
            {
                sp.Children.Add(new TextBlock { Text = "SCHEDULE", Style = Ui.S("SectionLabel") });
                foreach (var ev in timed) sp.Children.Add(EventParts.Row(ev, onDay: Selected, compact: true, onClick: e => Select(Selected, e), selected: ev == SelectedEvent));
            }
        }

        sp.Children.Add(new Border { Height = 20 });
        sp.Children.Add(new TextBlock { Text = "MINI CALENDAR", Style = Ui.S("SectionLabel") });
        sp.Children.Add(EventParts.MiniMonth(Selected, Selected));
        _side.Content = sp;
    }

    private static Button ActionButton(string label, string glyph, Action onClick, bool primary = false, string? tip = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Ui.Icon(glyph, 14).Also(i => { if (label.Length > 0) i.Margin = new Thickness(0, 0, 7, 0); }));
        if (label.Length > 0) row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        var b = new Button { Style = Ui.S(primary ? "PrimaryButton" : "GhostButton"), Content = row, Margin = new Thickness(0, 0, 8, 8), ToolTip = tip ?? label };
        System.Windows.Automation.AutomationProperties.SetName(b, tip ?? label);
        b.Click += (_, _) => onClick();
        return b;
    }

    /// <summary>New event on a day: at the next half hour today, or at the start of the work day.</summary>
    public static void NewOn(DateTime day) => EventDialog.New(EventDialog.Draft(EventDialog.NextSlot(day)));

    /// <summary>The picked event: when, where, which calendar, repeat, notes, and for linked items what syncing does.</summary>
    private FrameworkElement Details(CalendarEvent ev)
    {
        var sp = new StackPanel();
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var close = new Button { Style = Ui.S("BaseButton"), Padding = new Thickness(6), MinHeight = 28, MinWidth = 28, Content = Ui.Icon(Ic.Dismiss, 12), ToolTip = "Close (Esc)", VerticalAlignment = VerticalAlignment.Top };
        close.Click += (_, _) => { Select(Selected); Focus(); };
        System.Windows.Automation.AutomationProperties.SetName(close, "Close details");
        DockPanel.SetDock(close, Dock.Right);
        top.Children.Add(close);
        top.Children.Add(new Border { Width = 5, CornerRadius = new CornerRadius(2.5), Background = Ui.Hex(ev.Color), Margin = new Thickness(0, 2, 12, 2) }.Also(b => DockPanel.SetDock(b, Dock.Left)));
        var title = Ui.Wrap(ev.Title, size: 17);
        title.FontWeight = FontWeights.Bold;
        title.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        top.Children.Add(title);
        sp.Children.Add(top);

        void Line(string glyph, string text, string? brush = null)
        {
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            row.Children.Add(Ui.Icon(glyph, 14, brush ?? "Brush.TextMuted").Also(i => { i.Margin = new Thickness(0, 1, 10, 0); i.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(i, Dock.Left); }));
            row.Children.Add(Ui.Wrap(text, size: 13, lineHeight: 18));
            sp.Children.Add(row);
        }
        Line(Ic.Clock, $"{ev.Start:dddd, MMMM d}\n{ev.TimeText}" + (ev.AllDay ? "" : $" ({ev.DurationText})"));
        if (ev.Location != null) Line(Ic.Location, ev.Location);
        Line(ev.Calendar.Glyph, ev.Calendar.Name);
        if (ev.Repeat != null) Line(Ic.Repeat, ev.Repeat);
        if (ev.ReminderMinutes != null && !ev.ReadOnly) Line(Ic.Alert, Fmt.Reminder(ev.ReminderMinutes, ev.AllDay));
        if (ev.Notes != null) Line(Ic.Document, ev.Notes);
        if (ev.IsOverdue) Line(Ic.Warning, "Overdue: not done in " + ev.App!.Name + " yet.", "Brush.Danger");
        else if (ev.IsDone) Line(Ic.CheckCircle, "Done in " + ev.App!.Name + ".", "Brush.Positive");

        var buttons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        if (ev.App is LinkedApp app)
        {
            var link = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 10, 0, 0) };
            link.SetResourceReference(Border.BackgroundProperty, "Brush.SurfaceAlt");
            var lsp = new StackPanel();
            lsp.Children.Add(EventParts.AppBadge(app, 11.5).Also(b => b.Margin = new Thickness(0, 0, 0, 6)));
            lsp.Children.Add(Ui.Wrap(app.SendsBack ?? $"Read-only: change it in {app.Name}.", muted: true, size: 12, lineHeight: 17));
            link.Child = lsp;
            sp.Children.Add(link);
            buttons.Children.Add(Ui.SoonButton($"Opening items in {app.Name}", Ic.ArrowRight, $"Open in {app.Name}", "PrimaryButton").Also(b => b.Margin = new Thickness(0, 0, 8, 8)));
            if (app.CanBeDone && !ev.IsDone)
                buttons.Children.Add(Ui.SoonButton($"Marking {app.Name} items done", Ic.Check, "Mark done").Also(b => b.Margin = new Thickness(0, 0, 8, 8)));
        }
        else if (ev.ReadOnly)
        {
            buttons.Children.Add(Ui.Wrap($"From the subscribed calendar {ev.Calendar.Name}: change it where it comes from.", muted: true, size: 12, lineHeight: 17));
        }
        else
        {
            buttons.Children.Add(ActionButton("Edit", Ic.CalendarClock, () => EventDialog.Edit(ev), primary: true));
            buttons.Children.Add(ActionButton("Duplicate", Ic.Add, () => EventParts.Duplicate(ev)));
            buttons.Children.Add(ActionButton("", Ic.Delete, () => EventDialog.Delete(ev), tip: "Delete"));
        }
        sp.Children.Add(buttons);

        var card = Ui.Card(sp, new Thickness(16, 14, 16, 8));
        card.Margin = new Thickness(0, 0, 0, 16);
        return card;
    }
}
