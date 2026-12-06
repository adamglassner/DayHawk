using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>New calendar / Edit calendar / Subscribe to a calendar: name, color, icon (and the .ics address for
/// subscriptions). Editing also offers Delete.</summary>
public sealed class CalendarDialog : HawkDialog
{
    private readonly CalendarInfo? _existing;
    private readonly bool _subscribe;
    public readonly TextBox NameBox = new();
    public readonly TextBox UrlBox = new();
    private string _color;
    private string _glyph;
    private readonly WrapPanel _colors = new();
    private readonly WrapPanel _glyphs = new();

    public CalendarInfo? Result { get; private set; }

    public static CalendarInfo? New() { var d = new CalendarDialog(null, false); return d.Ask() ? d.Result : null; }
    public static CalendarInfo? Subscribe() { var d = new CalendarDialog(null, true); return d.Ask() ? d.Result : null; }
    public static bool Edit(CalendarInfo c) => new CalendarDialog(c, c.IsSubscription).Ask();

    private CalendarDialog(CalendarInfo? existing, bool subscribe)
        : base(existing != null ? "Edit calendar" : subscribe ? "Subscribe to a calendar" : "New calendar", subscribe ? Ic.Globe : Ic.Calendar, 470)
    {
        _existing = existing;
        _subscribe = subscribe;
        int used = CalendarStore.Calendars.Count;
        _color = existing?.Color ?? SampleData.Colors[(used * 5) % SampleData.Colors.Length];
        _glyph = existing?.Glyph ?? (subscribe ? Ic.Globe : Ic.Calendar);

        var sp = new StackPanel();
        if (subscribe)
        {
            sp.Children.Add(Label("Address of the calendar (.ics)", first: true));
            UrlBox.Text = existing?.Url ?? "";
            UrlBox.ToolTip = "https://… or webcal://… (in Google Calendar: Settings → your calendar → \"Secret address in iCal format\")";
            System.Windows.Automation.AutomationProperties.SetName(UrlBox, "Calendar address");
            sp.Children.Add(UrlBox);
            sp.Children.Add(Ui.Wrap("Works with Google Calendar, Outlook.com, iCloud and any public .ics link (holidays, sports schedules, school calendars). DayHawk checks it every few hours. Subscribed calendars are read-only.",
                muted: true, size: 12, lineHeight: 17).Also(t => t.Margin = new Thickness(0, 6, 0, 0)));
        }
        sp.Children.Add(Label("Name", first: !subscribe));
        NameBox.Text = existing?.Name ?? "";
        System.Windows.Automation.AutomationProperties.SetName(NameBox, "Calendar name");
        sp.Children.Add(NameBox);

        sp.Children.Add(Label("Color"));
        sp.Children.Add(_colors);
        sp.Children.Add(Label("Icon"));
        sp.Children.Add(_glyphs);
        DrawSwatches();

        if (existing != null)
        {
            int count = CalendarStore.CountIn(existing);
            string info = existing.IsSubscription
                ? $"{Dates.Plural(count, "event")} · " + (existing.LastRefresh is DateTime r ? $"updated {Dates.DayName(r).ToLowerInvariant()} at {Fmt.Time(r)}" : "not downloaded yet")
                  + (existing.RefreshError != null ? $"\nLast try failed: {existing.RefreshError}" : "")
                : Dates.Plural(count, "event");
            sp.Children.Add(Ui.Wrap(info, muted: true, size: 12, lineHeight: 17).Also(t => t.Margin = new Thickness(0, 14, 0, 0)));
        }
        Body = sp;

        if (existing != null)
            AddLeftButton(existing.IsSubscription ? "Unsubscribe" : "Delete", DeleteClicked, danger: true, glyph: Ic.Delete);
        AddButton("Cancel", Cancel);
        AddButton(existing != null ? "Save" : subscribe ? "Subscribe" : "Create", () => _ = Commit(), primary: true, glyph: Ic.Check);
        Loaded += (_, _) => { (subscribe && existing == null ? UrlBox : NameBox).Focus(); };
    }

    private static FrameworkElement Label(string text, bool first = false) =>
        Ui.Text(text, muted: true, size: 12.5, weight: FontWeights.SemiBold).Also(t => t.Margin = new Thickness(0, first ? 0 : 14, 0, 6));

    private void DrawSwatches()
    {
        _colors.Children.Clear();
        foreach (var c in SampleData.Colors)
        {
            var b = new ToggleButton { Width = 30, Height = 30, Margin = new Thickness(0, 0, 8, 8), IsChecked = c == _color, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = c };
            b.Template = SwatchTemplate();
            b.Background = Ui.Hex(c);
            b.Click += (_, _) => { _color = c; DrawSwatches(); };
            System.Windows.Automation.AutomationProperties.SetName(b, "Color " + c);
            _colors.Children.Add(b);
        }
        _glyphs.Children.Clear();
        foreach (var g in SampleData.Glyphs)
        {
            var b = new ToggleButton { Style = Ui.S("DayToggle"), IsChecked = g == _glyph, Content = Ui.Icon(g, 15).Also(i => i.Foreground = g == _glyph ? Ui.Hex("#FFFFFF") : Ui.Hex(_color)) };
            b.Click += (_, _) => { _glyph = g; DrawSwatches(); };
            _glyphs.Children.Add(b);
        }
    }

    private static ControlTemplate? _swatch;

    /// <summary>A round color swatch with a ring when picked.</summary>
    private static ControlTemplate SwatchTemplate()
    {
        if (_swatch != null) return _swatch;
        var xaml = """
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ToggleButton">
                <Grid>
                    <Ellipse x:Name="ring" Stroke="{DynamicResource Brush.Text}" StrokeThickness="2" Visibility="Collapsed" />
                    <Ellipse Margin="4" Fill="{TemplateBinding Background}" />
                </Grid>
                <ControlTemplate.Triggers>
                    <Trigger Property="IsChecked" Value="True">
                        <Setter TargetName="ring" Property="Visibility" Value="Visible" />
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
            """;
        _swatch = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        return _swatch;
    }

    /// <summary>Saves the form (also used by the self-test). For subscriptions, downloads the calendar first.</summary>
    public async Task<bool> Commit()
    {
        string name = NameBox.Text.Trim();
        string? url = _subscribe ? UrlBox.Text.Trim() : null;
        if (_subscribe)
        {
            if (string.IsNullOrEmpty(url) || !(url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)))
            { ShowError("Paste an address that starts with https:// or webcal://"); return false; }
            if (name.Length == 0) name = GuessName(url);
        }
        if (name.Length == 0) { ShowError("Give the calendar a name."); return false; }
        if (CalendarStore.AllCalendars.Any(c => c != _existing && c.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase)))
        { ShowError($"There's already a calendar called \"{name}\"."); return false; }

        if (_existing != null)
        {
            bool urlChanged = _existing.Url != url && url != null;
            _existing.Name = name;
            _existing.Color = _color;
            _existing.Glyph = _glyph;
            if (url != null) _existing.Url = url;
            CalendarStore.UpdateCalendar(_existing);
            Result = _existing;
            if (urlChanged) _ = Ics.RefreshAsync(_existing);
            Finish(true);
            return true;
        }

        var cal = new CalendarInfo { Name = name, Color = _color, Glyph = _glyph, Url = url };
        if (_subscribe)
        {
            ShowError(null);
            IsEnabled = false;
            CalendarStore.Calendars.Add(cal);
            var error = await Ics.RefreshAsync(cal);
            IsEnabled = true;
            if (error != null)
            {
                CalendarStore.Calendars.Remove(cal);
                CalendarStore.Items.RemoveAll(e => e.CalendarKey == cal.Key);
                CalendarStore.Touch();
                ShowError("Couldn't download that calendar: " + error);
                return false;
            }
            Toaster.Show($"Subscribed to {name}: {Dates.Plural(CalendarStore.CountIn(cal), "event")}.");
        }
        else CalendarStore.AddCalendar(cal);
        Result = cal;
        Finish(true);
        return true;
    }

    private static string GuessName(string url)
    {
        try
        {
            var u = new Uri(url.Replace("webcal://", "https://", StringComparison.OrdinalIgnoreCase));
            var file = System.IO.Path.GetFileNameWithoutExtension(u.AbsolutePath);
            return string.IsNullOrWhiteSpace(file) || file.Length > 40 || file == "basic" ? u.Host : file.Replace('_', ' ').Replace('-', ' ');
        }
        catch { return "Subscribed calendar"; }
    }

    private void DeleteClicked()
    {
        if (_existing == null) return;
        if (Delete(_existing)) Finish(true);
    }

    /// <summary>Deletes (or unsubscribes from) a calendar after asking, with Undo.</summary>
    public static bool Delete(CalendarInfo cal, bool ask = true)
    {
        if (CalendarStore.MyCalendars.Count() == 1 && !cal.IsSubscription)
        {
            Info("Can't delete", "This is your only calendar. Make another one first.");
            return false;
        }
        int count = CalendarStore.CountIn(cal);
        string what = cal.IsSubscription ? $"Unsubscribe from \"{cal.Name}\"?" : $"Delete \"{cal.Name}\"?";
        string msg = cal.IsSubscription
            ? "Its events will be removed from DayHawk. You can subscribe again at any time."
            : count == 0 ? "It has no events." : $"Its {Dates.Plural(count, "event")} will be deleted too.";
        if (ask && !Confirm(what, msg, cal.IsSubscription ? "Unsubscribe" : "Delete", danger: true, glyph: Ic.Delete)) return false;
        var calendars = CalendarStore.Calendars.ToList();
        var items = CalendarStore.Snapshot();
        CalendarStore.DeleteCalendar(cal);
        MainWindow.Instance?.ShowUndo($"Deleted {cal.Name}", () =>
        {
            CalendarStore.Calendars.Clear();
            CalendarStore.Calendars.AddRange(calendars);
            CalendarStore.Restore(items);
        });
        return true;
    }
}
