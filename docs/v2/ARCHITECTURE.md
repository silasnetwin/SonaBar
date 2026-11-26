# Foundation architecture audit

## Existing system

.NET 10, x64, WPF presentation. AppController coordinates audio, recognition, text processing and insertion. Separate projects own Core, Audio, Transcription, Enhancement, WindowsIntegration, Storage, Models, Meetings and Updater. Storage uses local SQLite WAL for history and aggregate statistics, plus versioned JSON settings. Existing migrations preserve legacy options.

Whisper uses direct whisper.cpp v1.9.4. Parakeet uses NeMo-Speech.cpp v0.1.0 C ABI. Qwen 1.7B uses an authenticated named-pipe Python sidecar. Existing adapters report streaming unsupported. The main dictation path finishes capture before file transcription. Model prewarming during recording already exists. Existing text insertion contains target identity, editable-control and clipboard verification logic deserving preservation and desktop regression tests.

## Migration assessment

Preserve the backend modules and first improve the existing speech path. Microsoft migration guidance requires an inventory of WPF dependencies before a WinUI presentation project. WindowsIntegration uses WPF and Windows Forms, Meetings uses WPF PDF export, and app smoke screenshots use WPF imaging. These dependencies require isolation before a WinUI shell can reuse them safely. Dispatcher, DynamicResource, title-bar and image rendering code need deliberate replacements. A broad namespace conversion would leave these dependencies unresolved.

WinUI adoption remains conditional on measured startup, working set and integration parity. Phase A changes only the inference verification utility. Full build.ps1 also builds native dependencies and bundles a Python runtime. Managed build success alone does not qualify release packaging.


## Desktop milestone

MainWindow retains its existing controller and destination methods. DesktopPages supplies a native WPF navigation rail and two new views. Native window chrome provides resize, maximize, minimize and close. The All pages menu preserves secondary tools.

HistoryRepository creates daily_activity additively with a day/application key. Each Add transaction updates lifetime and daily counts alongside optional history. Date keys use the event's local date. ResetStatistics clears both tables. This stores counts and application identifiers, without transcription text in daily_activity. Historical aggregate backfill is intentionally unavailable because the old statistics schema has no dates.
