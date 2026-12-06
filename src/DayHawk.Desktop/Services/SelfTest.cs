using System.IO;
using System.Windows;
using System.Windows.Threading;
using DayHawk.Models;
using DayHawk.Views;

namespace DayHawk.Services;

/// <summary>
/// <c>DayHawk.exe --self-test &lt;file&gt;</c>: checks repeat rules, saving and loading, .ics import/export,
/// reminders, editing and deleting (including repeating events), the dialogs, dragging, Find a time and search, then
/// opens every page in light and dark mode. Writes PASS/FAIL lines to the file and exits with the number of failures.
/// Runs on a temporary calendar (with the sample events), never your own.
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
        var at = ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("DayHawk"))?.Trim();
        if (at != null) Lines.Add("      " + at);
    }

    private static async Task Check(string what, Func<Task> action)
    {
        try { await action(); Pass(what); }
        catch (Exception ex) { Fail(what, ex); }
        finally { HawkDialog.TestResponder = null; }
    }

    private static Task CheckSync(string what, Action action) => Check(what, () => { action(); return Task.CompletedTask; });

    private static void Expect(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public static Task Idle() => Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle).Task;

    private static List<DateTime> Starts(RepeatRule r, DateTime start, DateTime from, DateTime to) => r.Starts(start, TimeSpan.FromHours(1), from, to).ToList();

    public static async Task<int> RunAsync(MainWindow window)
    {
        Lines.Add($"DayHawk {App.VersionText} self-test, {DateTime.Now:yyyy-MM-dd h:mm tt}");
        var today = DateTime.Today;

        // ---------------------------------------------------------------
        // Repeat rules
        // ---------------------------------------------------------------
        await CheckSync("repeat: weekly on Mon/Wed/Fri", () =>
        {
            var mon = new DateTime(2026, 11, 30, 9, 30, 0); // a Monday
            var r = new RepeatRule { Frequency = RepeatFrequency.Weekly, Days = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday] };
            var s = Starts(r, mon, mon, mon.AddDays(14));
            Expect(s.Count == 6, $"{s.Count} in two weeks");
            Expect(s[1] == new DateTime(2026, 12, 2, 9, 30, 0), $"second is {s[1]}");
            Expect(r.Describe(mon) == "Every week on Monday, Wednesday and Friday", r.Describe(mon));
            // Skipping ahead must give the same answer as counting from the start.
            var far = Starts(r, mon, mon.AddYears(3), mon.AddYears(3).AddDays(7));
            Expect(far.Count == 3 && far.All(d => d.TimeOfDay == mon.TimeOfDay), $"far ahead: {far.Count}");
        });
        await CheckSync("repeat: monthly by weekday, last weekday, date", () =>
        {
            var start = new DateTime(2026, 12, 9, 19, 0, 0); // 2nd Wednesday of Dec 2026
            var second = new RepeatRule { Frequency = RepeatFrequency.Monthly, MonthWeek = 2 };
            var s = Starts(second, start, start, start.AddMonths(3));
            Expect(s.Count == 3 && s[1] == new DateTime(2027, 1, 13, 19, 0, 0), $"2nd Wednesday: {string.Join(", ", s)}");
            var lastFri = new RepeatRule { Frequency = RepeatFrequency.Monthly, MonthWeek = -1 };
            var f = Starts(lastFri, new DateTime(2026, 12, 25), new DateTime(2026, 12, 1), new DateTime(2027, 3, 1));
            Expect(f.Count == 3 && f[1] == new DateTime(2027, 1, 29) && f[2] == new DateTime(2027, 2, 26), $"last Friday: {string.Join(", ", f)}");
            var on31 = new RepeatRule { Frequency = RepeatFrequency.Monthly };
            var d = Starts(on31, new DateTime(2027, 1, 31), new DateTime(2027, 1, 1), new DateTime(2027, 6, 1));
            Expect(d.Count == 3, $"31st: {d.Count} (Feb, Apr skipped)");
            Expect(second.Describe(start) == "Every month on the 2nd Wednesday", second.Describe(start));
        });
        await CheckSync("repeat: yearly, Feb 29, until, count, interval", () =>
        {
            var leap = new RepeatRule { Frequency = RepeatFrequency.Yearly };
            var y = Starts(leap, new DateTime(2028, 2, 29), new DateTime(2028, 1, 1), new DateTime(2037, 1, 1));
            Expect(y.Count == 3, $"Feb 29 in 2028-2036: {y.Count}");
            var until = new RepeatRule { Frequency = RepeatFrequency.Daily, Until = new DateTime(2026, 12, 10) };
            Expect(Starts(until, new DateTime(2026, 12, 1, 8, 0, 0), new DateTime(2026, 11, 1), new DateTime(2027, 1, 1)).Count == 10, "until");
            var count = new RepeatRule { Frequency = RepeatFrequency.Weekly, Interval = 2, Count = 4, Days = [DayOfWeek.Tuesday] };
            var c = Starts(count, new DateTime(2026, 12, 1), new DateTime(2026, 1, 1), new DateTime(2028, 1, 1));
            Expect(c.Count == 4 && c[3] == new DateTime(2027, 1, 12), $"every 2 weeks x4: {string.Join(", ", c)}");
            Expect(count.Describe(new DateTime(2026, 12, 1)) == "Every 2 weeks on Tuesday, 4 times", count.Describe(new DateTime(2026, 12, 1)));
        });

        // ---------------------------------------------------------------
        // Time typing and formatting
        // ---------------------------------------------------------------
        await CheckSync("time box parsing", () =>
        {
            Expect(TimeBox.Parse("2:30 pm") == new TimeSpan(14, 30, 0), "2:30 pm");
            Expect(TimeBox.Parse("2p") == new TimeSpan(14, 0, 0), "2p");
            Expect(TimeBox.Parse("9") == new TimeSpan(9, 0, 0), "9");
            Expect(TimeBox.Parse("3") == new TimeSpan(15, 0, 0), "3 → 3 PM");
            Expect(TimeBox.Parse("14:45") == new TimeSpan(14, 45, 0), "14:45");
            Expect(TimeBox.Parse("12am") == TimeSpan.Zero, "12am");
            Expect(TimeBox.Parse("noon") == new TimeSpan(12, 0, 0), "noon");
            Expect(TimeBox.Parse("25:00") == null && TimeBox.Parse("lunch") == null, "bad times");
            Expect(Fmt.Time(today.AddHours(14.5)).EndsWith("PM"), "12-hour by default");
            Fmt.Use24Hour = true;
            Expect(Fmt.Time(today.AddHours(14.5)) == "14:30", "24-hour");
            Fmt.Use24Hour = false;
        });

        // ---------------------------------------------------------------
        // Sample data and the store
        // ---------------------------------------------------------------
        await CheckSync("sample data", () =>
        {
            Expect(CalendarStore.Items.Count > 15, $"only {CalendarStore.Items.Count} sample events");
            var month = CalendarStore.Between(today.AddDays(-14), today.AddDays(14));
            Expect(month.Count > 30, $"only {month.Count} events in four weeks");
            foreach (var ev in month)
            {
                Expect(ev.End >= ev.Start, $"{ev.Title} ends before it starts");
                Expect(ev.Overlaps(ev.Start.Date), $"{ev.Title} doesn't show on its own first day");
                Expect(!string.IsNullOrEmpty(ev.TimeText) && !ev.TimeText.Contains("13:"), $"{ev.Title}: \"{ev.TimeText}\"");
            }
            foreach (var cal in CalendarStore.Linked)
                Expect(CalendarStore.Between(today.AddDays(-60), today.AddDays(60)).Any(e => e.Calendar == cal), $"{cal.Name} has no sample items");
            Expect(LinkedApps.All.Select(a => a.Name).Distinct().Count() == LinkedApps.All.Length, "duplicate linked app");
            Expect(Dates.GridStart(new DateTime(2026, 12, 1)) == new DateTime(2026, 11, 29), "December 2026 grid should start on Sunday Nov 29");
            Expect(CalendarStore.Overdue.Any(), "no overdue linked items");
        });

        await CheckSync("save and load", () =>
        {
            int before = CalendarStore.Items.Count;
            var e = EventDialog.Draft(today.AddDays(2).AddHours(15));
            e.Title = "Self-test save";
            e.Repeat = new RepeatRule { Frequency = RepeatFrequency.Monthly, MonthWeek = -1 };
            e.ReminderMinutes = 30;
            CalendarStore.Add(e);
            Expect(File.Exists(CalendarStore.FilePath), "calendar.json not written");
            CalendarStore.Load();
            Expect(CalendarStore.Items.Count == before + 1, $"{CalendarStore.Items.Count} after reload (expected {before + 1})");
            var back = CalendarStore.Items.Single(x => x.Title == "Self-test save");
            Expect(back.Repeat?.MonthWeek == -1 && back.ReminderMinutes == 30, "repeat/reminder not saved");
            CalendarStore.Items.Remove(back);
            CalendarStore.Touch();
            CalendarStore.Load();
            Expect(CalendarStore.Items.Count == before, "delete not saved");
            Expect(File.Exists(CalendarStore.FilePath + ".bak"), "no backup kept");
        });

        await CheckSync("edit a repeating event: this / following / all", () =>
        {
            var e = new EventItem { Title = "Weekly sync", CalendarKey = "work", Start = today.AddDays(-14).AddHours(10), End = today.AddDays(-14).AddHours(11), Repeat = RepeatRule.Simple(RepeatFrequency.Weekly, today.AddDays(-14)) };
            CalendarStore.Add(e);
            List<CalendarEvent> Occ() => CalendarStore.Between(today.AddDays(-15), today.AddDays(29)).Where(x => x.Title.StartsWith("Weekly sync")).ToList();
            Expect(Occ().Count == 7, $"{Occ().Count} occurrences");

            // Only this one: moves an hour later as a one-off.
            var third = Occ()[2];
            var edited = third.Item.Clone();
            edited.Start = third.Start.AddHours(1);
            edited.End = third.End.AddHours(1);
            edited.Title = "Weekly sync (moved)";
            CalendarStore.Update(third, edited, EditScope.This);
            var after = Occ();
            Expect(after.Count == 7 && after.Count(x => x.Title == "Weekly sync (moved)") == 1 && !after[2].IsRepeating, "this-only edit");

            // This and following: renames from the fifth on.
            var fifth = after.Where(x => x.IsRepeating).ElementAt(3);
            var renamed = fifth.Item.Clone();
            renamed.Start = fifth.Start; // the editor always works on the occurrence's times
            renamed.End = fifth.End;
            renamed.Title = "Weekly sync v2";
            CalendarStore.Update(fifth, renamed, EditScope.Following);
            after = Occ();
            Expect(after.Count == 7 && after.Count(x => x.Title == "Weekly sync v2") == 3, $"following edit: {string.Join(", ", after.Select(x => x.Title))}");

            // All: on the v2 series, change the place.
            var v2 = after.First(x => x.Title == "Weekly sync v2");
            var placed = v2.Item.Clone();
            placed.Start = v2.Start;
            placed.End = v2.End;
            placed.Location = "Room 9";
            CalendarStore.Update(v2, placed, EditScope.All);
            Expect(Occ().Where(x => x.Title == "Weekly sync v2").All(x => x.Location == "Room 9") && Occ().Count == 7, "all edit");

            // Delete one, then the rest, then undo.
            var snapshot = CalendarStore.Snapshot();
            CalendarStore.Delete(Occ().First(x => x.Title == "Weekly sync v2"), EditScope.This);
            Expect(Occ().Count == 6, "delete this");
            CalendarStore.Delete(Occ().First(x => x.Title == "Weekly sync"), EditScope.All);
            Expect(Occ().All(x => x.Title != "Weekly sync"), "delete all");
            CalendarStore.Restore(snapshot);
            Expect(Occ().Count == 7, "restore (undo)");
            CalendarStore.Items.RemoveAll(x => x.Title.StartsWith("Weekly sync"));
            CalendarStore.Touch();
        });

        await CheckSync("all-day and multi-day events", () =>
        {
            var e = new EventItem { Title = "Trip", CalendarKey = "family", Start = today.AddDays(3), End = today.AddDays(5), AllDay = true };
            CalendarStore.Add(e);
            Expect(CalendarStore.On(today.AddDays(3)).Any(x => x.Title == "Trip") && CalendarStore.On(today.AddDays(5)).Any(x => x.Title == "Trip"), "not on every day");
            Expect(!CalendarStore.On(today.AddDays(6)).Any(x => x.Title == "Trip"), "shows a day too long");
            var bday = new EventItem { Title = "Anniversary", CalendarKey = "personal", Start = today.AddDays(-365), End = today.AddDays(-365), AllDay = true, Repeat = RepeatRule.Simple(RepeatFrequency.Yearly, today.AddDays(-365)) };
            CalendarStore.Add(bday);
            Expect(CalendarStore.Between(today.AddDays(-1), today.AddDays(400)).Count(x => x.Title == "Anniversary") >= 1, "yearly all-day");
            CalendarStore.Items.Remove(e);
            CalendarStore.Items.Remove(bday);
            CalendarStore.Touch();
        });

        await CheckSync(".ics export and import round trip", () =>
        {
            var mine = CalendarStore.Items.ToList();
            var text = Ics.Write(mine, "Test");
            var back = Ics.Read(text, "personal");
            Expect(back.Events.Count == mine.Count, $"{back.Events.Count} of {mine.Count} came back");
            foreach (var (a, b) in mine.Zip(back.Events))
            {
                Expect(a.Title == b.Title && a.AllDay == b.AllDay, $"{a.Title} changed");
                Expect(a.Start == b.Start && a.End == b.End, $"{a.Title}: {a.Start}–{a.End} came back as {b.Start}–{b.End}");
                Expect(a.Repeat?.Describe(a.Start) == b.Repeat?.Describe(b.Start), $"{a.Title}: repeat \"{a.Repeat?.Describe(a.Start)}\" came back as \"{b.Repeat?.Describe(b.Start)}\"");
                Expect(a.ReminderMinutes == b.ReminderMinutes, $"{a.Title}: reminder {a.ReminderMinutes} came back as {b.ReminderMinutes}");
            }
        });

        await CheckSync(".ics from other apps (time zones, RRULE, EXDATE, alarms)", () =>
        {
            const string sample = "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nX-WR-CALNAME:Imported\r\n" +
                "BEGIN:VEVENT\r\nUID:a1\r\nDTSTART:20270105T150000Z\r\nDTEND:20270105T160000Z\r\nSUMMARY:UTC meeting\\, with comma\r\n" +
                "DESCRIPTION:Line one\\nLine two\r\nBEGIN:VALARM\r\nTRIGGER:-PT10M\r\nACTION:DISPLAY\r\nEND:VALARM\r\nEND:VEVENT\r\n" +
                "BEGIN:VEVENT\r\nUID:a2\r\nDTSTART;VALUE=DATE:20270101\r\nDTEND;VALUE=DATE:20270102\r\nSUMMARY:New Year\r\nRRULE:FREQ=YEARLY\r\nEND:VEVENT\r\n" +
                "BEGIN:VEVENT\r\nUID:a3\r\nDTSTART;TZID=Eastern Standard Time:20270129T090000\r\nDURATION:PT45M\r\nSUMMARY:Last Friday\r\n" +
                "RRULE:FREQ=MONTHLY;BYDAY=-1FR;COUNT=6\r\nEXDATE;TZID=Eastern Standard Time:20270226T090000\r\nEND:VEVENT\r\n" +
                "BEGIN:VEVENT\r\nUID:a4\r\nDTSTART:20270110T100000\r\nSUMMARY:Cancelled\r\nSTATUS:CANCELLED\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";
            var r = Ics.Read(sample, "personal");
            Expect(r.CalendarName == "Imported", "calendar name");
            Expect(r.Events.Count == 3, $"{r.Events.Count} events (cancelled one should be skipped)");
            var utc = r.Events[0];
            Expect(utc.Title == "UTC meeting, with comma" && utc.Notes == "Line one\nLine two", "escaping");
            Expect(utc.Start == new DateTime(2027, 1, 5, 15, 0, 0, DateTimeKind.Utc).ToLocalTime() && utc.ReminderMinutes == 10, "UTC time / alarm");
            var ny = r.Events[1];
            Expect(ny.AllDay && ny.Start == new DateTime(2027, 1, 1) && ny.End == ny.Start && ny.Repeat?.Frequency == RepeatFrequency.Yearly, "all-day yearly");
            var lf = r.Events[2];
            Expect(lf.Repeat?.MonthWeek == -1 && lf.Repeat.Count == 6 && lf.Skipped.Count == 1 && (lf.End - lf.Start) == TimeSpan.FromMinutes(45), "monthly last Friday with an exception");
        });

        await CheckSync("reminders come due", () =>
        {
            var e = new EventItem { Title = "Reminder test", CalendarKey = "personal", Start = DateTime.Now.AddMinutes(10), End = DateTime.Now.AddMinutes(40), ReminderMinutes = 15 };
            CalendarStore.Add(e);
            Expect(Reminders.Due(DateTime.Now).Any(x => x.Title == "Reminder test"), "15-minute reminder for an event in 10 minutes isn't due");
            Expect(!Reminders.Due(DateTime.Now.AddMinutes(-10)).Any(x => x.Title == "Reminder test"), "due too early");
            var key = Reminders.Key(CalendarStore.On(e.Start.Date).First(x => x.Title == "Reminder test"));
            App.Settings.DismissedReminders.Add(key);
            Expect(!Reminders.Due(DateTime.Now).Any(x => x.Title == "Reminder test"), "dismissed reminder still due");
            App.Settings.DismissedReminders.Remove(key);
            CalendarStore.Items.Remove(e);
            CalendarStore.Touch();
        });

        await CheckSync("find a time", () =>
        {
            var s = App.Settings;
            var free = FindTimeView.FreeTimes(TimeSpan.FromMinutes(30), 14, false);
            Expect(free.Count > 0, "no free time in two weeks");
            foreach (var (a, b) in free)
            {
                Expect(b - a >= TimeSpan.FromMinutes(30), "slot too short");
                Expect(a.TimeOfDay >= TimeSpan.FromHours(s.WorkStartHour) && b.TimeOfDay <= TimeSpan.FromHours(s.WorkEndHour), $"outside work hours: {a}");
                Expect(!CalendarStore.On(a.Date).Any(e => !e.AllDay && e.Start < b && e.End > a), $"overlaps an event at {a}");
            }
        });

        await CheckSync("search", () =>
        {
            var hits = CalendarStore.Search("dentist");
            Expect(hits.Count == 1 && hits[0].Title == "Dentist", $"{hits.Count} hits for dentist");
            Expect(CalendarStore.Search("stand-up").Count == 1, "repeating event should be found once");
            Expect(CalendarStore.Search("zzzz nothing").Count == 0, "found nonsense");
        });

        // ---------------------------------------------------------------
        // Dialogs (answered by the test instead of a person)
        // ---------------------------------------------------------------
        await CheckSync("event dialog: new, edit one occurrence, delete", () =>
        {
            HawkDialog.TestResponder = d =>
            {
                var ed = (EventDialog)d;
                ed.TitleBox.Text = "Dialog test";
                ed.LocationBox.Text = "Room 1";
                ed.StartTime.Text = "3:30 pm";
                Expect(ed.Commit(), "save failed");
                return true;
            };
            Expect(EventDialog.New(EventDialog.Draft(today.AddDays(1).AddHours(9))), "New returned false");
            var made = CalendarStore.On(today.AddDays(1)).Single(e => e.Title == "Dialog test");
            Expect(made.Start.TimeOfDay == new TimeSpan(15, 30, 0) && made.End - made.Start == TimeSpan.FromMinutes(App.Settings.DefaultDurationMinutes), $"times: {made.TimeText}");

            var standup = CalendarStore.Between(today, today.AddDays(14)).First(e => e.Title == "Team stand-up");
            HawkDialog.TestResponder = d =>
            {
                var ed = (EventDialog)d;
                ed.TitleBox.Text = "Team stand-up (long)";
                ed.EndTime.Text = "11:00 am";
                Expect(ed.Commit(EditScope.This), "edit failed");
                return true;
            };
            EventDialog.Edit(standup);
            Expect(CalendarStore.On(standup.Start.Date).Any(e => e.Title == "Team stand-up (long)" && !e.IsRepeating), "one-off not made");
            Expect(!CalendarStore.On(standup.Start.Date).Any(e => e.Title == "Team stand-up"), "original occurrence still there");

            Expect(EventDialog.Delete(made, EditScope.All), "delete failed");
            Expect(!CalendarStore.On(today.AddDays(1)).Any(e => e.Title == "Dialog test"), "still there after delete");
            window.Undo();
            Expect(CalendarStore.On(today.AddDays(1)).Any(e => e.Title == "Dialog test"), "undo didn't bring it back");
            HawkDialog.TestResponder = _ => true; // "Delete" in the confirm box
            Expect(EventDialog.Delete(CalendarStore.On(today.AddDays(1)).Single(e => e.Title == "Dialog test")), "delete after confirm");
        });

        await CheckSync("event dialog: custom repeat and validation", () =>
        {
            HawkDialog.TestResponder = d =>
            {
                var ed = (EventDialog)d;
                ed.TitleBox.Text = "Bad times";
                ed.EndDate.SelectedDate = today.AddDays(-5);
                Expect(!ed.Commit(), "saved an event that ends before it starts");
                ed.EndDate.SelectedDate = today.AddDays(1);
                ed.RepeatBox.SelectedIndex = ed.RepeatBox.Items.Count - 1; // Custom…
                ed.IntervalBox.Text = "3";
                ed.EndsBox.SelectedIndex = 2; // after N times
                Expect(ed.Commit(), "custom repeat save failed");
                return true;
            };
            EventDialog.New(EventDialog.Draft(today.AddDays(1).AddHours(8)));
            var made = CalendarStore.Items.Single(e => e.Title == "Bad times");
            Expect(made.Repeat is { Interval: 3, Count: 10 }, $"custom repeat: {made.Repeat?.Describe(made.Start)}");
            CalendarStore.Items.Remove(made);
            CalendarStore.Touch();
        });

        await Check("calendar dialog: new, edit, delete with undo", async () =>
        {
            HawkDialog.TestResponder = d =>
            {
                var cd = (CalendarDialog)d;
                cd.NameBox.Text = "Book club";
                _ = cd.Commit();
                return true;
            };
            var made = CalendarDialog.New();
            Expect(made != null && CalendarStore.Calendars.Contains(made), "not created");
            await Idle();
            HawkDialog.TestResponder = d => { ((CalendarDialog)d).NameBox.Text = "Personal"; _ = ((CalendarDialog)d).Commit(); return false; };
            CalendarDialog.Edit(made!);
            Expect(made!.Name == "Book club", "allowed a duplicate name");
            var ev = EventDialog.Draft(today.AddHours(20));
            ev.Title = "In book club";
            ev.CalendarKey = made.Key;
            CalendarStore.Add(ev);
            Expect(CalendarDialog.Delete(made, ask: false), "delete failed");
            Expect(!CalendarStore.Calendars.Contains(made) && !CalendarStore.Items.Any(e => e.Title == "In book club"), "calendar or its events still there");
            window.Undo();
            Expect(CalendarStore.Calendars.Any(c => c.Key == made.Key) && CalendarStore.Items.Any(e => e.Title == "In book club"), "undo");
            CalendarStore.Calendars.RemoveAll(c => c.Key == made.Key);
            CalendarStore.Items.RemoveAll(e => e.Title == "In book club");
            CalendarStore.Touch();
        });

        // ---------------------------------------------------------------
        // Pages, in light and dark
        // ---------------------------------------------------------------
        foreach (var mode in new[] { AppTheme.Light, AppTheme.Dark })
        {
            App.ApplyTheme(mode);
            foreach (var module in ModuleCatalog.All)
            {
                await Check($"{mode}: {module.Title}", async () =>
                {
                    window.GoTo(module.Key, force: true);
                    await Idle();
                    Expect(window.CurrentPage != null && window.CurrentPage is not ComingSoonView, "no page, or a coming-soon page");
                });
            }

            await Check($"{mode}: Month grid and paging", async () =>
            {
                window.OpenDay(today);
                await Idle();
                var view = window.CurrentPage as MonthView ?? throw new InvalidOperationException("Month not shown");
                Expect(view.CellCount == 42, $"{view.CellCount} day squares");
                Expect(view.Selected == today, "today not picked");
                for (int i = 0; i < 3; i++) { view.Next(); await Idle(); }
                Expect(view.Month == new DateTime(today.Year, today.Month, 1).AddMonths(3), "Next went to the wrong month");
                for (int i = 0; i < 5; i++) { view.Previous(); await Idle(); }
                view.GoToday();
                await Idle();
                Expect(view.Selected == today && view.Month.Month == today.Month, "Today didn't come back");
                Expect(view.ChipCount > 0, "no events drawn this month");
            });

            await Check($"{mode}: pick every event this month", async () =>
            {
                window.OpenDay(today);
                await Idle();
                var view = (MonthView)window.CurrentPage!;
                var start = Dates.GridStart(view.Month);
                for (int i = 0; i < 42; i++)
                {
                    var day = start.AddDays(i);
                    view.Select(day);
                    foreach (var ev in CalendarStore.On(day))
                    {
                        view.Select(day, ev);
                        Expect(view.SelectedEvent == ev, $"couldn't pick {ev.Title}");
                    }
                }
                await Idle();
            });

            await Check($"{mode}: Day and Week", async () =>
            {
                window.SelectedDay = today;
                window.GoTo("week", force: true);
                await Idle();
                var week = window.CurrentPage as TimelineView ?? throw new InvalidOperationException("Week not shown");
                Expect(week.Days.Count is 7 or 5, $"{week.Days.Count} days");
                Expect(week.EventCount > 0, "no events this week");
                week.Next(); week.Previous(); week.GoToday();
                await Idle();
                Expect(week.Days.Contains(today), "Today didn't come back");
                window.SelectedDay = today;
                window.GoTo("day", force: true);
                await Idle();
                var day = window.CurrentPage as TimelineView ?? throw new InvalidOperationException("Day not shown");
                Expect(day.Days.Count == 1 && day.Days[0] == today, "Day isn't today");
                for (int i = 0; i < 7; i++) { day.Next(); await Idle(); }
                window.SelectedDay = today;
            });

            await Check($"{mode}: drag an event to another time", async () =>
            {
                var e = new EventItem { Title = $"Drag me {mode}", CalendarKey = "personal", Start = today.AddDays(2).AddHours(13), End = today.AddDays(2).AddHours(14) };
                CalendarStore.Add(e);
                window.SelectedDay = today.AddDays(2);
                window.GoTo("day", force: true);
                await Idle();
                var view = (TimelineView)window.CurrentPage!;
                var occ = CalendarStore.On(today.AddDays(2)).Single(x => x.Title == e.Title);
                Expect(view.DropForTest(occ, today.AddDays(3).AddHours(9), EditScope.All), "drop refused");
                var moved = CalendarStore.Items.Single(x => x.Title == e.Title);
                Expect(moved.Start == today.AddDays(3).AddHours(9) && moved.End == today.AddDays(3).AddHours(10), $"moved to {moved.Start}");
                window.Undo();
                Expect(CalendarStore.Items.Single(x => x.Title == e.Title).Start == today.AddDays(2).AddHours(13), "undo move");
                CalendarStore.Items.RemoveAll(x => x.Title == e.Title);
                CalendarStore.Touch();
                window.SelectedDay = today;
            });

            await Check($"{mode}: Year", async () =>
            {
                window.SelectedDay = today;
                window.GoTo("year", force: true);
                await Idle();
                var view = window.CurrentPage as YearView ?? throw new InvalidOperationException("Year not shown");
                Expect(view.Year == today.Year && view.BusyDays > 20, $"{view.BusyDays} busy days");
                view.Show(today.Year + 1);
                await Idle();
            });

            await Check($"{mode}: show and hide every calendar", async () =>
            {
                window.GoTo("month", force: true);
                await Idle();
                int before = CalendarStore.Between(today, today.AddDays(30)).Count;
                foreach (var cal in CalendarStore.AllCalendars.ToList())
                {
                    window.ToggleCalendar(cal);
                    await Idle();
                    Expect(!cal.IsVisible, $"{cal.Name} still showing");
                    Expect(CalendarStore.Between(today, today.AddDays(30)).All(e => e.Calendar != cal), $"{cal.Name} events still listed");
                    window.ToggleCalendar(cal);
                    await Idle();
                    Expect(cal.IsVisible, $"{cal.Name} didn't come back");
                }
                Expect(CalendarStore.Between(today, today.AddDays(30)).Count == before, "event count changed after showing everything again");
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

            await Check($"{mode}: Search and Find a time pages", async () =>
            {
                SearchView.LastQuery = "birthday";
                window.GoTo("search", force: true);
                await Idle();
                var search = window.CurrentPage as SearchView ?? throw new InvalidOperationException("Search not shown");
                Expect(search.ResultCount == 3, $"{search.ResultCount} birthdays");
                SearchView.LastQuery = "";
                window.GoTo("schedule", force: true);
                await Idle();
                var find = window.CurrentPage as FindTimeView ?? throw new InvalidOperationException("Find a time not shown");
                Expect(find.SlotCount > 0, "no free time found");
            });

            await Check($"{mode}: Linked apps switches", async () =>
            {
                window.GoTo("linked", force: true);
                await Idle();
                var view = window.CurrentPage as LinkedAppsView ?? throw new InvalidOperationException("Linked apps not shown");
                Expect(view.CardCount == LinkedApps.All.Length, $"{view.CardCount} cards for {LinkedApps.All.Length} apps");
                foreach (var app in LinkedApps.All)
                {
                    var cal = CalendarStore.CalendarFor(app);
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

            await Check($"{mode}: Settings changes", async () =>
            {
                window.GoTo("settings", force: true);
                await Idle();
                App.Settings.FirstDayOfWeek = DayOfWeek.Monday;
                Dates.FirstDay = DayOfWeek.Monday;
                Expect(Dates.GridStart(new DateTime(2026, 12, 1)) == new DateTime(2026, 11, 30), "Monday weeks");
                window.GoTo("month", force: true);
                await Idle();
                App.Settings.FirstDayOfWeek = DayOfWeek.Sunday;
                Dates.FirstDay = DayOfWeek.Sunday;
                App.Settings.Use24Hour = true;
                Fmt.Use24Hour = true;
                window.GoTo("week", force: true);
                await Idle();
                App.Settings.Use24Hour = false;
                Fmt.Use24Hour = false;
            });

            await Check($"{mode}: welcome card on an empty calendar", async () =>
            {
                var saved = CalendarStore.Snapshot();
                CalendarStore.Restore([]);
                window.GoTo("home", force: true);
                await Idle();
                CalendarStore.LoadSamples();
                Expect(CalendarStore.HasSamples, "Load sample events");
                CalendarStore.Restore(saved);
            });

            await Check($"{mode}: toast", async () => { Toaster.Show("Self-test"); await Idle(); });
        }
        Lines.Add(_failures == 0 ? "ALL PASSED" : $"{_failures} FAILED");
        try { File.WriteAllLines(OutputFile!, Lines); } catch { /* nothing else we can do */ }
        try { Directory.Delete(CalendarStore.Folder, true); } catch { }
        return _failures;
    }
}
