using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>Settings: appearance, how the calendar looks, defaults for new events, reminders, your calendars and
/// subscriptions, import and export, sample events, the linked-apps preview, shortcuts and About.</summary>
public sealed class SettingsView : UserControl
{
    private static AppSettings S => App.Settings;
    private readonly StackPanel _calendars = new();

    public SettingsView()
    {
        var root = new StackPanel();
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 22) };
        var tile = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 16, 0) };
        tile.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
        tile.Child = Ui.Icon(Ic.Settings, 24, "Brush.Accent").Also(i => i.HorizontalAlignment = HorizontalAlignment.Center);
        header.Children.Add(tile);
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock { Text = "Settings", Style = Ui.S("PageTitle") });
        titles.Children.Add(new TextBlock { Text = "Changes are saved as you make them.", Style = Ui.S("Muted"), FontSize = 14, Margin = new Thickness(0, 4, 0, 0) });
        header.Children.Add(titles);
        root.Children.Add(header);

        var cols = new Grid();
        cols.ColumnDefinitions.Add(new ColumnDefinition());
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        cols.ColumnDefinitions.Add(new ColumnDefinition());
        var left = new StackPanel();
        var right = new StackPanel();
        left.Children.Add(Appearance());
        left.Children.Add(CalendarLook());
        left.Children.Add(NewEvents());
        left.Children.Add(RemindersCard());
        right.Children.Add(CalendarsCard());
        right.Children.Add(ImportExport());
        right.Children.Add(LinkedCard());
        right.Children.Add(Shortcuts());
        right.Children.Add(About());
        cols.Children.Add(left.At(0));
        cols.Children.Add(right.At(2));
        root.Children.Add(cols);
        Content = root;
    }

    // ----- Helpers -----

    private static Border Section(string glyph, string title, params UIElement[] rows)
    {
        var sp = new StackPanel();
        sp.Children.Add(Ui.CardHeader(glyph, title));
        foreach (var r in rows) sp.Children.Add(r);
        return Ui.Card(sp).Also(c => c.Margin = new Thickness(0, 0, 0, 18));
    }

    private static FrameworkElement Row(string label, UIElement control, string? hint = null)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(Ui.Text(label, size: 13.5));
        if (hint != null) texts.Children.Add(Ui.Wrap(hint, muted: true, size: 11.5));
        grid.Children.Add(texts.At(0));
        if (control is FrameworkElement fe && fe.HorizontalAlignment == HorizontalAlignment.Stretch && control is not WrapPanel) fe.HorizontalAlignment = HorizontalAlignment.Left;
        grid.Children.Add(control.At(1));
        return grid;
    }

    private static ComboBox Combo<T>(IEnumerable<(string Label, T Value)> items, T current, Action<T> set, double width = 200)
    {
        var box = new ComboBox { Width = width };
        foreach (var (label, value) in items)
        {
            var item = new ComboBoxItem { Content = label, Tag = value };
            box.Items.Add(item);
            if (EqualityComparer<T>.Default.Equals(value, current)) box.SelectedItem = item;
        }
        if (box.SelectedIndex < 0 && box.Items.Count > 0) box.SelectedIndex = 0;
        box.SelectionChanged += (_, _) => { if (box.SelectedItem is ComboBoxItem { Tag: T v }) set(v); else if (box.SelectedItem is ComboBoxItem { Tag: null }) set(default!); };
        return box;
    }

    private static CheckBox Check(string label, bool value, Action<bool> set)
    {
        var c = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 0, 0, 10) };
        c.Click += (_, _) => set(c.IsChecked == true);
        return c;
    }

    /// <summary>Saves settings and redraws the calendar pages with them.</summary>
    private static void Apply()
    {
        S.Save();
        Fmt.Use24Hour = S.Use24Hour;
        Dates.FirstDay = S.FirstDayOfWeek;
        CalendarStore.Touch(save: false);
    }

    private static IEnumerable<(string, int)> Hours(int from, int to) =>
        Enumerable.Range(from, to - from + 1).Select(h => (Fmt.Time(DateTime.Today.AddHours(h % 24)) + (h == 24 ? " (midnight)" : ""), h));

    // ----- Sections -----

    private static Border Appearance()
    {
        var chips = new WrapPanel();
        foreach (var (mode, label) in new[] { (AppTheme.System, "Match Windows"), (AppTheme.Light, "Light"), (AppTheme.Dark, "Dark") })
        {
            var chip = new RadioButton { Style = Ui.S("ChipRadio"), Content = label, GroupName = "Theme", IsChecked = S.Theme == mode, Margin = new Thickness(0, 0, 6, 0) };
            chip.Checked += (_, _) => App.SetThemePreference(mode);
            chips.Children.Add(chip);
        }
        return Section(Ic.Sun, "Appearance", Row("Theme", chips));
    }

    private static Border CalendarLook()
    {
        var first = Combo(new[] { ("Sunday", DayOfWeek.Sunday), ("Monday", DayOfWeek.Monday), ("Saturday", DayOfWeek.Saturday) }, S.FirstDayOfWeek, v => { S.FirstDayOfWeek = v; Apply(); });
        var time = new WrapPanel();
        foreach (var (h24, label) in new[] { (false, "12-hour (2:30 PM)"), (true, "24-hour (14:30)") })
        {
            var chip = new RadioButton { Style = Ui.S("ChipRadio"), Content = label, GroupName = "Clock", IsChecked = S.Use24Hour == h24, Margin = new Thickness(0, 0, 6, 0) };
            chip.Checked += (_, _) => { S.Use24Hour = h24; Apply(); };
            time.Children.Add(chip);
        }
        var weekNums = Check("Show week numbers", S.ShowWeekNumbers, v => { S.ShowWeekNumbers = v; Apply(); });
        weekNums.Margin = new Thickness(0);
        var start = Combo(Hours(0, 23), S.WorkStartHour, v => { S.WorkStartHour = Math.Min(v, S.WorkEndHour - 1); Apply(); }, 130);
        var end = Combo(Hours(1, 24), S.WorkEndHour, v => { S.WorkEndHour = Math.Max(v, S.WorkStartHour + 1); Apply(); }, 150);
        var hours = new StackPanel { Orientation = Orientation.Horizontal, Children = { start, Ui.Text("to", muted: true).Also(t => t.Margin = new Thickness(10, 0, 10, 0)), end } };
        var days = new WrapPanel();
        foreach (var d in Dates.WeekDays)
        {
            var tb = new ToggleButton { Style = Ui.S("DayToggle"), Content = d.ToString()[..2], IsChecked = S.WorkDays.Contains(d), ToolTip = d.ToString() };
            tb.Click += (_, _) =>
            {
                if (tb.IsChecked == true) { if (!S.WorkDays.Contains(d)) S.WorkDays.Add(d); }
                else S.WorkDays.Remove(d);
                Apply();
            };
            days.Children.Add(tb);
        }
        return Section(Ic.Month, "Calendar",
            Row("First day of the week", first),
            Row("Time", time),
            Row("Week numbers", weekNums),
            Row("Work hours", hours, "Shaded on Day and Week; used by Find a time."),
            Row("Work days", days));
    }

    private static Border NewEvents()
    {
        var cal = Combo(CalendarStore.Writable.Select(c => (c.Name, c.Key)), CalendarStore.DefaultCalendar.Key, v => { S.DefaultCalendar = v; S.Save(); });
        var length = Combo(new[] { ("15 minutes", 15), ("30 minutes", 30), ("45 minutes", 45), ("1 hour", 60), ("90 minutes", 90), ("2 hours", 120) }, S.DefaultDurationMinutes, v => { S.DefaultDurationMinutes = v; S.Save(); });
        var reminders = new[] { 0, 5, 10, 15, 30, 60, 120, 1440 }.Select(m => (Fmt.Reminder(m, false), (int?)m)).Prepend(("No reminder", (int?)null));
        var remind = Combo(reminders, S.DefaultReminderMinutes, v => { S.DefaultReminderMinutes = v; S.Save(); });
        var allDayReminders = new[] { 0, 1440, 2880, 10080 }.Select(m => (Fmt.Reminder(m, true), (int?)m)).Prepend(("No reminder", (int?)null));
        var allDay = Combo(allDayReminders, S.DefaultAllDayReminderMinutes, v => { S.DefaultAllDayReminderMinutes = v; S.Save(); });
        var allDayHour = Combo(Hours(5, 20), S.AllDayReminderHour, v => { S.AllDayReminderHour = v; S.Save(); }, 130);
        return Section(Ic.CalendarAdd, "New events",
            Row("Calendar", cal),
            Row("Length", length),
            Row("Reminder", remind),
            Row("All-day reminder", allDay),
            Row("All-day reminders at", allDayHour, "When reminders for all-day events go off."));
    }

    private static Border RemindersCard()
    {
        var sound = Check("Play a sound", S.ReminderSound, v => { S.ReminderSound = v; S.Save(); });
        var startup = Check("Start DayHawk with Windows (minimized), so reminders always show", S.StartWithWindows, v => { S.StartWithWindows = v; S.Save(); SetStartWithWindows(v); });
        var test = new Button { Style = Ui.S("GhostButton"), Content = "Clear dismissed reminders", HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "Let reminders you dismissed show again (if they're still due)" };
        test.Click += (_, _) => { S.DismissedReminders.Clear(); S.Save(); Reminders.Refresh(); Toaster.Show("Dismissed reminders cleared."); };
        return Section(Ic.Alert, "Reminders",
            Ui.Wrap("Reminders pop up in the corner of the screen while DayHawk is open or minimized, with Snooze and Dismiss.", muted: true, size: 12.5, lineHeight: 18).Also(t => t.Margin = new Thickness(0, 0, 0, 12)),
            sound, startup, test);
    }

    public static void SetStartWithWindows(bool on)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (on) key.SetValue("DayHawk", $"\"{Environment.ProcessPath}\" --minimized");
            else key.DeleteValue("DayHawk", false);
        }
        catch (Exception ex) { Toaster.Show("Couldn't change the startup setting: " + ex.Message); }
    }

    private Border CalendarsCard()
    {
        var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var add = new Button { Style = Ui.S("GhostButton"), Margin = new Thickness(0, 0, 8, 0), Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Icon(Ic.Add, 14).Also(i => i.Margin = new Thickness(0, 0, 7, 0)), new TextBlock { Text = "New calendar" } } } };
        add.Click += (_, _) => { if (CalendarDialog.New() != null) DrawCalendars(); };
        var sub = new Button { Style = Ui.S("GhostButton"), Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Icon(Ic.Globe, 14).Also(i => i.Margin = new Thickness(0, 0, 7, 0)), new TextBlock { Text = "Subscribe to a calendar…" } } } };
        sub.Click += (_, _) => { if (CalendarDialog.Subscribe() != null) DrawCalendars(); };
        buttons.Children.Add(add);
        buttons.Children.Add(sub);
        DrawCalendars();
        return Section(Ic.CalendarMultiple, "Your calendars", _calendars, buttons);
    }

    private void DrawCalendars()
    {
        _calendars.Children.Clear();
        foreach (var c in CalendarStore.Calendars.ToList())
        {
            var b = new Button { Style = Ui.S("BaseButton"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(-10, 0, -10, 0), ToolTip = "Edit calendar" };
            var row = new DockPanel();
            row.Children.Add(Ui.Icon(Ic.ChevronRight, 12, "Brush.TextMuted").Also(i => DockPanel.SetDock(i, Dock.Right)));
            row.Children.Add(Ui.Dot(c.Color, 12).Also(d => { d.Margin = new Thickness(0, 0, 12, 0); DockPanel.SetDock(d, Dock.Left); }));
            var texts = new StackPanel();
            texts.Children.Add(Ui.Text(c.Name, size: 13.5));
            string sub = c.IsSubscription ? $"Subscribed · {Dates.Plural(CalendarStore.CountIn(c), "event")}" + (c.RefreshError != null ? " · couldn't update" : "") : Dates.Plural(CalendarStore.CountIn(c), "event");
            if (c.Key == CalendarStore.DefaultCalendar.Key) sub += " · default for new events";
            texts.Children.Add(Ui.Text(sub, muted: true, size: 11.5));
            row.Children.Add(texts);
            b.Content = row;
            b.Click += (_, _) => { CalendarDialog.Edit(c); DrawCalendars(); };
            System.Windows.Automation.AutomationProperties.SetName(b, "Edit " + c.Name);
            _calendars.Children.Add(b);
        }
    }

    private static Border ImportExport()
    {
        var import = new Button { Style = Ui.S("GhostButton"), Margin = new Thickness(0, 0, 8, 8), Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Icon(Ic.Import, 14).Also(i => i.Margin = new Thickness(0, 0, 7, 0)), new TextBlock { Text = "Import .ics…" } } } };
        import.Click += (_, _) => ImportIcs();
        var export = new Button { Style = Ui.S("GhostButton"), Margin = new Thickness(0, 0, 8, 8), Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Icon(Ic.Export, 14).Also(i => i.Margin = new Thickness(0, 0, 7, 0)), new TextBlock { Text = "Export all to .ics…" } } } };
        export.Click += (_, _) => ExportIcs(CalendarStore.MyCalendars.ToList());
        var folder = new Button { Style = Ui.S("GhostButton"), Margin = new Thickness(0, 0, 8, 8), Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Icon(Ic.Folder, 14).Also(i => i.Margin = new Thickness(0, 0, 7, 0)), new TextBlock { Text = "Open data folder" } } } };
        folder.Click += (_, _) => { Directory.CreateDirectory(CalendarStore.Folder); Process.Start(new ProcessStartInfo(CalendarStore.Folder) { UseShellExecute = true }); };
        var samples = new Button { Style = Ui.S("GhostButton"), Margin = new Thickness(0, 0, 8, 8) };
        void SetSampleLabel() => samples.Content = CalendarStore.HasSamples ? "Remove sample events" : "Load sample events";
        SetSampleLabel();
        samples.Click += (_, _) =>
        {
            if (CalendarStore.HasSamples) { if (HawkDialog.Confirm("Remove sample events?", "Only the made-up sample events are removed. Your own events stay.", "Remove")) CalendarStore.RemoveSamples(); }
            else CalendarStore.LoadSamples();
            SetSampleLabel();
        };
        return Section(Ic.Export, "Import, export and data",
            Ui.Wrap("Bring in events from Google Calendar, Outlook or Apple Calendar (.ics files), or save yours to use elsewhere. Your calendar is saved in calendar.json in the data folder, with a backup of the previous version.", muted: true, size: 12.5, lineHeight: 18).Also(t => t.Margin = new Thickness(0, 0, 0, 12)),
            new WrapPanel { Children = { import, export, folder, samples } });
    }

    /// <summary>Picks an .ics file and a calendar to put it in.</summary>
    public static void ImportIcs()
    {
        var open = new OpenFileDialog { Filter = "Calendar files (*.ics)|*.ics|All files|*.*", Title = "Import a calendar" };
        if (open.ShowDialog() != true) return;
        var d = new HawkDialog("Import events", Ic.Import, 420);
        var sp = new StackPanel();
        sp.Children.Add(Ui.Text(Path.GetFileName(open.FileName), size: 13.5, weight: FontWeights.SemiBold).Also(t => t.Margin = new Thickness(0, 0, 0, 12)));
        sp.Children.Add(Ui.Text("Add the events to", muted: true, size: 12.5).Also(t => t.Margin = new Thickness(0, 0, 0, 6)));
        var box = new ComboBox();
        foreach (var c in CalendarStore.Writable) box.Items.Add(new ComboBoxItem { Content = c.Name, Tag = c });
        box.Items.Add(new ComboBoxItem { Content = "A new calendar named after the file", Tag = "new" });
        box.SelectedIndex = 0;
        sp.Children.Add(box);
        d.Body = sp;
        d.AddButton("Cancel", d.Cancel);
        d.AddButton("Import", () => d.Finish(true), primary: true);
        if (!d.Ask()) return;
        try
        {
            CalendarInfo into;
            if (box.SelectedItem is ComboBoxItem { Tag: CalendarInfo c }) into = c;
            else
            {
                into = new CalendarInfo { Name = Path.GetFileNameWithoutExtension(open.FileName), Color = SampleData.Colors[CalendarStore.Calendars.Count * 5 % SampleData.Colors.Length] };
                CalendarStore.Calendars.Add(into);
            }
            var (added, skipped) = Ics.ImportFile(open.FileName, into);
            HawkDialog.Info("Import finished", $"Added {Dates.Plural(added, "event")} to {into.Name}." + (skipped > 0 ? $" {Dates.Plural(skipped, "event")} couldn't be read and {(skipped == 1 ? "was" : "were")} skipped." : ""), Ic.CheckCircle);
        }
        catch (Exception ex) { HawkDialog.Info("Couldn't import", ex.Message, Ic.Warning); }
    }

    public static void ExportIcs(List<CalendarInfo> calendars)
    {
        var save = new SaveFileDialog { Filter = "Calendar files (*.ics)|*.ics", FileName = (calendars.Count == 1 ? calendars[0].Name : "DayHawk") + ".ics", Title = "Export to .ics" };
        if (save.ShowDialog() != true) return;
        try
        {
            Ics.ExportFile(save.FileName, calendars);
            Toaster.Show($"Saved {Path.GetFileName(save.FileName)}.");
        }
        catch (Exception ex) { HawkDialog.Info("Couldn't export", ex.Message, Ic.Warning); }
    }

    private static Border LinkedCard()
    {
        var preview = Check("Show sample dates from Bytehawk apps (preview)", S.ShowLinkedSamples, v => { S.ShowLinkedSamples = v; S.Save(); CalendarStore.RefreshLinked(); });
        var open = new Button { Style = Ui.S("LinkButton"), Content = "Open Linked apps", HorizontalAlignment = HorizontalAlignment.Left };
        open.Click += (_, _) => MainWindow.Instance?.GoTo("linked");
        var server = Ui.SoonButton("DayHawk Server (sync between PCs)", Ic.Cloud, "Set up DayHawk Server");
        server.HorizontalAlignment = HorizontalAlignment.Left;
        server.Margin = new Thickness(0, 10, 0, 0);
        return Section(Ic.CalendarLink, "Linked apps and sync",
            Ui.Wrap("Linking with TaskHawk, PlanHawk and the other Bytehawk apps is on its way. Until then you can preview how their dates will look.", muted: true, size: 12.5, lineHeight: 18).Also(t => t.Margin = new Thickness(0, 0, 0, 12)),
            preview, open, server);
    }

    private static Border Shortcuts()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var list = new[]
        {
            ("Ctrl+N", "New event"), ("Ctrl+F", "Search"), ("Ctrl+T", "Today"), ("Ctrl+1 … 5", "Day, Week, Month, Year, Agenda"),
            ("← / →", "Previous / next day, week or year"), ("Arrow keys", "Move the picked day (Month)"), ("Page Up / Down", "Previous / next month"),
            ("Ctrl+Z", "Undo the last delete or move"), ("Ctrl+Enter", "Save in the event editor"), ("Ctrl+scroll", "Zoom Day and Week"), ("Ctrl+,", "Settings"),
        };
        for (int i = 0; i < list.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition());
            grid.Children.Add(Ui.Chip(list[i].Item1).Also(c => c.Margin = new Thickness(0, 0, 0, 6)).At(0, i));
            grid.Children.Add(Ui.Text(list[i].Item2, size: 13).At(1, i));
        }
        return Section(Ic.Grid, "Keyboard shortcuts", grid);
    }

    private static Border About()
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(new Image { Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/dayhawk.png")), Width = 44, Height = 44, Margin = new Thickness(0, 0, 14, 0) });
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(Ui.Text($"DayHawk {App.VersionText}", size: 15, weight: FontWeights.SemiBold));
        texts.Children.Add(Ui.Text("© Bytehawk Studio · MIT License", muted: true, size: 12.5));
        sp.Children.Add(texts);
        return Section(Ic.Info, "About", sp);
    }
}
