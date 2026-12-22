# Windows Server Agent

A read-only Windows Server monitoring agent, built in small stages.
Stage one is **PatchMonitor**: it watches the Windows System log for
patch install results and appends them to a daily JSON Lines file.

Lab-safe example built around Perry Buckner's Windows Server operations
experience. No employer code or data. Sample/demo data is invented and
labeled as such.

## What PatchMonitor does

- Subscribes to the System log for two Event IDs from the Windows
  Update client: **19** (update installed) and **20** (install failed)
- Extracts the KB number, result, time (UTC), and record ID
- Appends one JSON object per line to `data/events-YYYY-MM-DD.jsonl`

Example output line:

```json
{"schemaVersion":1,"serverId":"SRV01","timestampUtc":"2026-12-22T16:30:00Z","category":"patch","eventId":19,"provider":"Microsoft-Windows-WindowsUpdateClient","channel":"System","kb":"KB5034441","result":"installed","recordId":88412,"message":"Installation Successful: ..."}
```

## What it deliberately does not do

- Open any network port or listen for connections
- Execute commands, scripts, or plugins
- Install, remove, or approve patches
- Store or ask for credentials
- Send data anywhere

Monitoring only. See [SECURITY.md](SECURITY.md) for the threat model.

## Try it without a server

You need the .NET 8 SDK to build, or run a published build.

```powershell
cd src\PatchMonitor
dotnet run -- --demo        # writes invented sample events, then exits
dotnet run -- --self-test   # checks the parser/writer, prints PASS/FAIL
dotnet run                  # real mode: watch the System log (Windows only)
```

Real mode runs in the console for now and stops with Ctrl+C. Wrapping
it as a Windows Service is a later stage; the core code does not change.

## Code tour

| File | What it does |
|---|---|
| `src/PatchMonitor/Program.cs` | Entry point. Chooses demo, self-test, or real watcher mode. |
| `src/PatchMonitor/EventLogPatchWatcher.cs` | Subscribes to Event IDs 19/20 from the Windows Update client. Windows only. |
| `src/PatchMonitor/PatchEventParser.cs` | Turns a raw event into a clean record. Treats the message as untrusted input: length cap, control-character stripping, timed KB search. |
| `src/PatchMonitor/PatchEvent.cs` | The record shape written to JSON. |
| `src/PatchMonitor/JsonLineWriter.cs` | Appends one JSON line per event to the daily file. File name comes from the date only; rotates at 10 MB. |
| `src/PatchMonitor/EventRateLimiter.cs` | Flood guard: max 100 events/minute written. |

## Roadmap

- v0.1 — PatchMonitor (this): patch events to JSON Lines
- Next — bookmark so restarts resume without duplicates or gaps;
  Windows Service wrapper; inventory snapshot (CPU, RAM, disks,
  installed patches with dates)
- Then — metrics sampling (CPU/RAM/disk), software and login events
- Then — web dashboard with history charts and event markers
- Later — central listener for multiple servers
