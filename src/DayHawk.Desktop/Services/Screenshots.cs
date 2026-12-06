using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DayHawk.Models;
using DayHawk.Views;

namespace DayHawk.Services;

/// <summary>
/// <c>DayHawk.exe --screenshots &lt;folder&gt;</c>: captures every page in light and dark mode as PNGs, then exits.
/// Used by CI to publish screenshots.
/// </summary>
public static class Screenshots
{
    public static string? OutputFolder { get; set; }
    public static bool IsRunning => OutputFolder != null;

    private const double Width = 1440, Height = 920, Scale = 1.25;
    private static int _failures;

    public static async Task<int> RunAsync(MainWindow window)
    {
        Directory.CreateDirectory(OutputFolder!);
        window.WindowState = WindowState.Normal;
        window.Left = 0; window.Top = 0;
        window.Width = Width; window.Height = Height;
        await SelfTest.Idle();

        int n = 1;
        foreach (var mode in new[] { AppTheme.Light, AppTheme.Dark })
        {
            App.ApplyTheme(mode);
            foreach (var module in ModuleCatalog.All)
            {
                window.GoTo(module.Key, force: true);
                await Capture(window, $"{n++:00}-{module.Key}-{mode.ToLowerInvariant()}");
            }
            var soon = CalendarStore.Between(DateTime.Today, DateTime.Today.AddDays(30));
            var linked = soon.First(e => e.App != null);
            window.OpenDay(linked.Start, linked);
            await Capture(window, $"{n++:00}-month-linked-event-{mode.ToLowerInvariant()}");
            var mine = soon.First(e => e.Start.Date > DateTime.Today && e.App == null && e.Repeat == null && e.Location != null);
            window.OpenDay(mine.Start, mine);
            await Capture(window, $"{n++:00}-month-event-{mode.ToLowerInvariant()}");
            window.SelectedDay = DateTime.Today;
            SearchView.LastQuery = "birthday";
            window.GoTo("search", force: true);
            await Capture(window, $"{n++:00}-search-{mode.ToLowerInvariant()}");
            SearchView.LastQuery = "";

            // The event editor and the calendar dialog, drawn off-screen.
            var editing = soon.First(e => e.IsRepeating && e.App == null);
            HawkDialog.TestResponder = d => { CaptureDialog(d, $"{n++:00}-event-dialog-{mode.ToLowerInvariant()}"); return false; };
            EventDialog.Edit(editing);
            HawkDialog.TestResponder = d => { CaptureDialog(d, $"{n++:00}-new-event-dialog-{mode.ToLowerInvariant()}"); return false; };
            EventDialog.New(EventDialog.Draft(EventDialog.NextSlot(DateTime.Today)));
            HawkDialog.TestResponder = d => { CaptureDialog(d, $"{n++:00}-calendar-dialog-{mode.ToLowerInvariant()}"); return false; };
            CalendarDialog.Edit(CalendarStore.MyCalendars.First());
            HawkDialog.TestResponder = null;
            window.OpenDay(DateTime.Today);
        }
        return _failures;
    }

    /// <summary>Lays a dialog out without showing it and saves it as a PNG.</summary>
    private static void CaptureDialog(Window dialog, string name)
    {
        try
        {
            var root = (FrameworkElement)dialog.Content;
            root.Measure(new Size(dialog.Width, double.PositiveInfinity));
            root.Arrange(new Rect(root.DesiredSize));
            root.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)(root.ActualWidth * Scale), (int)(root.ActualHeight * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
            bmp.Render(root);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using var file = File.Create(Path.Combine(OutputFolder!, name + ".png"));
            png.Save(file);
        }
        catch (Exception ex)
        {
            _failures++;
            File.WriteAllText(Path.Combine(OutputFolder!, name + ".error.txt"), ex.ToString());
        }
    }

    private static async Task Capture(Window window, string name)
    {
        try
        {
            await SelfTest.Idle();
            await Task.Delay(150);
            await SelfTest.Idle();
            var root = (FrameworkElement)window.Content;
            var bmp = new RenderTargetBitmap((int)(root.ActualWidth * Scale), (int)(root.ActualHeight * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
            bmp.Render(root);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using var file = File.Create(Path.Combine(OutputFolder!, name + ".png"));
            png.Save(file);
        }
        catch (Exception ex)
        {
            _failures++;
            File.WriteAllText(Path.Combine(OutputFolder!, name + ".error.txt"), ex.ToString());
        }
    }
}
