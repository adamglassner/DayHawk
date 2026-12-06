<p align="center"><img src="assets/dayhawk-256.png" width="128" alt="DayHawk icon"></p>

# DayHawk

A free calendar for Windows from **Bytehawk Studio**, part of the Hawk suite. Use it on its own, or link it with the calendars and dates in your other Bytehawk apps (TaskHawk due dates, PlanHawk milestones, NoteHawk reminders, InboxHawk meetings, GuardHawk inspections, LedgerHawk bills, BoardHawk cards and more) so everything is on one calendar and stays in sync. It uses Bytehawk's Hawkline look (the same left sidebar as GuardHawk, LedgerHawk, NoteHawk and the other Hawk apps).

> **0.2.0:** a full working calendar. Linking with the other Bytehawk apps is the next step (you can preview it with sample dates).

## What it does

- **Day, Week, Month, Year and Agenda views.** Day and Week are hour-by-hour: click or drag to add an event, drag to move it (to another day too), drag its bottom edge to change when it ends. Month: double-click a day to add, drag events between days. Year: busy days shaded. Print Month, Year and Agenda.
- **Events** with title, calendar, all day, start and end, place, notes, reminder and repeat. Repeat every day / week (on chosen days) / month (same date, or "2nd Tuesday", "last Friday") / year, every N, until a date or N times. Change or delete one occurrence, this and following, or all. Undo with Ctrl+Z.
- **Reminders** pop up in the corner of the screen with Snooze and Dismiss. Optionally start with Windows so they always show.
- **Calendars** with your own names, colors and icons; show/hide any of them from the sidebar.
- **Subscribe** to online calendars by .ics address (Google, Outlook.com, iCloud, holidays, sports, school).
- **Import and export .ics** files (Google Calendar, Outlook, Apple Calendar).
- **Search** everything (Ctrl+F) and **Find a time** that's free in your work hours.
- **Settings:** light/dark, first day of the week, 12- or 24-hour time, week numbers, work hours and days, defaults for new events.
- Everything is saved on your PC in `%AppData%\DayHawk\calendar.json` (plus a backup of the previous version).

### Shortcuts

| Key | Does |
|---|---|
| Ctrl+N | New event |
| Ctrl+F | Search |
| Ctrl+T | Today |
| Ctrl+1 … Ctrl+5 | Day, Week, Month, Year, Agenda |
| ← / → | Previous / next day, week or year |
| Arrow keys, Page Up / Down | Move the picked day / month (Month) |
| Ctrl+Z | Undo the last delete or move |
| Ctrl+Enter | Save in the event editor |
| Ctrl+scroll | Zoom Day and Week |
| Ctrl+, | Settings |

## Linking with other Bytehawk apps

| App | Brings in | Sync |
|---|---|---|
| TaskHawk | Tasks with a due date | Two-way: check off or move tasks |
| PlanHawk | Milestones and task dates | Two-way: moving a milestone reschedules its project |
| NoteHawk | Reminders and checklist due dates | Two-way |
| InboxHawk | Its calendars and meeting invites | Two-way |
| GuardHawk | Inspections, drills, training and certifications due | Two-way: mark done to open the inspection |
| LedgerHawk | Bills and paydays | Two-way: mark a bill paid |
| BoardHawk | Cards with due dates | Two-way: drag to change the due date |
| DeskHawk | Tickets assigned to you | Read-only |
| RingHawk | Scheduled calls, with a Join button | Two-way |
| DawnHawk | Alarms on the Day and Week views | Two-way |

Coming next. Only apps you actually have will be offered, and you pick which lists, projects, notebooks, boards or sites to bring in. Unlinking never deletes anything in the other app.

## Planned

- Real linking with the Bytehawk apps above (each app gets a small calendar feed DayHawk can read and update)
- DayHawk Server (self-hosted) to keep DayHawk the same on every PC, share calendars, invite people and booking links
- Holiday calendars built in

## Run it

- **Installer:** `DayHawk-<version>-Setup.exe` from Releases (or through the Bytehawk Studio Launcher).
- **Portable:** `DayHawk-<version>-win-x64.zip`. Unzip and run `DayHawk.exe`.
- **From source:** install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), then double-click `run.bat`.
- **Build the exe, zip and installer:** `.\build.ps1` (needs Inno Setup 6: `winget install JRSoftware.InnoSetup`).

## Project layout

| Path | What |
|---|---|
| `src/DayHawk.Desktop` | WPF (.NET 8) app |
| `src/DayHawk.Desktop/Models/CalendarData.cs` | calendars, events, occurrences and the linkable Bytehawk apps |
| `src/DayHawk.Desktop/Models/RepeatRule.cs` | repeating events |
| `src/DayHawk.Desktop/Services/CalendarStore.cs` | saving, loading and what's on each day |
| `src/DayHawk.Desktop/Services/Ics.cs` | .ics import, export and subscriptions |
| `src/DayHawk.Desktop/Views/EventDialog.cs` | the event editor |
| `src/DayHawk.Desktop/Views/TimelineView.cs` | the Day and Week pages |
| `src/DayHawk.Desktop/Views/MonthView.cs` | the Month page |
| `src/DayHawk.Desktop/Views/LinkedAppsView.cs` | the Linked apps page |
| `src/DayHawk.Desktop/Services/SelfTest.cs` | `DayHawk.exe --self-test <file>`, run by CI |
| `tools/make_icon.py` | draws the app icon |
| `tools/make_icon_font.py` | builds the icon font from Fluent UI System Icons (MIT) |
| `installer/DayHawk.iss` | Inno Setup installer |

Releasing: bump `<Version>` in the .csproj and push to `main`; CI builds, self-tests, test-installs and publishes the GitHub Release.

© 2026 Bytehawk Studio. MIT License.
