<p align="center"><img src="assets/dayhawk-256.png" width="128" alt="DayHawk icon"></p>

# DayHawk

A free calendar for Windows from **Bytehawk Studio**, part of the Hawk suite. Use it on its own, or link it with the calendars and dates in your other Bytehawk apps (TaskHawk due dates, PlanHawk milestones, NoteHawk reminders, InboxHawk meetings, GuardHawk inspections, LedgerHawk bills, BoardHawk cards and more) so everything is on one calendar and stays in sync. It uses Bytehawk's Hawkline look (the same left sidebar as GuardHawk, LedgerHawk, NoteHawk and the other Hawk apps).

> **Early preview shell (0.1.0):** a made-up sample calendar you can browse on the Home, Month, Agenda and Linked apps pages. Adding events, saving, linking your real Bytehawk apps and the other sections are marked coming soon.

## What works

- **Home:** today's events, the next 7 days, a mini month, what your linked apps have due in the next two weeks, and anything overdue.
- **Month:** six weeks at a glance with each day's events (as many as fit, then "+N more"). Click a day to see its schedule on the right, or click an event for its details: time, place, calendar, repeat, notes and, for linked items, which app it came from and what syncing does. Page through months, jump to today, and use the mini calendar.
- **Agenda:** the next 30 days as one list grouped by day. Show everything, just your calendars or just what Bytehawk apps bring in, and hide repeating events.
- **Linked apps:** every Bytehawk app DayHawk can link with, what it brings in and what two-way sync sends back. Each app's switch shows or hides its sample dates.
- **Calendars in the sidebar:** click any calendar (yours or a linked app's) to show or hide it everywhere.
- 12-hour times, weeks starting on Sunday, light and dark mode.
- Day, Week, Year, Find a time and Settings pages show what's planned for them.

### Shortcuts

| Key | Does |
|---|---|
| Ctrl+T | Go to today on the Month page |
| Left / Right / Up / Down | Move the picked day (Month) |
| Page Up / Page Down | Previous / next month |
| T | Today (Month) |
| Esc | Close an event's details |
| Ctrl+N / Ctrl+F | New event / search (coming soon) |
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

Only apps you actually have are offered, and you pick which lists, projects, notebooks, boards or sites to bring in. Unlinking never deletes anything in the other app.

## Planned

- Adding, editing and deleting events, with reminders and repeats
- Day, Week and Year views, drag to create and move events
- Real linking with the Bytehawk apps above
- Import and export .ics, subscribe to Google, Outlook and iCloud calendars, holiday calendars
- Find a time and booking links
- DayHawk Server (self-hosted) to keep DayHawk the same on every PC

## Run it

- **Installer:** `DayHawk-<version>-Setup.exe` from Releases (or through the Bytehawk Studio Launcher).
- **Portable:** `DayHawk-<version>-win-x64.zip`. Unzip and run `DayHawk.exe`.
- **From source:** install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), then double-click `run.bat`.
- **Build the exe, zip and installer:** `.\build.ps1` (needs Inno Setup 6: `winget install JRSoftware.InnoSetup`).

## Project layout

| Path | What |
|---|---|
| `src/DayHawk.Desktop` | WPF (.NET 8) app |
| `src/DayHawk.Desktop/Models/CalendarData.cs` | calendars, events, the linkable Bytehawk apps and the sample calendar |
| `src/DayHawk.Desktop/Models/ModuleCatalog.cs` | every sidebar section and its planned features |
| `src/DayHawk.Desktop/Views/MonthView.cs` | the Month page |
| `src/DayHawk.Desktop/Views/LinkedAppsView.cs` | the Linked apps page |
| `src/DayHawk.Desktop/Services/SelfTest.cs` | `DayHawk.exe --self-test <file>`, run by CI |
| `tools/make_icon.py` | draws the app icon |
| `tools/make_icon_font.py` | builds the icon font from Fluent UI System Icons (MIT) |
| `installer/DayHawk.iss` | Inno Setup installer |

Releasing: bump `<Version>` in the .csproj and push to `main`; CI builds, self-tests, test-installs and publishes the GitHub Release.

© 2026 Bytehawk Studio. MIT License.
