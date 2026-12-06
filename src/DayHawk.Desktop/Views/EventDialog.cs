using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>
/// New event / Edit event: title, calendar, all day, start and end, repeat (with custom rules), reminder, place and
/// notes. Saving a change to a repeating event asks whether it's for this one, the following ones or all of them.
/// </summary>
public sealed class EventDialog : HawkDialog
{
    private readonly CalendarEvent? _occurrence;
    private readonly EventItem _draft;

    public readonly TextBox TitleBox = new() { FontSize = 16, Padding = new Thickness(11, 8, 11, 8) };
    public readonly ComboBox CalendarBox = new();
    public readonly CheckBox AllDayBox = new() { Content = "All day" };
    public readonly DatePicker StartDate = new() { Width = 168, SelectedDateFormat = DatePickerFormat.Short };
    public readonly TimeBox StartTime = new();
    public readonly DatePicker EndDate = new() { Width = 168, SelectedDateFormat = DatePickerFormat.Short };
    public readonly TimeBox EndTime = new();
    public readonly ComboBox RepeatBox = new();
    public readonly ComboBox ReminderBox = new();
    public readonly TextBox LocationBox = new();
    public readonly TextBox NotesBox = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 74, MaxHeight = 160, VerticalContentAlignment = VerticalAlignment.Top, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    // Custom repeat
    private readonly StackPanel _custom = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 0) };
    public readonly TextBox IntervalBox = new() { Width = 56, Text = "1", HorizontalContentAlignment = HorizontalAlignment.Center };
    public readonly ComboBox UnitBox = new() { Width = 120 };
    private readonly WrapPanel _days = new() { Margin = new Thickness(0, 10, 0, 0) };
    private readonly List<ToggleButton> _dayToggles = [];
    private readonly ComboBox _monthMode = new() { Margin = new Thickness(0, 10, 0, 0) };
    public readonly ComboBox EndsBox = new() { Width = 130 };
    private readonly DatePicker _until = new() { Width = 168, SelectedDateFormat = DatePickerFormat.Short, Margin = new Thickness(8, 0, 0, 0) };
    private readonly TextBox _count = new() { Width = 56, Text = "10", Margin = new Thickness(8, 0, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _countLabel = new() { Text = "times", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly Grid _timeRow = new();
    private bool _loading = true;
    private TimeSpan _length;

    /// <summary>The event that was saved (new or changed), for the caller to show.</summary>
    public EventItem? Saved { get; private set; }
    public bool Deleted { get; private set; }

    private sealed record Choice(string Label, object? Value)
    {
        public override string ToString() => Label;
    }

    /// <summary>Opens a new event, prefilled with <paramref name="draft"/>.</summary>
    public static bool New(EventItem draft) => new EventDialog(draft, null).Ask();

    /// <summary>Opens an existing event (one occurrence of it).</summary>
    public static bool Edit(CalendarEvent occurrence)
    {
        if (occurrence.ReadOnly) { EventInfoDialog.Show(occurrence); return false; }
        var draft = occurrence.Item.Clone();
        draft.Start = occurrence.Start;
        draft.End = occurrence.End;
        return new EventDialog(draft, occurrence).Ask();
    }

    /// <summary>A new event at <paramref name="start"/> with the default length, calendar and reminder.</summary>
    public static EventItem Draft(DateTime start, DateTime? end = null, bool allDay = false)
    {
        var s = App.Settings;
        return new EventItem
        {
            CalendarKey = CalendarStore.DefaultCalendar.Key,
            Start = allDay ? start.Date : start,
            End = allDay ? (end ?? start).Date : end ?? start.AddMinutes(s.DefaultDurationMinutes),
            AllDay = allDay,
            ReminderMinutes = allDay ? s.DefaultAllDayReminderMinutes : s.DefaultReminderMinutes,
        };
    }

    /// <summary>The next half hour from now on <paramref name="day"/> (or 9:00 AM on other days).</summary>
    public static DateTime NextSlot(DateTime day)
    {
        if (day.Date != DateTime.Today) return day.Date.AddHours(Math.Max(App.Settings.WorkStartHour, 8));
        var now = DateTime.Now;
        var t = now.Date.AddMinutes(Math.Ceiling(now.TimeOfDay.TotalMinutes / 30) * 30);
        return t.Date != day.Date ? day.Date.AddHours(23) : t;
    }

    private EventDialog(EventItem draft, CalendarEvent? occurrence) : base(occurrence == null ? "New event" : "Edit event", occurrence == null ? Ic.CalendarAdd : Ic.CalendarClock, 520)
    {
        _draft = draft;
        _occurrence = occurrence;
        Build();
        Fill();
        _loading = false;
        UpdateVisibility();

        AddButton("Cancel", Cancel);
        AddButton("Save", () => Commit(), primary: true, glyph: Ic.Check);
        if (occurrence != null)
        {
            AddLeftButton("Delete", DeleteClicked, danger: true, glyph: Ic.Delete);
            AddLeftButton("Duplicate", Duplicate, glyph: Ic.Add).Margin = new Thickness(6, 0, 0, 0);
        }
        Loaded += (_, _) => { TitleBox.Focus(); if (occurrence == null) TitleBox.SelectAll(); else TitleBox.CaretIndex = TitleBox.Text.Length; };
    }

    private static FrameworkElement Label(string text) => Ui.Text(text, muted: true, size: 12.5, weight: FontWeights.SemiBold).Also(t => t.Margin = new Thickness(0, 12, 0, 5));

    private void Build()
    {
        var sp = new StackPanel();
        System.Windows.Automation.AutomationProperties.SetName(TitleBox, "Title");
        TitleBox.ToolTip = "Title";
        sp.Children.Add(TitleBox);

        // Calendar + all day
        var calRow = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        AllDayBox.VerticalAlignment = VerticalAlignment.Center;
        AllDayBox.Margin = new Thickness(16, 0, 0, 0);
        DockPanel.SetDock(AllDayBox, Dock.Right);
        calRow.Children.Add(AllDayBox);
        CalendarBox.ItemTemplate = CalendarTemplate();
        foreach (var c in CalendarStore.Writable) CalendarBox.Items.Add(c);
        System.Windows.Automation.AutomationProperties.SetName(CalendarBox, "Calendar");
        calRow.Children.Add(CalendarBox);
        sp.Children.Add(calRow);

        // When
        sp.Children.Add(Label("When"));
        _timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _timeRow.RowDefinitions.Add(new RowDefinition());
        _timeRow.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
        _timeRow.RowDefinitions.Add(new RowDefinition());
        _timeRow.Children.Add(StartDate.At(0, 0));
        _timeRow.Children.Add(StartTime.Also(t => t.Margin = new Thickness(8, 0, 0, 0)).At(1, 0));
        _timeRow.Children.Add(Ui.Text("Starts", muted: true, size: 12).Also(t => t.Margin = new Thickness(12, 0, 0, 0)).At(2, 0));
        _timeRow.Children.Add(EndDate.At(0, 2));
        _timeRow.Children.Add(EndTime.Also(t => t.Margin = new Thickness(8, 0, 0, 0)).At(1, 2));
        _durationText.Margin = new Thickness(12, 0, 0, 0);
        _timeRow.Children.Add(_durationText.At(2, 2));
        sp.Children.Add(_timeRow);
        foreach (var dp in new[] { StartDate, EndDate, _until }) dp.FirstDayOfWeek = Dates.FirstDay;
        System.Windows.Automation.AutomationProperties.SetName(StartDate, "Start date");
        System.Windows.Automation.AutomationProperties.SetName(EndDate, "End date");

        // Repeat + reminder
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var left = new StackPanel();
        left.Children.Add(Label("Repeat"));
        left.Children.Add(RepeatBox);
        grid.Children.Add(left.At(0));
        var right = new StackPanel();
        right.Children.Add(Label("Reminder"));
        right.Children.Add(ReminderBox);
        grid.Children.Add(right.At(2));
        sp.Children.Add(grid);
        System.Windows.Automation.AutomationProperties.SetName(RepeatBox, "Repeat");
        System.Windows.Automation.AutomationProperties.SetName(ReminderBox, "Reminder");

        // Custom repeat panel
        var customCard = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 12, 14, 12) };
        customCard.SetResourceReference(Border.BackgroundProperty, "Brush.SurfaceAlt");
        var cs = new StackPanel();
        var everyRow = new StackPanel { Orientation = Orientation.Horizontal };
        everyRow.Children.Add(Ui.Text("Every", size: 13).Also(t => t.Margin = new Thickness(0, 0, 8, 0)));
        everyRow.Children.Add(IntervalBox);
        everyRow.Children.Add(UnitBox.Also(u => u.Margin = new Thickness(8, 0, 0, 0)));
        cs.Children.Add(everyRow);
        foreach (var (unit, label) in new[] { (RepeatFrequency.Daily, "days"), (RepeatFrequency.Weekly, "weeks"), (RepeatFrequency.Monthly, "months"), (RepeatFrequency.Yearly, "years") })
            UnitBox.Items.Add(new Choice(label, unit));
        foreach (var d in Dates.WeekDays)
        {
            var tb = new ToggleButton { Style = Ui.S("DayToggle"), Content = d.ToString()[..2], Tag = d, ToolTip = d.ToString() };
            tb.Click += (_, _) => UpdateRepeatPreview();
            _dayToggles.Add(tb);
            _days.Children.Add(tb);
        }
        cs.Children.Add(_days);
        cs.Children.Add(_monthMode);
        var endsRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        endsRow.Children.Add(Ui.Text("Ends", size: 13).Also(t => { t.Margin = new Thickness(0, 0, 8, 0); t.Width = 40; }));
        endsRow.Children.Add(EndsBox);
        endsRow.Children.Add(_until);
        endsRow.Children.Add(_count);
        endsRow.Children.Add(_countLabel);
        cs.Children.Add(endsRow);
        EndsBox.Items.Add(new Choice("Never", "never"));
        EndsBox.Items.Add(new Choice("On a date", "until"));
        EndsBox.Items.Add(new Choice("After", "count"));
        _repeatPreview.Margin = new Thickness(0, 10, 0, 0);
        cs.Children.Add(_repeatPreview);
        customCard.Child = cs;
        _custom.Children.Add(customCard);
        sp.Children.Add(_custom);

        // Where + notes
        sp.Children.Add(Label("Where"));
        LocationBox.ToolTip = "Place, address or call link";
        System.Windows.Automation.AutomationProperties.SetName(LocationBox, "Where");
        sp.Children.Add(LocationBox);
        sp.Children.Add(Label("Notes"));
        System.Windows.Automation.AutomationProperties.SetName(NotesBox, "Notes");
        sp.Children.Add(NotesBox);

        Body = sp;

        // Events
        AllDayBox.Click += (_, _) => { if (!_loading) { UpdateVisibility(); FillReminders(); } };
        StartDate.SelectedDateChanged += (_, _) => StartChanged();
        StartTime.ValueChanged += StartChanged;
        EndDate.SelectedDateChanged += (_, _) => EndChanged();
        EndTime.ValueChanged += EndChanged;
        RepeatBox.SelectionChanged += (_, _) => { if (!_loading) RepeatChanged(); };
        UnitBox.SelectionChanged += (_, _) => { if (!_loading) { UpdateVisibility(); UpdateRepeatPreview(); } };
        EndsBox.SelectionChanged += (_, _) => { if (!_loading) { UpdateVisibility(); UpdateRepeatPreview(); } };
        IntervalBox.TextChanged += (_, _) => { if (!_loading) UpdateRepeatPreview(); };
        _count.TextChanged += (_, _) => { if (!_loading) UpdateRepeatPreview(); };
        _until.SelectedDateChanged += (_, _) => { if (!_loading) UpdateRepeatPreview(); };
        _monthMode.SelectionChanged += (_, _) => { if (!_loading) UpdateRepeatPreview(); };
    }

    private readonly TextBlock _durationText = Ui.Text("", muted: true, size: 12);
    private readonly TextBlock _repeatPreview = Ui.Text("", muted: true, size: 12);

    /// <summary>A colored dot and the calendar's name (a template, so the picked one shows in the closed box too).</summary>
    public static DataTemplate CalendarTemplate()
    {
        var panel = new FrameworkElementFactory(typeof(StackPanel));
        panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        var dot = new FrameworkElementFactory(typeof(System.Windows.Shapes.Ellipse));
        dot.SetValue(WidthProperty, 10.0);
        dot.SetValue(HeightProperty, 10.0);
        dot.SetValue(MarginProperty, new Thickness(0, 0, 9, 0));
        dot.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        dot.SetBinding(System.Windows.Shapes.Shape.FillProperty, new System.Windows.Data.Binding(nameof(CalendarInfo.Color)));
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(CalendarInfo.Name)));
        text.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        panel.AppendChild(dot);
        panel.AppendChild(text);
        return new DataTemplate { VisualTree = panel };
    }

    // ----- Filling in -----

    private void Fill()
    {
        var e = _draft;
        TitleBox.Text = e.Title;
        var cal = CalendarStore.Find(e.CalendarKey);
        CalendarBox.SelectedItem = CalendarBox.Items.Cast<CalendarInfo>().FirstOrDefault(c => c == cal);
        if (CalendarBox.SelectedIndex < 0 && CalendarBox.Items.Count > 0) CalendarBox.SelectedIndex = 0;
        AllDayBox.IsChecked = e.AllDay;
        StartDate.SelectedDate = e.Start.Date;
        StartTime.Value = e.AllDay ? TimeSpan.FromHours(App.Settings.WorkStartHour) : e.Start.TimeOfDay;
        EndDate.SelectedDate = e.End.Date;
        EndTime.Value = e.AllDay ? TimeSpan.FromHours(App.Settings.WorkStartHour + 1) : e.End.TimeOfDay;
        _length = e.AllDay ? TimeSpan.FromMinutes(App.Settings.DefaultDurationMinutes) : e.End - e.Start;
        LocationBox.Text = e.Location ?? "";
        NotesBox.Text = e.Notes ?? "";

        // Custom repeat fields from the rule (or sensible defaults)
        var r = e.Repeat ?? RepeatRule.Simple(RepeatFrequency.Weekly, e.Start);
        IntervalBox.Text = Math.Max(1, r.Interval).ToString();
        foreach (Choice c in UnitBox.Items) if ((RepeatFrequency)c.Value! == r.Frequency) UnitBox.SelectedItem = c;
        foreach (var t in _dayToggles) t.IsChecked = (r.Days.Count == 0 ? new List<DayOfWeek> { e.Start.DayOfWeek } : r.Days).Contains((DayOfWeek)t.Tag);
        EndsBox.SelectedIndex = r.Until != null ? 1 : r.Count != null ? 2 : 0;
        _until.SelectedDate = r.Until ?? e.Start.Date.AddMonths(3);
        _count.Text = (r.Count ?? 10).ToString();
        _customRule = e.Repeat;

        FillRepeats();
        FillMonthModes();
        FillReminders(e.ReminderMinutes);
        UpdateDuration();
    }

    private RepeatRule? _customRule;

    private DateTime StartDay => StartDate.SelectedDate ?? _draft.Start.Date;

    /// <summary>The Repeat list, worded for the start date: "Every week on Tuesday", "Every month on the 2nd Tuesday"…</summary>
    private void FillRepeats()
    {
        bool was = _loading;
        _loading = true;
        var day = StartDay;
        var current = _customRule;
        RepeatBox.Items.Clear();
        RepeatBox.Items.Add(new Choice("Doesn't repeat", null));
        var presets = new List<RepeatRule>
        {
            new() { Frequency = RepeatFrequency.Daily },
            RepeatRule.Simple(RepeatFrequency.Weekly, day),
            new() { Frequency = RepeatFrequency.Weekly, Days = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday] },
            new() { Frequency = RepeatFrequency.Weekly, Interval = 2, Days = [day.DayOfWeek] },
            new() { Frequency = RepeatFrequency.Monthly },
            new() { Frequency = RepeatFrequency.Monthly, MonthWeek = RepeatRule.IsLastWeek(day) ? -1 : RepeatRule.WeekOfMonth(day) },
            new() { Frequency = RepeatFrequency.Yearly },
        };
        foreach (var p in presets) RepeatBox.Items.Add(new Choice(p.Describe(day), p));
        var custom = new Choice("Custom…", "custom");
        RepeatBox.Items.Add(custom);

        if (current == null) RepeatBox.SelectedIndex = 0;
        else
        {
            var match = RepeatBox.Items.Cast<Choice>().FirstOrDefault(c => c.Value is RepeatRule p && p.Describe(day) == current.Describe(day));
            RepeatBox.SelectedItem = match ?? custom;
        }
        _loading = was;
        UpdateVisibility();
        UpdateRepeatPreview();
    }

    private void FillMonthModes()
    {
        var day = StartDay;
        int sel = Math.Max(0, _monthMode.SelectedIndex);
        if (_customRule is { Frequency: RepeatFrequency.Monthly } r) sel = r.MonthWeek == 0 ? 0 : r.MonthWeek < 0 ? 2 : 1;
        _monthMode.Items.Clear();
        _monthMode.Items.Add(new Choice($"On the {day.Day}{RepeatRule.Suffix(day.Day)}", 0));
        _monthMode.Items.Add(new Choice($"On the {new[] { "", "1st", "2nd", "3rd", "4th", "5th" }[Math.Min(5, RepeatRule.WeekOfMonth(day))]} {day.DayOfWeek}", RepeatRule.WeekOfMonth(day)));
        if (RepeatRule.IsLastWeek(day)) _monthMode.Items.Add(new Choice($"On the last {day.DayOfWeek}", -1));
        _monthMode.SelectedIndex = Math.Min(sel, _monthMode.Items.Count - 1);
    }

    private void FillReminders(int? select = null)
    {
        bool allDay = AllDayBox.IsChecked == true;
        if (select == null && ReminderBox.SelectedItem is Choice old && !_loading) select = old.Value as int?;
        int[] options = allDay ? new[] { 0, 1440, 2880, 10080 } : new[] { 0, 5, 10, 15, 30, 60, 120, 1440, 2880, 10080 };
        ReminderBox.Items.Clear();
        ReminderBox.Items.Add(new Choice("No reminder", null));
        foreach (var m in options)
        {
            string label = Fmt.Reminder(m, allDay);
            if (allDay) label += $" at {Fmt.Time(DateTime.Today.AddHours(App.Settings.AllDayReminderHour))}";
            ReminderBox.Items.Add(new Choice(label, m));
        }
        if (select is int s && !options.Contains(s)) ReminderBox.Items.Add(new Choice(Fmt.Reminder(s, allDay), s));
        ReminderBox.SelectedItem = ReminderBox.Items.Cast<Choice>().FirstOrDefault(c => (c.Value as int?) == select) ?? ReminderBox.Items[0];
    }

    // ----- Reacting -----

    private void StartChanged()
    {
        if (_loading) return;
        // Keep the length: moving the start moves the end with it.
        var start = StartDay + StartTime.Value;
        if (AllDayBox.IsChecked == true)
        {
            int days = Math.Max(0, ((EndDate.SelectedDate ?? StartDay) - (_lastStartDay ?? StartDay)).Days);
            _loading = true;
            EndDate.SelectedDate = StartDay.AddDays(days);
            _loading = false;
        }
        else
        {
            var end = start + _length;
            _loading = true;
            EndDate.SelectedDate = end.Date;
            EndTime.Value = end.TimeOfDay;
            _loading = false;
        }
        _lastStartDay = StartDay;
        FillRepeats();
        FillMonthModes();
        UpdateDuration();
    }

    private DateTime? _lastStartDay;

    private void EndChanged()
    {
        if (_loading) return;
        if (AllDayBox.IsChecked != true)
        {
            var start = StartDay + StartTime.Value;
            var end = (EndDate.SelectedDate ?? StartDay) + EndTime.Value;
            if (end < start && EndDate.SelectedDate == StartDate.SelectedDate) end = end.AddDays(1); // e.g. 11 PM – 1 AM
            if (end >= start) _length = end - start;
        }
        UpdateDuration();
    }

    private void UpdateDuration()
    {
        var (start, end) = Times();
        if (end < start) { _durationText.Text = "Ends before it starts"; _durationText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Danger"); return; }
        _durationText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextMuted");
        _durationText.Text = AllDayBox.IsChecked == true
            ? ((end.Date - start.Date).Days + 1) switch { 1 => "1 day", var n => $"{n} days" }
            : Fmt.Duration(end - start);
    }

    private void RepeatChanged()
    {
        if (RepeatBox.SelectedItem is Choice { Value: RepeatRule preset })
        {
            _customRule = preset.Clone();
            // Load the preset into the custom fields too, so "Custom…" starts from it.
            _loading = true;
            IntervalBox.Text = preset.Interval.ToString();
            foreach (Choice c in UnitBox.Items) if ((RepeatFrequency)c.Value! == preset.Frequency) UnitBox.SelectedItem = c;
            foreach (var t in _dayToggles) t.IsChecked = (preset.Days.Count == 0 ? new List<DayOfWeek> { StartDay.DayOfWeek } : preset.Days).Contains((DayOfWeek)t.Tag);
            _monthMode.SelectedIndex = preset.MonthWeek == 0 ? 0 : preset.MonthWeek < 0 && _monthMode.Items.Count > 2 ? 2 : 1;
            _loading = false;
        }
        else if (RepeatBox.SelectedItem is Choice { Value: null }) _customRule = null;
        UpdateVisibility();
        UpdateRepeatPreview();
    }

    private bool IsCustom => RepeatBox.SelectedItem is Choice { Value: "custom" };

    private void UpdateVisibility()
    {
        bool allDay = AllDayBox.IsChecked == true;
        StartTime.Visibility = EndTime.Visibility = allDay ? Visibility.Collapsed : Visibility.Visible;
        _custom.Visibility = IsCustom ? Visibility.Visible : Visibility.Collapsed;
        var unit = UnitBox.SelectedItem is Choice { Value: RepeatFrequency f } ? f : RepeatFrequency.Weekly;
        _days.Visibility = unit == RepeatFrequency.Weekly ? Visibility.Visible : Visibility.Collapsed;
        _monthMode.Visibility = unit == RepeatFrequency.Monthly ? Visibility.Visible : Visibility.Collapsed;
        string ends = EndsBox.SelectedItem is Choice { Value: string s } ? s : "never";
        _until.Visibility = ends == "until" ? Visibility.Visible : Visibility.Collapsed;
        _count.Visibility = _countLabel.Visibility = ends == "count" ? Visibility.Visible : Visibility.Collapsed;
        UpdateDuration();
    }

    private void UpdateRepeatPreview()
    {
        var rule = BuildRule();
        _repeatPreview.Text = rule == null ? "" : rule.Describe(StartDay);
    }

    /// <summary>The rule the form describes right now (null = doesn't repeat).</summary>
    private RepeatRule? BuildRule()
    {
        if (RepeatBox.SelectedItem is not Choice choice || choice.Value == null) return null;
        if (choice.Value is RepeatRule preset) return preset.Clone();
        var unit = UnitBox.SelectedItem is Choice { Value: RepeatFrequency f } ? f : RepeatFrequency.Weekly;
        var r = new RepeatRule { Frequency = unit, Interval = int.TryParse(IntervalBox.Text, out int n) ? Math.Clamp(n, 1, 999) : 1 };
        if (unit == RepeatFrequency.Weekly)
        {
            r.Days = _dayToggles.Where(t => t.IsChecked == true).Select(t => (DayOfWeek)t.Tag).ToList();
            if (r.Days.Count == 0) r.Days.Add(StartDay.DayOfWeek);
        }
        if (unit == RepeatFrequency.Monthly && _monthMode.SelectedItem is Choice { Value: int w }) r.MonthWeek = w;
        string ends = EndsBox.SelectedItem is Choice { Value: string s } ? s : "never";
        if (ends == "until") r.Until = _until.SelectedDate ?? StartDay.AddMonths(3);
        if (ends == "count") r.Count = int.TryParse(_count.Text, out int c) ? Math.Clamp(c, 1, 9999) : 10;
        return r;
    }

    private (DateTime Start, DateTime End) Times()
    {
        var sd = StartDate.SelectedDate ?? _draft.Start.Date;
        var ed = EndDate.SelectedDate ?? sd;
        if (AllDayBox.IsChecked == true) return (sd.Date, ed.Date);
        var start = sd + StartTime.Value;
        var end = ed + EndTime.Value;
        return (start, end);
    }

    // ----- Saving -----

    /// <summary>Checks and saves the form. <paramref name="scope"/> answers the repeating-event question without asking (tests).</summary>
    public bool Commit(EditScope? scope = null)
    {
        var (start, end) = Times();
        if (end < start) { ShowError("The end is before the start."); return false; }
        if (CalendarBox.SelectedItem is not CalendarInfo cal) { ShowError("Pick a calendar."); return false; }
        var rule = BuildRule();
        if (rule?.Until is DateTime u && u < start.Date) { ShowError("The repeat ends before the event starts."); return false; }

        var item = _draft.Clone();
        item.Title = string.IsNullOrWhiteSpace(TitleBox.Text) ? "(No title)" : TitleBox.Text.Trim();
        item.CalendarKey = cal.Key;
        item.AllDay = AllDayBox.IsChecked == true;
        item.Start = start;
        item.End = end;
        item.Repeat = rule;
        item.ReminderMinutes = ReminderBox.SelectedItem is Choice { Value: int m } ? m : null;
        item.Location = string.IsNullOrWhiteSpace(LocationBox.Text) ? null : LocationBox.Text.Trim();
        item.Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.TrimEnd();
        if (rule == null) item.Skipped = [];

        if (_occurrence == null)
        {
            CalendarStore.Add(item);
        }
        else
        {
            var s = EditScope.All;
            if (_occurrence.IsRepeating)
            {
                // Turning repeat off, or changing the rule itself, applies to the whole series by its nature.
                bool ruleChanged = rule?.Describe(start) != _occurrence.Item.Repeat?.Describe(_occurrence.Item.Start);
                s = scope ?? (ruleChanged ? AskRuleScope() : AskScope("Change", _occurrence.Title));
                if (s == EditScope.Cancel) return false;
                if (s == EditScope.This) item.Repeat = null;
            }
            CalendarStore.Update(_occurrence, item, s);
        }
        Saved = item;
        if (cal.Key != App.Settings.DefaultCalendar && _occurrence == null) { App.Settings.DefaultCalendar = cal.Key; App.Settings.Save(); }
        Finish(true);
        return true;
    }

    /// <summary>A changed repeat rule makes sense for "this and following" or "all", not one occurrence.</summary>
    private EditScope AskRuleScope()
    {
        var s = AskScope("Change", _occurrence!.Title);
        return s == EditScope.This ? EditScope.Following : s;
    }

    private void DeleteClicked()
    {
        if (_occurrence == null) return;
        if (Delete(_occurrence)) { Deleted = true; Finish(true); }
    }

    /// <summary>Deletes an occurrence, asking first (and which ones, for repeating events). Offers Undo.</summary>
    public static bool Delete(CalendarEvent occurrence, EditScope? scope = null)
    {
        var s = EditScope.All;
        if (occurrence.IsRepeating)
        {
            s = scope ?? AskScope("Delete", occurrence.Title);
            if (s == EditScope.Cancel) return false;
        }
        else if (scope == null && !Confirm("Delete event?", $"\"{occurrence.Title}\" on {occurrence.Start:dddd, MMMM d} will be deleted.", "Delete", danger: true, glyph: Ic.Delete))
            return false;
        var before = CalendarStore.Snapshot();
        CalendarStore.Delete(occurrence, s);
        MainWindow.Instance?.ShowUndo($"Deleted \"{occurrence.Title}\"", () => CalendarStore.Restore(before));
        return true;
    }

    private void Duplicate()
    {
        if (_occurrence == null) return;
        var copy = _occurrence.Item.Copy();
        copy.Start = _occurrence.Start;
        copy.End = _occurrence.End;
        copy.Repeat = null;
        copy.Skipped = [];
        copy.IsSample = false;
        copy.Title += " (copy)";
        Finish(false);
        Dispatcher.BeginInvoke(() => New(copy));
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        // Ctrl+Enter saves even from the notes box (where Enter is a new line).
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; Commit(); return; }
        base.OnPreviewKeyDown(e);
    }
}

