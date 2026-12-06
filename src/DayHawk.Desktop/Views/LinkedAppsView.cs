using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DayHawk.Models;
using DayHawk.Services;

namespace DayHawk.Views;

/// <summary>Linked apps: every Bytehawk app with dates DayHawk can show, what each one brings in, what syncing sends
/// back, and a switch to show its sample calendar. Real linking is coming soon.</summary>
public sealed class LinkedAppsView : UserControl
{
    private readonly List<CheckBox> _switches = [];

    public int CardCount { get; private set; }

    public LinkedAppsView()
    {
        var root = new StackPanel();

        // Title
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 22) };
        var tile = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 16, 0) };
        tile.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
        tile.Child = Ui.Icon(Ic.CalendarLink, 24, "Brush.Accent").Also(i => i.HorizontalAlignment = HorizontalAlignment.Center);
        header.Children.Add(tile);
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(new TextBlock { Text = "Linked apps", Style = Ui.S("PageTitle") });
        titleRow.Children.Add(Ui.Pill("PREVIEW").Also(p => p.Margin = new Thickness(12, 0, 0, 0)));
        titles.Children.Add(titleRow);
        titles.Children.Add(new TextBlock { Text = ModuleCatalog.Linked.Tagline, Style = Ui.S("Muted"), FontSize = 14, Margin = new Thickness(0, 4, 0, 0) });
        header.Children.Add(titles);
        root.Children.Add(header);

        root.Children.Add(Explainer());

        // App cards
        var label = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        label.Children.Add(Ui.SoonButton("Linking apps on other PCs through Bytehawk servers", Ic.Cloud, "Link from a server").Also(b => DockPanel.SetDock(b, Dock.Right)));
        label.Children.Add(new TextBlock { Text = "Bytehawk apps", Style = Ui.S("CardTitle"), VerticalAlignment = VerticalAlignment.Center });
        root.Children.Add(label);
        var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, -16, 6) };
        foreach (var app in LinkedApps.All)
        {
            grid.Children.Add(AppCard(app).Also(c => c.Margin = new Thickness(0, 0, 16, 16)));
            CardCount++;
        }
        root.Children.Add(grid);

        root.Children.Add(Planned());
        Content = root;
    }

    private static FrameworkElement Explainer()
    {
        var hero = new Border { CornerRadius = new CornerRadius(18), Padding = new Thickness(28, 24, 28, 24), Margin = new Thickness(0, 0, 0, 24) };
        hero.SetResourceReference(Border.BackgroundProperty, "Brush.Hero");
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var title = new TextBlock { Text = "One calendar for all your Bytehawk apps", FontSize = 22, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap };
        title.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        title.SetResourceReference(TextBlock.ForegroundProperty, "Brush.HeroText");
        text.Children.Add(title);
        text.Children.Add(Ui.Wrap("DayHawk works fine on its own. When you also use TaskHawk, PlanHawk, NoteHawk or another Bytehawk app, link it here and its due dates, milestones, bills and meetings show up on your calendar in their own color. Change something in DayHawk and the app updates too.",
            size: 13.5, lineHeight: 21).Also(t => { t.SetResourceReference(TextBlock.ForegroundProperty, "Brush.HeroMuted"); t.Margin = new Thickness(0, 8, 0, 0); }));
        text.Children.Add(Ui.Wrap("Linking your real apps is coming next. Until then, preview how their dates will look with sample data.",
            size: 12.5, lineHeight: 19).Also(t => { t.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Highlight"); t.Margin = new Thickness(0, 10, 0, 0); }));
        var preview = new CheckBox { Content = "Preview sample dates from Bytehawk apps", IsChecked = App.Settings.ShowLinkedSamples, Margin = new Thickness(0, 12, 0, 0) };
        preview.SetResourceReference(ForegroundProperty, "Brush.HeroText");
        preview.Click += (_, _) => { App.Settings.ShowLinkedSamples = preview.IsChecked == true; App.Settings.Save(); CalendarStore.RefreshLinked(); };
        System.Windows.Automation.AutomationProperties.SetName(preview, "Preview sample dates");
        text.Children.Add(preview);
        grid.Children.Add(text.At(0));

        // A little diagram: three apps flowing into DayHawk and back.
        var flow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var apps = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var app in new[] { LinkedApps.TaskHawk, LinkedApps.PlanHawk, LinkedApps.LedgerHawk })
        {
            var chip = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 6, 12, 6), Margin = new Thickness(0, 3, 0, 3) };
            chip.SetResourceReference(Border.BackgroundProperty, "Brush.SidebarCard");
            chip.Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new TextBlock { Text = app.Glyph, Style = Ui.S("Icon"), FontSize = 14, Foreground = Ui.Hex(app.Color), Margin = new Thickness(0, 0, 8, 0) },
                    Ui.Text(app.Name, size: 12.5, weight: FontWeights.SemiBold, brushKey: "Brush.HeroText"),
                },
            };
            apps.Children.Add(chip);
        }
        flow.Children.Add(apps);
        var arrows = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0) };
        arrows.Children.Add(Ui.Icon(Ic.ArrowRight, 20, "Brush.Highlight"));
        arrows.Children.Add(Ui.Icon(Ic.Sync, 16, "Brush.HeroMuted").Also(i => { i.Margin = new Thickness(2, 6, 0, 0); i.ToolTip = "Two-way sync"; }));
        flow.Children.Add(arrows);
        var day = new Border { Width = 92, Height = 92, CornerRadius = new CornerRadius(20), Padding = new Thickness(10) };
        day.SetResourceReference(Border.BackgroundProperty, "Brush.SidebarCard");
        day.Child = new Image
        {
            Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/dayhawk.png")),
            Width = 64, Height = 64,
        }.Also(img => RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality));
        flow.Children.Add(day);
        grid.Children.Add(flow.At(2));

        hero.Child = grid;
        return hero;
    }

    private FrameworkElement AppCard(LinkedApp app)
    {
        var cal = CalendarStore.CalendarFor(app);
        bool hasSample = SampleData.LinkedCalendars().Any(c => c.AppName == app.Name);
        var sp = new StackPanel();

        // Top: colored tile, name and kind, status
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var tint = (Color)ColorConverter.ConvertFromString(app.Color);
        var icon = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 14, 0), Background = new SolidColorBrush(Color.FromArgb(36, tint.R, tint.G, tint.B)) };
        icon.Child = new TextBlock { Text = app.Glyph, Style = Ui.S("Icon"), FontSize = 20, Foreground = Ui.Hex(app.Color), HorizontalAlignment = HorizontalAlignment.Center };
        DockPanel.SetDock(icon, Dock.Left);
        top.Children.Add(icon);
        var pill = Ui.Pill(cal != null ? "SAMPLE DATA" : "COMING SOON");
        pill.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(pill, Dock.Right);
        top.Children.Add(pill);
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(Ui.Text(app.Name, size: 16, weight: FontWeights.SemiBold));
        names.Children.Add(Ui.Text(app.Kind, muted: true, size: 12.5));
        top.Children.Add(names);
        sp.Children.Add(top);

        void Line(string glyph, string heading, string text)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            row.Children.Add(Ui.Icon(glyph, 14, "Brush.TextMuted").Also(i => { i.Margin = new Thickness(0, 2, 10, 0); i.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(i, Dock.Left); }));
            var tb = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 19 };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
            tb.Inlines.Add(new System.Windows.Documents.Run(heading + " ") { FontWeight = FontWeights.SemiBold });
            tb.Inlines.Add(new System.Windows.Documents.Run(text));
            row.Children.Add(tb);
            sp.Children.Add(row);
        }
        Line(Ic.Import, "Brings in:", app.BringsIn);
        Line(app.TwoWay ? Ic.Sync : Ic.Eye, app.TwoWay ? "Two-way:" : "Read-only:", app.SendsBack ?? $"Change these in {app.Name}; DayHawk shows them.");

        // Footer: show switch (sample) + link button
        var foot = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        var link = Ui.SoonButton($"Linking {app.Name}", Ic.Link, "Link " + app.Name, "PrimaryButton");
        DockPanel.SetDock(link, Dock.Right);
        foot.Children.Add(link);
        if (cal != null)
        {
            var show = new CheckBox { Content = "Show sample dates", IsChecked = cal.IsVisible, VerticalAlignment = VerticalAlignment.Center, Tag = app };
            show.Click += (_, _) => MainWindow.Instance?.ToggleCalendar(cal);
            System.Windows.Automation.AutomationProperties.SetName(show, $"Show {app.Name} sample dates");
            _switches.Add(show);
            foot.Children.Add(show);
            int upcoming = CalendarStore.Between(DateTime.Today, DateTime.Today.AddDays(31)).Count(e => e.Calendar == cal);
            sp.Children.Add(Ui.Text($"{Dates.Plural(upcoming, "item")} in the next 30 days", muted: true, size: 12).Also(t => t.Margin = new Thickness(24, 6, 0, 0)));
        }
        else
        {
            foot.Children.Add(Ui.Text(hasSample ? "Turn on the preview above to see sample dates." : $"Comes with a future {app.Name} update.", muted: true, size: 12.5));
        }
        sp.Children.Add(foot);

        var card = Ui.Card(sp, new Thickness(20, 18, 20, 16));
        card.VerticalAlignment = VerticalAlignment.Stretch;
        return card;
    }

    /// <summary>Shows or hides an app's sample calendar the same way its switch does (used by the self-test).</summary>
    public static void Toggle(LinkedApp app)
    {
        if (CalendarStore.CalendarFor(app) is CalendarInfo cal) MainWindow.Instance?.ToggleCalendar(cal);
    }

    private static FrameworkElement Planned()
    {
        var feats = new StackPanel();
        feats.Children.Add(new TextBlock { Text = "HOW LINKING WILL WORK", Style = Ui.S("SectionLabel") });
        var grid = new UniformGrid { Columns = 2 };
        foreach (var f in new[]
        {
            "Only Bytehawk apps installed on this PC (or on your Bytehawk servers) are offered",
            "Pick which lists, projects, notebooks, boards or sites to bring in",
            "Each linked calendar keeps its app's color, or pick your own",
            "Two-way sync: changes made in DayHawk go back to the app",
            "Check off tasks, inspections and bills right from the calendar",
            "Open any linked item in its app with one click",
            "Linked items show on Day, Week, Month, Year and Agenda",
            "Works offline and syncs when the other app is available",
            "Unlink an app at any time without losing anything in it",
            "Through DayHawk Server, the same links on every PC",
        })
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 14, 4) };
            row.Children.Add(Ui.Icon(Ic.Check, 11, "Brush.Accent").Also(i => { i.Margin = new Thickness(0, 3, 9, 0); i.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(i, Dock.Left); }));
            row.Children.Add(Ui.Wrap(f));
            grid.Children.Add(row);
        }
        feats.Children.Add(grid);
        return Ui.Card(feats);
    }
}
