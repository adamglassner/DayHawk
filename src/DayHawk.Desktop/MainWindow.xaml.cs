using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DayHawk.Models;
using DayHawk.Services;
using DayHawk.Views;

namespace DayHawk;

public partial class MainWindow : Window
{
    public static MainWindow? Instance { get; private set; }

    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(2.6) };
    private readonly DispatcherTimer _hourly = new() { Interval = TimeSpan.FromHours(1) };

    /// <summary>The day the Month page has picked (and shows beside the grid).</summary>
    public DateTime SelectedDay { get; set; } = DateTime.Today;

    /// <summary>The event whose details the Month page shows, if any.</summary>
    public CalendarEvent? SelectedEvent { get; set; }

    public MainWindow()
    {
        InitializeComponent();
        Instance = this;
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); HideToast(); _undo = null; };

        NavList.ItemsSource = ModuleCatalog.Sidebar;
        BuildCalendarLists();
        CalendarStore.Changed += OnStoreChanged;

        App.ThemeChanged += OnThemeChanged;
        SourceInitialized += (_, _) => SystemTheme.ApplyTitleBar(this, App.IsDark);
        UpdateThemeButton();
        RestorePlacement();

        Loaded += async (_, _) =>
        {
            if (SelfTest.IsRunning) { Application.Current.Shutdown(await SelfTest.RunAsync(this)); return; }
            if (Screenshots.IsRunning) { Application.Current.Shutdown(await Screenshots.RunAsync(this)); return; }
            if (CalendarStore.LoadError != null)
                HawkDialog.Info("Couldn't read your calendar", $"DayHawk couldn't read calendar.json ({CalendarStore.LoadError}). A copy was kept in the data folder, and DayHawk started with an empty calendar.", Ic.Warning);
            Reminders.Start();
            _ = Ics.RefreshDueAsync();
            _hourly.Tick += async (_, _) => await Ics.RefreshDueAsync();
            _hourly.Start();
        };

        GoTo(App.StartPage ?? "home");
    }

    // ----- Navigation -----

    private string? _currentKey;
    private bool _selecting;

    public string? CurrentKey => _currentKey;

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (_selecting) return; // GoTo is choosing the page itself
        if (sender is FrameworkElement { DataContext: ModuleInfo module } && module.Key != _currentKey)
            Show(module);
    }

    /// <summary>Selects a sidebar section (or Settings) by key. <paramref name="force"/> rebuilds the page even if it's showing.</summary>
    public void GoTo(string key, bool force = false)
    {
        var module = ModuleCatalog.Find(key) ?? ModuleCatalog.Home;
        // Selecting the sidebar item raises Nav_Checked; don't let that build the page a second time.
        _selecting = true;
        try
        {
            if (module == ModuleCatalog.Settings)
                foreach (var m in ModuleCatalog.Sidebar) m.IsSelected = false;
            else
                module.IsSelected = true;
        }
        finally { _selecting = false; }
        if (force || _currentKey != module.Key) Show(module);
    }

    private void Show(ModuleInfo module)
    {
        _currentKey = module.Key;
        FrameworkElement page = MakePage(module);
        SetPage(page);
    }

    private static FrameworkElement MakePage(ModuleInfo module) => module.Key switch
    {
        "home" => new HomeView(),
        "day" => new TimelineView(TimelineView.Mode.Day),
        "week" => new TimelineView(TimelineView.Mode.Week),
        "month" => new MonthView(),
        "year" => new YearView(),
        "agenda" => new AgendaView(),
        "schedule" => new FindTimeView(),
        "linked" => new LinkedAppsView(),
        "search" => new SearchView(),
        "settings" => new SettingsView(),
        _ => new ComingSoonView(module),
    };

    /// <summary>Pages that fill the window (their own scrolling) instead of the usual scrolling page.</summary>
    private static bool FillsWindow(FrameworkElement page) => page is MonthView or TimelineView or YearView;

    /// <summary>Redraws after events or calendars change (Settings redraws itself, so it's left alone).</summary>
    private void OnStoreChanged()
    {
        BuildCalendarLists();
        if (CurrentPage is SettingsView) return;
        // Keep the current scroll position on scrolling pages.
        double offset = PageHost.Content is ScrollViewer sv ? sv.VerticalOffset : 0;
        Refresh();
        if (PageHost.Content is ScrollViewer nsv && offset > 0) Dispatcher.BeginInvoke(() => nsv.ScrollToVerticalOffset(offset), DispatcherPriority.Loaded);
        Reminders.Refresh();
    }

    /// <summary>Opens the Month page on a day, optionally with one event's details showing.</summary>
    public void OpenDay(DateTime day, CalendarEvent? ev = null)
    {
        SelectedDay = day.Date;
        SelectedEvent = ev;
        GoTo("month", force: true);
    }

    /// <summary>Shows or hides a calendar everywhere, keeping the current page and day.</summary>
    public void ToggleCalendar(CalendarInfo calendar)
    {
        if (SelectedEvent != null && SelectedEvent.Calendar == calendar && calendar.IsVisible) SelectedEvent = null;
        CalendarStore.SetVisible(calendar, !calendar.IsVisible);
    }

    /// <summary>Rebuilds the page that's showing (after a calendar is shown or hidden).</summary>
    public void Refresh()
    {
        if (_currentKey == null) return;
        var module = ModuleCatalog.Find(_currentKey);
        if (module == null) return;
        _currentKey = module.Key;
        FrameworkElement page = MakePage(module);
        SetPage(page, animate: false);
    }

    public object? CurrentPage => PageHost.Content is ScrollViewer { Content: ContentControl { Content: var inner } } ? inner : PageHost.Content;

    private void SetPage(FrameworkElement page, bool animate = true)
    {
        // The month grid fills the window; every other page scrolls with the usual Hawkline margins.
        FrameworkElement host = FillsWindow(page)
            ? page
            : new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(40, 32, 40, 36),
                Focusable = false,
                Content = new ContentControl { MaxWidth = 1240, Content = page, Focusable = false },
            };
        PageHost.Content = host;
        if (!animate || SelfTest.IsRunning || Screenshots.IsRunning) return;

        // A short fade-and-rise so page changes feel smooth.
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        host.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        PageShift.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
    }

    // ----- Calendar lists in the sidebar -----

    private void BuildCalendarLists()
    {
        MyCalendarList.Children.Clear();
        foreach (var cal in CalendarStore.MyCalendars) MyCalendarList.Children.Add(CalendarRow(cal));
        SubscriptionList.Children.Clear();
        foreach (var cal in CalendarStore.Subscriptions) SubscriptionList.Children.Add(CalendarRow(cal));
        SubscriptionSection.Visibility = SubscriptionList.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LinkedCalendarList.Children.Clear();
        foreach (var cal in CalendarStore.Linked) LinkedCalendarList.Children.Add(CalendarRow(cal));
        LinkedSection.Visibility = CalendarStore.Linked.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>A sidebar row with a colored check box: click to show or hide the calendar.</summary>
    private Button CalendarRow(CalendarInfo cal)
    {
        var box = new Border
        {
            Width = 16, Height = 16, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(2),
            BorderBrush = Ui.Hex(cal.Color), Background = cal.IsVisible ? Ui.Hex(cal.Color) : System.Windows.Media.Brushes.Transparent,
            Margin = new Thickness(1, 0, 13, 0), VerticalAlignment = VerticalAlignment.Center,
        };
        if (cal.IsVisible)
            box.Child = new TextBlock { Text = Ic.Check, Style = Ui.S("Icon"), FontSize = 10, Foreground = System.Windows.Media.Brushes.White, HorizontalAlignment = HorizontalAlignment.Center };

        var row = new DockPanel();
        if (cal.IsLinked)
        {
            var link = Ui.Icon(cal.Glyph, 12, "Brush.SidebarMuted");
            link.Opacity = 0.8;
            DockPanel.SetDock(link, Dock.Right);
            row.Children.Add(link);
        }
        row.Children.Add(box);
        var name = new TextBlock { Text = cal.Name, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        if (!cal.IsVisible) name.Opacity = 0.6;
        row.Children.Add(name);

        var b = new Button
        {
            Style = (Style)FindResource("SidebarButton"), Content = row, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(14, 7, 14, 7),
            ToolTip = (cal.IsVisible ? "Hide " : "Show ") + cal.Name + (cal.IsLinked ? $" (linked from {cal.App!.Name})" : ""),
        };
        System.Windows.Automation.AutomationProperties.SetName(b, cal.Name);
        b.Click += (_, _) => ToggleCalendar(cal);
        b.ContextMenu = CalendarMenu(cal);
        return b;
    }

    /// <summary>Right-click menu for a calendar in the sidebar.</summary>
    private ContextMenu CalendarMenu(CalendarInfo cal)
    {
        var menu = new ContextMenu();
        void Item(string header, string glyph, Action click)
        {
            var mi = new MenuItem { Header = header, Icon = Ui.Icon(glyph, 14) };
            mi.Click += (_, _) => click();
            menu.Items.Add(mi);
        }
        Item(cal.IsVisible ? "Hide" : "Show", cal.IsVisible ? Ic.EyeOff : Ic.Eye, () => ToggleCalendar(cal));
        Item("Show only this calendar", Ic.Eye, () =>
        {
            foreach (var c in CalendarStore.AllCalendars) c.IsVisible = c == cal;
            CalendarStore.Touch();
        });
        Item("Show all calendars", Ic.CalendarMultiple, () =>
        {
            foreach (var c in CalendarStore.AllCalendars) c.IsVisible = true;
            CalendarStore.Touch();
        });
        if (cal.IsLinked) { menu.Items.Add(new Separator()); Item("Linked apps…", Ic.Link, () => GoTo("linked")); return menu; }
        menu.Items.Add(new Separator());
        if (!cal.ReadOnly) Item($"New event in {cal.Name}", Ic.CalendarAdd, () => { var d = EventDialog.Draft(EventDialog.NextSlot(SelectedDay)); d.CalendarKey = cal.Key; EventDialog.New(d); });
        if (cal.IsSubscription) Item("Update now", Ic.Sync, async () => { var err = await Ics.RefreshAsync(cal); Toaster.Show(err == null ? $"{cal.Name} is up to date." : $"Couldn't update {cal.Name}: {err}"); });
        Item("Edit…", Ic.Settings, () => CalendarDialog.Edit(cal));
        Item("Export to .ics…", Ic.Export, () => SettingsView.ExportIcs([cal]));
        menu.Items.Add(new Separator());
        Item(cal.IsSubscription ? "Unsubscribe" : "Delete…", Ic.Delete, () => CalendarDialog.Delete(cal));
        return menu;
    }

    // ----- Sidebar buttons -----

    private void NewEvent_Click(object sender, RoutedEventArgs e) => NewEvent();
    private void NewCalendar_Click(object sender, RoutedEventArgs e) => CalendarDialog.New();
    private void ManageLinks_Click(object sender, RoutedEventArgs e) => GoTo("linked");
    private void Search_Click(object sender, MouseButtonEventArgs e) => GoTo("search", force: true);

    /// <summary>New event on the picked day (today unless a calendar page has another day picked).</summary>
    public void NewEvent()
    {
        var day = _currentKey is "month" or "day" or "week" ? SelectedDay : DateTime.Today;
        EventDialog.New(EventDialog.Draft(EventDialog.NextSlot(day)));
    }
    private void Settings_Click(object sender, RoutedEventArgs e) => GoTo("settings");
    private void Theme_Click(object sender, RoutedEventArgs e) => App.SetThemePreference(App.IsDark ? AppTheme.Light : AppTheme.Dark);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.N: NewEvent(); e.Handled = true; break;
                case Key.F: GoTo("search", force: true); e.Handled = true; break;
                case Key.T: OpenDay(DateTime.Today); e.Handled = true; break;
                case Key.Z when Keyboard.FocusedElement is not TextBox: Undo(); e.Handled = true; break;
                case Key.D1: SelectedDay = DateTime.Today; GoTo("day", force: true); e.Handled = true; break;
                case Key.D2: GoTo("week", force: true); e.Handled = true; break;
                case Key.D3: GoTo("month", force: true); e.Handled = true; break;
                case Key.D4: GoTo("year", force: true); e.Handled = true; break;
                case Key.D5: GoTo("agenda", force: true); e.Handled = true; break;
                case Key.OemComma: GoTo("settings"); e.Handled = true; break;
            }
        }
        base.OnPreviewKeyDown(e);
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        UpdateThemeButton();
        SystemTheme.ApplyTitleBar(this, App.IsDark);
    }

    private void UpdateThemeButton()
    {
        // Sun when dark (click for light), moon when light (click for dark).
        ThemeGlyph.Text = App.IsDark ? Ic.Sun : Ic.Moon;
        ThemeLabel.Text = App.IsDark ? "Light mode" : "Dark mode";
        ThemeButton.ToolTip = App.IsDark ? "Switch to light mode" : "Switch to dark mode";
    }

    // ----- Toast -----

    private Action? _undo;

    /// <summary>Shows a message with an Undo button (Ctrl+Z also works for a while).</summary>
    public void ShowUndo(string message, Action undo)
    {
        if (SelfTest.IsRunning) { _undo = undo; return; }
        ShowToast(message);
        _undo = undo;
        ToastUndo.Visibility = Visibility.Visible;
        _toastTimer.Interval = TimeSpan.FromSeconds(6);
    }

    public void Undo()
    {
        var u = _undo;
        _undo = null;
        if (u == null) return;
        u();
        ShowToast("Undone.");
    }

    private void ToastUndo_Click(object sender, RoutedEventArgs e) => Undo();

    public void ShowToast(string message)
    {
        ToastUndo.Visibility = Visibility.Collapsed;
        _toastTimer.Interval = TimeSpan.FromSeconds(2.6);
        ToastText.Text = message;
        Toast.Visibility = Visibility.Visible;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Toast.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));
        ToastShift.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void HideToast()
    {
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220));
        fade.Completed += (_, _) => { if (Toast.Opacity == 0) Toast.Visibility = Visibility.Collapsed; };
        Toast.BeginAnimation(OpacityProperty, fade);
    }

    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
    }

    // ----- Window placement -----

    private void RestorePlacement()
    {
        var s = App.Settings;
        if (s.WindowWidth is double w && s.WindowHeight is double h && s.WindowLeft is double l && s.WindowTop is double t)
        {
            // Only restore if it's still on screen
            if (l + 100 < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth && t >= SystemParameters.VirtualScreenTop - 10 &&
                l + w > SystemParameters.VirtualScreenLeft + 100 && t < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 100)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = l; Top = t; Width = Math.Max(w, MinWidth); Height = Math.Max(h, MinHeight);
            }
        }
        if (s.WindowMaximized) WindowState = WindowState.Maximized;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        var s = App.Settings;
        var r = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        s.WindowLeft = r.Left; s.WindowTop = r.Top; s.WindowWidth = r.Width; s.WindowHeight = r.Height;
        s.WindowMaximized = WindowState == WindowState.Maximized;
        s.Save();
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        App.ThemeChanged -= OnThemeChanged;
        CalendarStore.Changed -= OnStoreChanged;
        base.OnClosed(e);
        Application.Current.Shutdown();
    }
}