/// <summary>Details of an item from a linked app or a subscribed calendar, which can't be edited in DayHawk.</summary>
public static class EventInfoDialog
{
    public static void Show(CalendarEvent ev)
    {
        var d = new HawkDialog(ev.Title, ev.Icon, 440);
        var sp = new StackPanel();
        void Line(string glyph, string text)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            row.Children.Add(Ui.Icon(glyph, 14, "Brush.TextMuted").Also(i => { i.Margin = new Thickness(0, 1, 10, 0); i.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(i, Dock.Left); }));
            row.Children.Add(Ui.Wrap(text, size: 13, lineHeight: 18));
            sp.Children.Add(row);
        }
        Line(Ic.Clock, $"{ev.Start:dddd, MMMM d}\n{ev.TimeText}");
        if (ev.Location != null) Line(Ic.Location, ev.Location);
        Line(ev.Calendar.Glyph, ev.Calendar.Name);
        if (ev.Repeat != null) Line(Ic.Repeat, ev.Repeat);
        if (ev.Notes != null) Line(Ic.Document, ev.Notes);
        string why = ev.App is LinkedApp app
            ? $"From {app.Name} (sample preview). {app.SendsBack ?? $"Change it in {app.Name}."}"
            : $"From a subscribed calendar ({ev.Calendar.Url}). Change it where the calendar comes from.";
        sp.Children.Add(Ui.Wrap(why, muted: true, size: 12, lineHeight: 17).Also(t => t.Margin = new Thickness(0, 10, 0, 0)));
        d.Body = sp;
        d.AddButton("Close", () => d.Finish(true), primary: true);
        d.Ask();
    }
}
