using System.Globalization;
using System.IO;
using System.Text.Json;
using DayHawk.Models;

namespace DayHawk.Services;

/// <summary>Day helpers that follow the "first day of the week" setting.</summary>
public static class Dates
{
    /// <summary>Set from Settings at start-up and when it changes.</summary>
    public static DayOfWeek FirstDay { get; set; } = DayOfWeek.Sunday;

    /// <summary>The first day of the week that <paramref name="day"/> is in.</summary>
    public static DateTime WeekStart(DateTime day) => day.Date.AddDays(-(((int)day.DayOfWeek - (int)FirstDay + 7) % 7));

    /// <summary>The first square of a month grid: the week start on or before the 1st.</summary>
    public static DateTime GridStart(DateTime month) => WeekStart(new DateTime(month.Year, month.Month, 1));

    /// <summary>The seven weekdays in display order.</summary>
    public static IEnumerable<DayOfWeek> WeekDays => Enumerable.Range(0, 7).Select(i => (DayOfWeek)(((int)FirstDay + i) % 7));

    public static int WeekNumber(DateTime day) => ISOWeek.GetWeekOfYear(day);

    /// <summary>"Today", "Tomorrow", "Yesterday", "Wednesday" (this week) or "Wed, Dec 9".</summary>
    public static string DayName(DateTime day)
    {
        int diff = (day.Date - DateTime.Today).Days;
        return diff switch
        {
            0 => "Today",
            1 => "Tomorrow",
            -1 => "Yesterday",
            > 1 and < 7 => day.ToString("dddd"),
            _ => day.ToString(day.Year == DateTime.Today.Year ? "ddd, MMM d" : "ddd, MMM d, yyyy"),
        };
    }

    public static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";
}

/// <summary>What changing one occurrence of a repeating event applies to.</summary>
public enum EditScope { Cancel, This, Following, All }

/// <summary>
/// All calendars and events, saved to %AppData%\DayHawk\calendar.json (with calendar.json.bak as the copy before the
/// last save). Pages ask it what's on a day; dialogs change events through it, and <see cref="Changed"/> tells the
/// window to redraw.
/// </summary>
public static class CalendarStore
{
    private sealed class FileData
    {
        public int Version { get; set; } = 1;
        public List<CalendarInfo> Calendars { get; set; } = [];
        public List<EventItem> Events { get; set; } = [];
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>Your own and subscribed calendars (saved).</summary>
    public static List<CalendarInfo> Calendars { get; private set; } = SampleData.DefaultCalendars();

    /// <summary>Events in your own and subscribed calendars (saved).</summary>
    public static List<EventItem> Items { get; private set; } = [];

    /// <summary>Calendars from linked Bytehawk apps (not saved: they come from the apps).</summary>
    public static List<CalendarInfo> Linked { get; private set; } = [];
    private static List<EventItem> _linkedItems = [];

    /// <summary>Raised after anything changes (events, calendars, showing/hiding).</summary>
    public static event Action? Changed;

    public static string Folder { get; set; } = AppSettings.Root;
    public static string FilePath => Path.Combine(Folder, "calendar.json");
    public static string? LoadError { get; private set; }

    /// <summary>True when no calendar file existed yet (Home shows a welcome card).</summary>
    public static bool IsNew { get; private set; }

    // ===================================================================
    // Loading and saving
    // ===================================================================

