# IngestWatcher

A Windows system tray utility that watches all folders named `ingest` under a root directory and automatically renames newly-dropped files with a sequential counter suffix so name collisions never block the drop.

## Why this exists

Outlook (and most mail clients) name dragged-out `.eml` / `.msg` files after the message subject. When you drag a thread of replies into a folder, every file lands as `Re Project Update.eml`, `Re Project Update.eml`, `Re Project Update.eml`... and Windows either prompts you to rename each one or silently refuses the drop after the first.

This is especially painful when you're handing a batch of related emails to an AI agent for processing — you want to drop the whole conversation into an `ingest` folder and walk away, not babysit a rename dialog for every file.

IngestWatcher sits in the tray, watches every folder named `ingest` under a root you choose, and the moment a new file appears it renames it to `Original Name (1).eml`, then `(2)`, `(3)`, and so on. Drag a hundred same-named emails in at once — they all land, all get unique names, no prompts.

**Example:** Drop `Re Project Update.eml` into an ingest folder and it becomes `Re Project Update (1).eml`. The next one becomes `(2)`, then `(3)`, etc.

## How it works

- Recursively finds all folders named `ingest` under a root directory you choose
- Watches each ingest folder for new files (any file type, not just `.eml`)
- On file creation, waits 500ms for the file to finish writing, then renames it with the next available counter
- Automatically picks up new `ingest` folders created under the root after startup

## System tray

- **Green circle** = watching, **Grey circle** = paused
- **Left-click** the icon to toggle watching on/off
- **Right-click** for the context menu:
  - Status display
  - Start / Pause watching
  - Change root folder
  - Open log file
  - Start with Windows toggle
  - Exit

## Install

1. Download `IngestWatcher.exe` (or build from source — see below)
2. If Windows SmartScreen blocks it: right-click the `.exe` → Properties → check **Unblock** → OK
3. Run it — it starts in the system tray
4. Right-click the tray icon → **Change Root Folder...** to select your root directory

## Build from source

Requires .NET 8 SDK.

```
dotnet publish -c Release
```

Output: `bin\Release\net8.0-windows\win-x64\publish\IngestWatcher.exe`

The build is configured for a single self-contained executable — no .NET runtime install required on the target machine.

## Uninstall

1. Right-click tray icon → Exit
2. Delete `IngestWatcher.exe`
3. Delete `%APPDATA%\IngestWatcher` (config and log files)
4. If you enabled "Start with Windows", uncheck it before exiting and the registry entry is cleaned up automatically — or delete `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run\IngestWatcher` manually via `regedit`

## Configuration

Stored in `%APPDATA%\IngestWatcher\config.json`:

```json
{
  "RootFolder": "C:\\Users\\you\\Documents",
  "IsWatching": true
}
```

## Log

Stored in `%APPDATA%\IngestWatcher\log.txt`, capped at 10,000 lines (oldest entries are trimmed automatically).

## Permissions and what it touches

IngestWatcher runs as a normal user (no admin / UAC elevation). It only touches:

- The folder you point it at (read directory listing, rename files inside `ingest` subfolders)
- `%APPDATA%\IngestWatcher\` for its own config and log
- `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run` — **only** if you tick "Start with Windows", and only the per-user hive (no admin needed)

It makes no network connections, sends no telemetry, and has no auto-update mechanism.

## License

MIT — see [LICENSE](LICENSE). Free to use, modify, and distribute.
