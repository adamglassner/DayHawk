# Changelog

## 0.2.0 (2026-12-06)

DayHawk is now a working calendar. Everything is saved on your PC (calendar.json in %AppData%\DayHawk, with a backup of the previous version).

- **Events:** a new event editor with title, calendar, all day, start and end (type "2:30 pm" or pick a time), repeat, reminder, place and notes. Edit, duplicate and delete, with Undo (Ctrl+Z).
- **Repeating events:** every day, week (on chosen weekdays), month (on the same date, or the 2nd Tuesday / last Friday) or year, every N days/weeks/months/years, forever, until a date or a number of times. Changing or deleting one asks: only this event, this and following, or all.
- **Reminders:** pop up in the corner of the screen with Snooze, Open and Dismiss; all-day reminders go off at a time you choose. Optionally start DayHawk with Windows so reminders always show.
- **Day and Week views:** hour-by-hour timeline with a current-time line, work hours shaded, overlapping events side by side. Click or drag to add an event, drag to move (to another day too), drag the bottom edge to change the end. Work week option and zoom (Ctrl+scroll).
- **Year view:** twelve months with busy days shaded; click a day or month to open it. Print the year.
- **Month view:** double-click a day to add an event, drag events between days, right-click for more, print the month, week numbers.
- **Calendars:** make, rename, recolor, pick an icon, delete (with Undo); right-click a calendar in the sidebar to show only it, export it or add an event to it.
- **Subscribe to calendars** by .ics address (Google Calendar, Outlook.com, iCloud, holidays, sports, school): updated every few hours, read-only.
- **Import and export .ics** files from and to Google Calendar, Outlook and Apple Calendar (time zones, repeats, exceptions and reminders included).
- **Search** (Ctrl+F) by title, place, notes or calendar.
- **Find a time:** free times of 15 minutes to 3 hours in your work hours over the next days; click one to book it.
- **Settings:** theme, first day of the week, 12- or 24-hour time, week numbers, work hours and days, defaults for new events, reminder options, your calendars and subscriptions, import/export, sample events, shortcuts.
- **Home:** what's next today, the week in numbers, and a welcome card with ways to start when your calendar is empty.
- **Linked apps:** linking with TaskHawk and the other Bytehawk apps is coming next; the sample dates are now a preview you can turn on.
- Keyboard: Ctrl+N new event, Ctrl+1-5 Day/Week/Month/Year/Agenda, Ctrl+T today, arrow keys to move around.

## 0.1.0 (2026-12-05)

First preview: the DayHawk shell in Bytehawk's Hawkline style.

- Hawkline sidebar: New event, search, Home, Day, Week, Month, Year, Agenda, Find a time, Linked apps, your calendars and linked-app calendars (click to show or hide), light/dark mode and Settings.
- Month: a six-week grid with each day's events, the picked day's schedule beside it, event details, paging and a mini calendar.
- Agenda: the next 30 days grouped by day, with filters for your calendars and linked apps.
- Linked apps: TaskHawk, PlanHawk, NoteHawk, InboxHawk, GuardHawk, LedgerHawk, BoardHawk, DeskHawk, RingHawk and DawnHawk, with what each brings in and what two-way sync sends back.
- Home: today, the next 7 days, a mini month, what linked apps have due and anything overdue.
- A sample calendar worked out from today's date. Adding events, saving and real linking are marked coming soon.