    public static void Load()
    {
        LoadError = null;
        IsNew = false;
        try
        {
            string? text = File.Exists(FilePath) ? File.ReadAllText(FilePath) : null;
            if (text == null && File.Exists(FilePath + ".bak")) text = File.ReadAllText(FilePath + ".bak");
            if (text != null)
            {
                var data = JsonSerializer.Deserialize<FileData>(text) ?? new FileData();
                Calendars = data.Calendars.Count > 0 ? data.Calendars : SampleData.DefaultCalendars();
                Items = data.Events;
            }
            else
            {
                IsNew = true;
                Calendars = SampleData.DefaultCalendars();
                Items = [];
            }
        }
        catch (Exception ex)
        {
            LoadError = ex.Message;
            Calendars = SampleData.DefaultCalendars();
            Items = [];
            // Keep the unreadable file so nothing is lost.
            try { if (File.Exists(FilePath)) File.Copy(FilePath, FilePath + $".unreadable-{DateTime.Now:yyyyMMdd-HHmmss}", true); } catch { }
        }
        RefreshLinked(notify: false);
        Touch(save: false);
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(new FileData { Calendars = Calendars, Events = Items }, Json));
            if (File.Exists(FilePath)) File.Copy(FilePath, FilePath + ".bak", true);
            File.Move(tmp, FilePath, true);
            IsNew = false;
        }
        catch (Exception ex)
        {
            Toaster.Show("Couldn't save your calendar: " + ex.Message);
        }
    }

    /// <summary>Clears the cache, saves (unless told not to) and raises <see cref="Changed"/>.</summary>
    public static void Touch(bool save = true)
    {
        _dayCache.Clear();
        if (save) Save();
        Changed?.Invoke();
    }

    /// <summary>Builds the sample linked-app calendars when the preview setting is on (real linking comes later).</summary>
    public static void RefreshLinked(bool notify = true)
    {
        var visible = Linked.ToDictionary(c => c.Key, c => c.IsVisible);
        if (App.Settings.ShowLinkedSamples)
        {
            Linked = SampleData.LinkedCalendars();
            foreach (var c in Linked) if (visible.TryGetValue(c.Key, out var v)) c.IsVisible = v;
            _linkedItems = SampleData.LinkedEvents(DateTime.Today);
        }
        else
        {
            Linked = [];
            _linkedItems = [];
        }
        if (notify) Touch(save: false);
    }

    // ===================================================================
    // Calendars
    // ===================================================================

    public static IEnumerable<CalendarInfo> MyCalendars => Calendars.Where(c => !c.IsSubscription);
    public static IEnumerable<CalendarInfo> Subscriptions => Calendars.Where(c => c.IsSubscription);
    public static IEnumerable<CalendarInfo> AllCalendars => Calendars.Concat(Linked);

    /// <summary>Calendars you can add events to.</summary>
    public static IEnumerable<CalendarInfo> Writable => MyCalendars;

    public static CalendarInfo? Find(string key) => AllCalendars.FirstOrDefault(c => c.Key == key);

    public static CalendarInfo? CalendarFor(LinkedApp app) => Linked.FirstOrDefault(c => c.AppName == app.Name);

    /// <summary>The calendar new events go to: the default from Settings, or the first one you can write to.</summary>
    public static CalendarInfo DefaultCalendar =>
        Writable.FirstOrDefault(c => c.Key == App.Settings.DefaultCalendar && c.IsVisible)
        ?? Writable.FirstOrDefault(c => c.IsVisible) ?? Writable.FirstOrDefault() ?? AddDefaultCalendar();

    private static CalendarInfo AddDefaultCalendar()
    {
        var c = SampleData.DefaultCalendars()[0];
        Calendars.Insert(0, c);
        return c;
    }

    public static void SetVisible(CalendarInfo c, bool visible)
    {
        c.IsVisible = visible;
        Touch(save: !c.IsLinked);
    }

    public static void AddCalendar(CalendarInfo c)
    {
        Calendars.Add(c);
        Touch();
    }

    public static void UpdateCalendar(CalendarInfo c) => Touch();

    /// <summary>Deletes a calendar and every event in it.</summary>
    public static void DeleteCalendar(CalendarInfo c)
    {
        Calendars.Remove(c);
        Items.RemoveAll(e => e.CalendarKey == c.Key);
        if (App.Settings.DefaultCalendar == c.Key) { App.Settings.DefaultCalendar = Writable.FirstOrDefault()?.Key ?? "personal"; App.Settings.Save(); }
        Touch();
    }

    public static int CountIn(CalendarInfo c) => Items.Count(e => e.CalendarKey == c.Key);

    // ===================================================================
    // Asking what's on
    // ===================================================================

    private static readonly Dictionary<DateTime, List<CalendarEvent>> _dayCache = [];

    private static IEnumerable<(EventItem Item, CalendarInfo Cal)> Sources()
    {
        var cals = AllCalendars.Where(c => c.IsVisible).ToDictionary(c => c.Key);
        foreach (var e in Items) if (cals.TryGetValue(e.CalendarKey, out var c)) yield return (e, c);
        foreach (var e in _linkedItems) if (cals.TryGetValue(e.CalendarKey, out var c)) yield return (e, c);
    }

    /// <summary>Every occurrence of <paramref name="item"/> that touches [from, to).</summary>
    public static IEnumerable<CalendarEvent> Occurrences(EventItem item, CalendarInfo cal, DateTime from, DateTime to)
    {
        if (item.AllDay)
        {
            // All-day: compare whole days; an event "lasts" until the end of its last day.
            var len = item.End.Date.AddDays(1) - item.Start.Date;
            if (item.Repeat == null)
            {
                if (item.Start.Date < to && item.End.Date.AddDays(1) > from)
                    yield return new CalendarEvent { Item = item, Calendar = cal, Start = item.Start.Date, End = item.End.Date };
                yield break;
            }
            foreach (var s in item.Repeat.Starts(item.Start.Date, len, from, to))
                if (!item.Skipped.Contains(s.Date))
                    yield return new CalendarEvent { Item = item, Calendar = cal, Start = s, End = s + len - TimeSpan.FromDays(1) };
        }
        else
        {
            var len = item.End - item.Start;
            if (item.Repeat == null)
            {
                if (item.Start < to && (item.End > from || (len == TimeSpan.Zero && item.Start >= from)))
                    yield return new CalendarEvent { Item = item, Calendar = cal, Start = item.Start, End = item.End };
                yield break;
            }
            foreach (var s in item.Repeat.Starts(item.Start, len, from, to))
                if (!item.Skipped.Contains(s.Date))
                    yield return new CalendarEvent { Item = item, Calendar = cal, Start = s, End = s + len };
        }
    }

    /// <summary>Showing events that touch [from, to), in order.</summary>
    public static List<CalendarEvent> Between(DateTime from, DateTime to) =>
        Sources().SelectMany(x => Occurrences(x.Item, x.Cal, from, to))
            .OrderBy(e => e.Start).ThenByDescending(e => e.AllDay).ThenBy(e => e.Title).ToList();

    /// <summary>Showing events that touch <paramref name="day"/>: all-day ones first, then by start time.</summary>
    public static List<CalendarEvent> On(DateTime day)
    {
        day = day.Date;
        if (_dayCache.TryGetValue(day, out var cached)) return cached;
        var list = Sources().SelectMany(x => Occurrences(x.Item, x.Cal, day, day.AddDays(1)))
            .OrderByDescending(e => e.AllDay).ThenBy(e => e.Start).ThenBy(e => e.Title).ToList();
        if (_dayCache.Count > 800) _dayCache.Clear();
        _dayCache[day] = list;
        return list;
    }

    /// <summary>Linked items that should have been done by now (looks back 60 days).</summary>
    public static IEnumerable<CalendarEvent> Overdue =>
        Between(DateTime.Today.AddDays(-60), DateTime.Today).Where(e => e.IsOverdue).OrderBy(e => e.End);

    /// <summary>The occurrence of <paramref name="item"/> nearest to today (the next one, or else the last one).</summary>
    public static CalendarEvent? NearestOccurrence(EventItem item)
    {
        var cal = Find(item.CalendarKey);
        if (cal == null) return null;
        var next = Occurrences(item, cal, DateTime.Today, DateTime.Today.AddYears(5)).FirstOrDefault();
        if (next != null) return next;
        return Occurrences(item, cal, item.Start.Date.AddDays(-1), DateTime.Today.AddDays(1)).LastOrDefault();
    }

    /// <summary>Events whose title, place or notes contain every word of <paramref name="text"/>.</summary>
    public static List<CalendarEvent> Search(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];
        var hits = new List<CalendarEvent>();
        foreach (var (item, cal) in Sources())
        {
            string hay = $"{item.Title} {item.Location} {item.Notes} {cal.Name}";
            if (!words.All(w => hay.Contains(w, StringComparison.CurrentCultureIgnoreCase))) continue;
            var occ = item.Repeat == null
                ? new CalendarEvent { Item = item, Calendar = cal, Start = item.AllDay ? item.Start.Date : item.Start, End = item.AllDay ? item.End.Date : item.End }
                : NearestOccurrence(item);
            if (occ != null) hits.Add(occ);
        }
        // Upcoming first (soonest), then past (most recent).
        return hits.OrderBy(e => e.End.Date < DateTime.Today ? 1 : 0)
            .ThenBy(e => e.End.Date < DateTime.Today ? -e.Start.Ticks : e.Start.Ticks).ToList();
    }

    // ===================================================================
    // Changing events
    // ===================================================================

    public static void Add(EventItem item)
    {
        item.Created = item.Updated = DateTime.Now;
        Items.Add(item);
        Touch();
    }

    /// <summary>Saves an edited copy of an event.</summary>
    /// <param name="original">The occurrence that was opened (for repeating events).</param>
    /// <param name="edited">The changed copy (same id).</param>
    /// <param name="scope">For a repeating event: only that occurrence, it and the following ones, or all.</param>
    public static void Update(CalendarEvent original, EventItem edited, EditScope scope)
    {
        if (scope == EditScope.Cancel) return;
        var item = original.Item;
        int index = Items.IndexOf(item);
        if (index < 0) return;
        edited.Updated = DateTime.Now;

        if (item.Repeat == null || scope == EditScope.All)
        {
            // When the whole series is edited from one occurrence, move the series by the same amount the occurrence moved.
            if (item.Repeat != null && scope == EditScope.All)
            {
                var shift = edited.Start - original.Start;
                var newLength = edited.AllDay ? edited.End.Date - edited.Start.Date : edited.End - edited.Start;
                edited.Start = item.Start + shift;
                edited.End = edited.Start + newLength;
                if (shift != TimeSpan.Zero) edited.Skipped = [.. item.Skipped.Select(d => d + shift)];
            }
            Items[index] = edited;
        }
        else if (scope == EditScope.This)
        {
            item.Skipped.Add(original.Start.Date);
            var single = edited.Copy();
            single.Repeat = null;
            single.Skipped = [];
            Items.Add(single);
        }
        else if (scope == EditScope.Following)
        {
            var rest = edited.Copy();
            rest.Skipped = [.. item.Skipped.Where(d => d >= original.Start.Date)];
            if (rest.Repeat != null && item.Repeat.Count is int) rest.Repeat.Count = null; // can't split a count fairly
            if (original.Start.Date <= item.Start.Date) Items[index] = Restamp(rest, item.Id);
            else
            {
                item.Repeat.Until = original.Start.Date.AddDays(-1);
                item.Repeat.Count = null;
                Items.Add(rest);
            }
        }
        Touch();
    }

    private static EventItem Restamp(EventItem e, string id) { e.Id = id; return e; }

    /// <summary>Deletes an event, or for a repeating one: only that occurrence, it and the following ones, or all.</summary>
    public static void Delete(CalendarEvent occurrence, EditScope scope)
    {
        var item = occurrence.Item;
        if (item.Repeat == null || scope == EditScope.All || (scope == EditScope.Following && occurrence.Start.Date <= item.Start.Date))
            Items.Remove(item);
        else if (scope == EditScope.This)
            item.Skipped.Add(occurrence.Start.Date);
        else if (scope == EditScope.Following)
        {
            item.Repeat.Until = occurrence.Start.Date.AddDays(-1);
            item.Repeat.Count = null;
        }
        else return;
        Touch();
    }

    /// <summary>Moves (and optionally resizes) an occurrence: drag and drop on the Month, Day and Week pages.</summary>
    public static void Move(CalendarEvent occurrence, DateTime newStart, DateTime newEnd, EditScope scope)
    {
        var edited = occurrence.Item.Clone();
        edited.Start = newStart;
        edited.End = newEnd;
        Update(occurrence, edited, occurrence.IsRepeating ? scope : EditScope.All);
    }

    /// <summary>Puts back an event exactly as it was (Undo).</summary>
    public static void Restore(List<EventItem> snapshot)
    {
        Items = snapshot;
        Touch();
    }

    public static List<EventItem> Snapshot() => Items.Select(e => e.Clone()).ToList();

    // ===================================================================
    // Samples
    // ===================================================================

    public static bool HasSamples => Items.Any(e => e.IsSample);

    /// <summary>Adds the sample events to your calendars (making any missing default calendar).</summary>
    public static void LoadSamples()
    {
        foreach (var c in SampleData.DefaultCalendars())
            if (Calendars.All(x => x.Key != c.Key)) Calendars.Add(c);
        Items.RemoveAll(e => e.IsSample);
        Items.AddRange(SampleData.MyEvents(DateTime.Today));
        Touch();
    }

    public static void RemoveSamples()
    {
        Items.RemoveAll(e => e.IsSample);
        Touch();
    }

    /// <summary>For the self-test: a clean calendar in a temporary folder, with the samples and the linked preview.</summary>
    public static void ResetForTests(string folder)
    {
        Folder = folder;
        try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch { }
        Calendars = SampleData.DefaultCalendars();
        Items = SampleData.MyEvents(DateTime.Today);
        App.Settings.ShowLinkedSamples = true;
        Linked = [];
        RefreshLinked(notify: false);
        Touch();
    }
}
