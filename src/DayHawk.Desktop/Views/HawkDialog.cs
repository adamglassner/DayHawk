using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>
/// DayHawk's modern dialog: a rounded card with a soft shadow, an icon tile and title, the content, and buttons along
/// the bottom. Esc cancels; Enter presses the main button. Drag it by the title.
/// </summary>
public class HawkDialog : Window
{
    /// <summary>For the self-test: answers dialogs instead of showing them (return the dialog result).</summary>
    public static Func<HawkDialog, bool?>? TestResponder { get; set; }

    private readonly ContentControl _body = new() { Focusable = false };
    private readonly DockPanel _footer = new() { LastChildFill = false, Margin = new Thickness(0, 22, 0, 0) };
    private readonly StackPanel _right = new() { Orientation = Orientation.Horizontal };
    private readonly TextBlock _error = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0), Visibility = Visibility.Collapsed, FontSize = 12.5 };

    public string DialogTitle { get; }

    /// <summary>What the dialog returned to the caller (also set when answered by <see cref="TestResponder"/>).</summary>
    public object? Answer { get; set; }

    public HawkDialog(string title, string glyph, double width = 460)
    {
        DialogTitle = title;
        Title = title;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Width = width + 40;
        ShowInTaskbar = false;
        UseLayoutRounding = true;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13.5;
        var owner = Application.Current?.MainWindow;
        if (owner != null && owner.IsLoaded && owner != this) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(ForegroundProperty, "Brush.Text");

        var card = new Border
        {
            CornerRadius = new CornerRadius(16), Padding = new Thickness(26, 22, 26, 22), Margin = new Thickness(20),
            BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.28, Direction = 270 },
        };
        card.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
        card.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");

        var root = new DockPanel();
        // Header
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 18), Background = Brushes.Transparent };
        var close = new Button { Style = Ui.S("BaseButton"), Padding = new Thickness(7), MinWidth = 30, MinHeight = 30, Content = Ui.Icon(Ic.Dismiss, 12), ToolTip = "Close (Esc)", VerticalAlignment = VerticalAlignment.Top, IsCancel = false };
        close.Click += (_, _) => Cancel();
        System.Windows.Automation.AutomationProperties.SetName(close, "Close");
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var tile = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 0, 14, 0) };
        tile.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
        tile.Child = Ui.Icon(glyph, 18, "Brush.Accent").Also(i => i.HorizontalAlignment = HorizontalAlignment.Center);
        header.Children.Add(tile);
        var t = new TextBlock { Text = title, FontSize = 19, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        t.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        header.Children.Add(t);
        header.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { } };
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        DockPanel.SetDock(_footer, Dock.Bottom);
        DockPanel.SetDock(_right, Dock.Right);
        _footer.Children.Add(_right);
        root.Children.Add(_footer);
        _error.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Danger");
        DockPanel.SetDock(_error, Dock.Bottom);
        root.Children.Add(_error);
        root.Children.Add(_body);
        card.Child = root;
        Content = card;

        Loaded += (_, _) =>
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            card.RenderTransform = new ScaleTransform(0.96, 0.96);
            card.RenderTransformOrigin = new Point(0.5, 0.5);
            card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
            card.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
            card.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
            if (App.IsDark) SystemTheme.ApplyTitleBar(this, true);
        };
    }

    public object? Body { get => _body.Content; set => _body.Content = value; }

    /// <summary>Adds a footer button on the right (in order). The primary one is pressed by Enter.</summary>
    public Button AddButton(string label, Action onClick, bool primary = false, string? glyph = null)
    {
        var b = new Button { Style = Ui.S(primary ? "PrimaryButton" : "GhostButton"), Margin = new Thickness(8, 0, 0, 0), IsDefault = primary, MinWidth = 88 };
        b.Content = glyph == null ? label : new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { Ui.Icon(glyph, 14).Also(i => i.Margin = new Thickness(0, 0, 7, 0)), new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center } },
        };
        b.Click += (_, _) => onClick();
        System.Windows.Automation.AutomationProperties.SetName(b, label);
        _right.Children.Add(b);
        return b;
    }

    /// <summary>Adds a footer button on the left (Delete, and so on).</summary>
    public Button AddLeftButton(string label, Action onClick, bool danger = false, string? glyph = null)
    {
        var b = new Button { Style = Ui.S("GhostButton"), MinWidth = 40 };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        if (glyph != null) row.Children.Add(Ui.Icon(glyph, 14, danger ? "Brush.Danger" : null).Also(i => i.Margin = new Thickness(0, 0, 7, 0)));
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        if (danger) text.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Danger");
        row.Children.Add(text);
        b.Content = row;
        b.Click += (_, _) => onClick();
        System.Windows.Automation.AutomationProperties.SetName(b, label);
        DockPanel.SetDock(b, Dock.Left);
        _footer.Children.Insert(0, b);
        return b;
    }

    public void ShowError(string? message)
    {
        _error.Text = message ?? "";
        _error.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
    }

    public void Finish(bool ok)
    {
        if (_fromTest) { _testResult = ok; return; }
        DialogResult = ok;
    }

    public void Cancel() => Finish(false);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Cancel(); return; }
        base.OnPreviewKeyDown(e);
    }

    private bool _fromTest;
    private bool? _testResult;

    /// <summary>Shows the dialog (or lets the self-test answer it). True if the person pressed the main button.</summary>
    public bool Ask()
    {
        if (TestResponder is { } responder)
        {
            _fromTest = true;
            var r = responder(this);
            return (r ?? _testResult) == true;
        }
        return ShowDialog() == true;
    }

    // ===================================================================
    // Ready-made dialogs
    // ===================================================================

    public static bool Confirm(string title, string message, string ok, bool danger = false, string glyph = Ic.Warning)
    {
        var d = new HawkDialog(title, glyph, 420);
        d.Body = Ui.Wrap(message, size: 13.5, lineHeight: 20);
        d.AddButton("Cancel", d.Cancel);
        var b = d.AddButton(ok, () => d.Finish(true), primary: true);
        if (danger) b.SetResourceReference(BackgroundProperty, "Brush.Danger");
        return d.Ask();
    }

    public static void Info(string title, string message, string glyph = Ic.Info)
    {
        var d = new HawkDialog(title, glyph, 420);
        d.Body = Ui.Wrap(message, size: 13.5, lineHeight: 20);
        d.AddButton("OK", () => d.Finish(true), primary: true);
        d.Ask();
    }

    /// <summary>Asks for one line of text. Null if cancelled.</summary>
    public static string? Prompt(string title, string label, string initial = "", string ok = "OK", string glyph = Ic.Document, string? placeholder = null)
    {
        var d = new HawkDialog(title, glyph, 440);
        var sp = new StackPanel();
        sp.Children.Add(Ui.Text(label, muted: true, size: 12.5).Also(t => t.Margin = new Thickness(0, 0, 0, 6)));
        var box = new TextBox { Text = initial };
        if (placeholder != null) box.ToolTip = placeholder;
        sp.Children.Add(box);
        d.Body = sp;
        d.AddButton("Cancel", d.Cancel);
        d.AddButton(ok, () =>
        {
            if (string.IsNullOrWhiteSpace(box.Text)) { d.ShowError("Please type something first."); return; }
            d.Answer = box.Text.Trim();
            d.Finish(true);
        }, primary: true);
        d.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return d.Ask() ? d.Answer as string ?? box.Text.Trim() : null;
    }

    /// <summary>For a repeating event: change/delete only this one, this and the following ones, or all of them.</summary>
    public static EditScope AskScope(string verb, string title)
    {
        var d = new HawkDialog($"{verb} a repeating event", Ic.Repeat, 440);
        var sp = new StackPanel();
        sp.Children.Add(Ui.Wrap($"\"{title}\" repeats. What should this {verb.ToLowerInvariant()} apply to?", muted: true, size: 13, lineHeight: 19).Also(t => t.Margin = new Thickness(0, 0, 0, 14)));
        var scope = EditScope.Cancel;
        void Option(EditScope s, string label, string sub, string glyph)
        {
            var b = new Button { Style = Ui.S("CardButton"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(14, 11, 14, 11) };
            var row = new DockPanel();
            row.Children.Add(Ui.Icon(glyph, 18, "Brush.Accent").Also(i => { i.Margin = new Thickness(0, 0, 14, 0); DockPanel.SetDock(i, Dock.Left); }));
            var texts = new StackPanel();
            texts.Children.Add(Ui.Text(label, size: 14, weight: FontWeights.SemiBold));
            texts.Children.Add(Ui.Text(sub, muted: true, size: 12));
            row.Children.Add(texts);
            b.Content = row;
            b.Tag = s;
            b.Click += (_, _) => { scope = s; d.Answer = s; d.Finish(true); };
            System.Windows.Automation.AutomationProperties.SetName(b, label);
            sp.Children.Add(b);
        }
        Option(EditScope.This, "Only this event", "The others stay as they are.", Ic.Today);
        Option(EditScope.Following, "This and following events", "Earlier ones stay as they are.", Ic.ArrowRight);
        Option(EditScope.All, "All events", "Every time it repeats.", Ic.CalendarMultiple);
        d.Body = sp;
        d.AddButton("Cancel", d.Cancel);
        return d.Ask() ? (d.Answer as EditScope? ?? scope) : EditScope.Cancel;
    }
}
