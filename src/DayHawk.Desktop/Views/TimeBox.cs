using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Effects;
using DayHawk.Models;

namespace DayHawk.Views;

/// <summary>A time of day you can type ("2:30 pm", "14:30", "2p", "noon") or pick from a list in 15-minute steps.</summary>
public sealed partial class TimeBox : Grid
{
    private readonly TextBox _text = new() { Padding = new Thickness(10, 7, 30, 7) };
    private readonly Popup _popup = new() { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Bottom, PopupAnimation = PopupAnimation.Fade };
    private readonly StackPanel _list = new();
    private readonly ScrollViewer _scroll;
    private TimeSpan _value;

    public event Action? ValueChanged;

    public TimeBox()
    {
        Width = 118;
        Children.Add(_text);
        var drop = new Button { Style = Ui.S("BaseButton"), Padding = new Thickness(6), MinHeight = 26, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 4, 0), Content = Ui.Icon(Ic.Clock, 13, "Brush.TextMuted"), Focusable = false, ToolTip = "Pick a time" };
        drop.Click += (_, _) => Open();
        Children.Add(drop);

        _scroll = new ScrollViewer { MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _list };
        var border = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(4), Margin = new Thickness(0, 4, 8, 10), Child = _scroll, MinWidth = 140, Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = 0.2 } };
        border.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
        border.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        _popup.Child = border;
        _popup.PlacementTarget = this;
        Children.Add(_popup);

        _text.LostKeyboardFocus += (_, _) => Commit();
        _text.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { Commit(); }
            else if (e.Key == Key.Down && Keyboard.Modifiers == ModifierKeys.Alt) { Open(); e.Handled = true; }
            else if (e.Key == Key.Up && Keyboard.Modifiers == ModifierKeys.None) { Value = Round(Value + TimeSpan.FromMinutes(15)); e.Handled = true; }
            else if (e.Key == Key.Down && Keyboard.Modifiers == ModifierKeys.None) { Value = Round(Value - TimeSpan.FromMinutes(15)); e.Handled = true; }
        };
        System.Windows.Automation.AutomationProperties.SetName(_text, "Time");
    }

    public TimeSpan Value
    {
        get => _value;
        set
        {
            var v = TimeSpan.FromMinutes(((int)value.TotalMinutes % 1440 + 1440) % 1440);
            bool changed = v != _value;
            _value = v;
            _text.Text = Fmt.Time(DateTime.Today + v);
            if (changed) ValueChanged?.Invoke();
        }
    }

    public string Text { get => _text.Text; set { _text.Text = value; Commit(); } }

    private static TimeSpan Round(TimeSpan t) => TimeSpan.FromMinutes(Math.Round(t.TotalMinutes / 15) * 15);

    private void Commit()
    {
        if (Parse(_text.Text) is TimeSpan t) Value = t;
        else _text.Text = Fmt.Time(DateTime.Today + _value); // put back what it was
    }

    private void Open()
    {
        _list.Children.Clear();
        Button? current = null;
        for (int m = 0; m < 1440; m += 15)
        {
            var t = TimeSpan.FromMinutes(m);
            var b = new Button { Style = Ui.S("BaseButton"), HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 6, 10, 6), Content = Fmt.Time(DateTime.Today + t) };
            b.SetResourceReference(Control.ForegroundProperty, "Brush.Text");
            if (t == Round(_value)) { b.SetResourceReference(Control.BackgroundProperty, "Brush.AccentSoft"); current = b; }
            b.Click += (_, _) => { Value = t; _popup.IsOpen = false; _text.Focus(); };
            _list.Children.Add(b);
        }
        _popup.IsOpen = true;
        if (current != null)
            Dispatcher.BeginInvoke(() => { current.BringIntoView(); _scroll.ScrollToVerticalOffset(Math.Max(0, _list.Children.IndexOf(current) * 31 - 100)); },
                System.Windows.Threading.DispatcherPriority.Loaded);
    }

    [GeneratedRegex(@"^(\d{1,2})(?:[:.]?(\d{2}))?\s*([ap])?\.?\s*m?\.?$", RegexOptions.IgnoreCase)]
    private static partial Regex TimePattern();

    /// <summary>Reads a typed time. Without AM/PM in 12-hour mode, 1-6 means afternoon (1 → 1:00 PM).</summary>
    public static TimeSpan? Parse(string text)
    {
        var s = text.Trim().ToLowerInvariant();
        if (s is "noon" or "midday") return TimeSpan.FromHours(12);
        if (s is "midnight") return TimeSpan.Zero;
        var m = TimePattern().Match(s);
        if (!m.Success) return null;
        int h = int.Parse(m.Groups[1].Value);
        int min = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
        if (min > 59) return null;
        if (m.Groups[3].Success)
        {
            if (h < 1 || h > 12) return null;
            bool pm = m.Groups[3].Value == "p";
            h = h % 12 + (pm ? 12 : 0);
        }
        else
        {
            if (h > 23) return null;
            if (!Fmt.Use24Hour && h >= 1 && h <= 6) h += 12;
        }
        return new TimeSpan(h, min, 0);
    }
}
