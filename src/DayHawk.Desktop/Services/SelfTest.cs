using System.IO;
using System.Windows;
using System.Windows.Threading;
using DayHawk.Models;
using DayHawk.Views;

namespace DayHawk.Services;

/// <summary>
/// <c>DayHawk.exe --self-test &lt;file&gt;</c>: opens every page in light and dark mode, pages through the months, picks
/// every sample event, shows and hides every calendar, writes PASS/FAIL lines to the file and exits with the number of
/// failures. Used by CI.
/// </summary>
public static class SelfTest
{
    public static string? OutputFile { get; set; }
    public static bool IsRunning => OutputFile != null;

    private static readonly List<string> Lines = [];
    private static int _failures;

    public static void RecordUnhandled(Exception ex) => Fail("unhandled", ex);

    private static void Pass(string what) => Lines.Add($"PASS  {what}");

    private static void Fail(string what, Exception ex)
    {
        _failures++;
        Lines.Add($"FAIL  {what}: {ex.GetType().Name}: {ex.Message}");
    }

    private static async Task Check(string what, Func<Task> action)
    {
        try { await action(); Pass(what); }
        catch (Exception ex) { Fail(what, ex); }
    }

    private static void Expect(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public static Task Idle() => Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle).Task;

    public static async Task<int> RunAsync(MainWindow window)
    {
        Lines.Add($"DayHawk {App.VersionText} self-test, {DateTime.Now:yyyy-MM-dd h:mm tt}");

        await Check("sample data", () =>
        {
            Expect(SampleData.Events.Count > 40, $"only {SampleData.Events.Count} sample events");
            Expect(SampleData.On(DateTime.Today).Count > 0 || SampleData.Visible.Any(e => e.Start.Date == DateTime.Today.AddDays(1)), "nothing today or tomorrow");
            foreach (var ev in SampleData.Events)
            {
                Expect(ev.End >= ev.Start, $"{ev.Title} ends before it starts");
                Expect(ev.Overlaps(ev.Start.Date), $"{ev.Title} doesn't show on its own first day");
                Expect(!string.IsNullOrEmpty(ev.TimeText), $"{ev.Title} has no time text");
                Expect(ev.AllDay || ev.ShortTime.Length > 0, $"{ev.Title} has no short time");
                Expect(!ev.TimeText.Contains("00:") && !ev.TimeText.Contains("13:"), $"{ev.Title}: 24-hour time in \"{ev.TimeText}\"");
            }
            foreach (var cal in SampleData.LinkedCalendars)
                Expect(SampleData.Events.Any(e => e.Calendar == cal), $"{cal.Name} has no sample items");
            Expect(SampleData.Apps.Select(a => a.Name).Distinct().Count() == SampleData.Apps.Length, "duplicate linked app");
            Expect(SampleData.GridStart(new DateTime(2026, 12, 1)) == new DateTime(2026, 11, 29), "December 2026 grid should start on Sunday Nov 29");
            return Task.CompletedTask;
        });

        foreach (var mode in new[] { AppTheme.Light, AppTheme.Dark })
        {
            App.ApplyTheme(mode);
            foreach (var module in ModuleCatalog.All)
            {
                await Check($"{mode}: {module.Title}", async () =>
                {
                    window.GoTo(module.Key, force: true);
                    await Idle();
                    Expect(window.CurrentPage != null, "no page shown");
                });
            }

            await Check($"{mode}: Month grid and paging", async () =>
            {
                window.OpenDay(DateTime.Today);
                await Idle();
                var view = window.CurrentPage as MonthView ?? throw new InvalidOperationException("Month not shown");
                Expect(view.CellCount == 42, $"{view.CellCount} day squares");
                Expect(view.Selected == DateTime.Today, "today not picked");
                for (int i = 0; i < 3; i++) { view.Next(); await Idle(); }
                Expect(view.Month == new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(3), "Next went to the wrong month");
                for (int i = 0; i < 5; i++) { view.Previous(); await Idle(); }
                view.GoToday();
                await Idle();
                Expect(view.Selected == DateTime.Today && view.Month.Month == DateTime.Today.Month, "Today didn't come back");
                Expect(view.ChipCount > 0, "no events drawn this month");
            });

            await Check($"{mode}: pick every event this month", async () =>
            {
                window.OpenDay(DateTime.Today);
                await Idle();
                var view = (MonthView)window.CurrentPage!;
                var start = SampleData.GridStart(view.Month);
                for (int i = 0; i < 42; i++)
                {
                    var day = start.AddDays(i);
                    view.Select(day);
                    foreach (var ev in SampleData.On(day))
                    {
                        view.Select(day, ev);
                        Expect(view.SelectedEvent == ev, $"couldn't pick {ev.Title}");
                    }
                }
                await Idle();
            });

            await Check($"{mode}: open an event from Home", async () =>
            {
                var ev = SampleData.Visible.First(e => e.Start.Date >= DateTime.Today && e.App != null);
                window.OpenDay(ev.Start, ev);
                await Idle();
                var view = window.CurrentPage as MonthView ?? throw new InvalidOperationException("Month not shown");
                Expect(view.SelectedEvent == ev && view.Selected == ev.Start.Date, "event not picked on Month");
            });

            await Check($"{mode}: show and hide every calendar", async () =>
            {
                window.GoTo("month", force: true);
                await Idle();
                int before = SampleData.Visible.Count();
                foreach (var cal in SampleData.AllCalendars.ToList())
                {
                    int count = SampleData.Events.Count(e => e.Calendar == cal);
                    window.ToggleCalendar(cal);
                    await Idle();
                    Expect(!cal.IsVisible, $"{cal.Name} still showing");
                    Expect(SampleData.Visible.All(e => e.Calendar != cal), $"{cal.Name} events still listed");
                    window.ToggleCalendar(cal);
                    await Idle();
                    Expect(cal.IsVisible, $"{cal.Name} didn't come back");
                }
                Expect(SampleData.Visible.Count() == before, "event count changed after showing everything again");
            });

            await Check($"{mode}: Agenda filters", async () =>
            {
                window.GoTo("agenda", force: true);
                await Idle();
                var view = window.CurrentPage as AgendaView ?? throw new InvalidOperationException("Agenda not shown");
                int all = view.RowCount;
                Expect(all > 0, "Agenda is empty");
                view.SetFilter(AgendaFilter.MyCalendars);
                int mine = view.RowCount;
                view.SetFilter(AgendaFilter.LinkedApps);
                int linked = view.RowCount;
                Expect(mine + linked == all, $"{mine} + {linked} != {all}");
                Expect(linked > 0, "no linked-app items in the next 30 days");
                view.SetFilter(AgendaFilter.All);
                view.SetHideRepeating(true);
                Expect(view.RowCount < all, "hiding repeating events hid nothing");
                view.SetHideRepeating(false);
                await Idle();
            });

            await Check($"{mode}: Linked apps switches", async () =>
            {
                window.GoTo("linked", force: true);
                await Idle();
                var view = window.CurrentPage as LinkedAppsView ?? throw new InvalidOperationException("Linked apps not shown");
                Expect(view.CardCount == SampleData.Apps.Length, $"{view.CardCount} cards for {SampleData.Apps.Length} apps");
                foreach (var app in SampleData.Apps)
                {
                    var cal = SampleData.CalendarFor(app);
                    if (cal == null) continue;
                    LinkedAppsView.Toggle(app);
                    await Idle();
                    Expect(!cal.IsVisible, $"{app.Name} switch didn't hide it");
                    Expect(window.CurrentPage is LinkedAppsView, "page changed after the switch");
                    LinkedAppsView.Toggle(app);
                    await Idle();
                    Expect(cal.IsVisible, $"{app.Name} switch didn't show it again");
                }
            });

            await Check($"{mode}: toast", async () => { Toaster.Soon("Self-test"); await Idle(); });
        }
        Lines.Add(_failures == 0 ? "ALL PASSED" : $"{_failures} FAILED");
        try { File.WriteAllLines(OutputFile!, Lines); } catch { /* nothing else we can do */ }
        return _failures;
    }
}
