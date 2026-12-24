# Steam Achievement Manager · Modern rebuild

[![build](https://github.com/wj5666619/steam-achievement-manager-modern/actions/workflows/build.yml/badge.svg)](https://github.com/wj5666619/steam-achievement-manager-modern/actions/workflows/build.yml)
[![release](https://img.shields.io/github/v/release/wj5666619/steam-achievement-manager-modern?label=release&color=4fa3ff)](https://github.com/wj5666619/steam-achievement-manager-modern/releases/latest)
[![license](https://img.shields.io/github/license/wj5666619/steam-achievement-manager-modern?color=f0b455)](LICENSE.txt)

[简体中文](README.md) · **English** · [Changelog](CHANGELOG.md) · [Website](https://wj5666619.github.io/steam-achievement-manager-modern/en.html)

A modern rebuild of [gibbed/SteamAchievementManager](https://github.com/gibbed/SteamAchievementManager): the same
achievement/stat read-write logic, moved to .NET 10, with a dark Steam-like UI and one-click unlock taken all the way
to the **whole library**.

> ⚠️ This tool changes **your own** local Steam achievement data. Steam does not support this; account risk is yours
> to judge. Do not use it on accounts you do not own.

## Download

| Package | Size | Needs |
|---|---|---|
| `SAM-Modern-<ver>-win-x86.zip` | ~25.6 MB | nothing else — self-contained single exe (x86, required for 32-bit `steamclient.dll`) |
| `SAM-Modern-<ver>-win-x86-fd.zip` | ~0.8 MB | [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) |
| `SAM-Modern-<ver>-source.zip` | ~1.2 MB | build it yourself |

Grab them from [Releases](https://github.com/wj5666619/steam-achievement-manager-modern/releases/latest).
Verify with `SHA256SUMS.txt`:

```cmd
certutil -hashfile SAM-Modern-<ver>-win-x86.zip SHA256
```

The exe is **not code-signed**, so SmartScreen shows "Unknown publisher" on first run → *More info → Run anyway*.

## What it does

- **Whole library in one click.** Enumerates every AppID that exists on this machine (librarycache + localconfig +
  manifests + achievement schemas + registry), asks Steam `IsSubscribedApp` for each one, and drops DLC / soundtracks /
  tools / videos by app type — what's left is your actual library (a few thousand titles on a typical account, scanned in ~300 ms).
  The list shows every owned game (pending → completed → no achievements) and only the actionable ones are dispatched.
  Protected achievements and games without stats are skipped with a reason — the run never stops on one bad title.
- **Crash-safe batches.** Progress is journalled in `batch-state.json`: stop or lose power, next run continues. Games
  confirmed to have no achievement data are skipped for 30 days; "retry failed" only re-runs failures.
- **Snapshot & undo.** Before writing, each game gets a state snapshot (last 5 kept). Undo the whole run from the batch
  window, or `SAM.exe restore <appId>` from a terminal.
- **Idle playtime, tray-resident.** Pick games, set minutes each; the app keeps them "running" so Steam counts the hours. Minimising or closing only tucks the window into the tray and idling keeps going, with a per-day scoreboard and a daily target.
- **Library-wide achievement search.** One box answers "what is still missing, on which game" — search by game or achievement name, sort by global rarity.
- **Safe preview and whitelists.** `--dry-run` lists what would be written without touching any data, `--apps` / `--from-file` restrict a run to a whitelist, `--quick` only touches games that have local achievement data.
- **Reports.** txt / csv / json written side by side, plus machine-readable JSON for scripts.
- **In-app updater.** Ten manifest sources (GitHub, jsDelivr, Pages, gh-proxy mirrors) race in parallel and the highest
  version wins, so a stale CDN cannot fool it. Chunked multi-source download, resume, slow-source failover, SHA-256 +
  length verification, and rollback to the previous exe if the new one will not start.
- **Five UI languages**: 简体中文, English, Français, Русский, Español.
- **One exe, four roles**: launcher / picker / manager / batch, dispatched by the first argument.

## Screenshots

Launcher — Steam status, pick a game, unlock the whole library, language switch:

![Launcher](docs/preview/launcher.png)

Game picker — covers read from the local `librarycache`, no network wait:

![Picker](docs/preview/picker.png)

Batch run — whole library, skipped items carry a reason:

![Batch](docs/preview/batch-run.png)

## Command line

```text
SAM.exe                                  launcher (default)
SAM.exe picker                           game picker
SAM.exe game <appId>                     manager for one game
SAM.exe game <appId> --auto-unlock --report out.json
SAM.exe restore <appId> [--from backup.json]
SAM.exe batch                            batch window
SAM.exe batch --dry-run                  list only
SAM.exe batch --headless --yes           no window, progress on stdout, exit code 0/1/2
SAM.exe batch --headless --yes --only-failed --report out.csv
SAM.exe batch --headless --yes --quick   only games with local achievement data
SAM.exe update                           check + download + install update
```

Advanced: `SAM_BATCH_WORKERS=<n>` overrides the auto worker count (memory/CPU based, 2–12).

## Build

```powershell
dotnet build SAM.sln -c Release
dotnet test  SAM.Tests/SAM.Tests.csproj -c Release
dotnet publish SAM/SAM.csproj -c Release -r win-x86 --self-contained true -p:PublishSingleFile=true
```

Requires Windows 10/11 x64 and the .NET 10 SDK (pinned by `global.json`). See [CONTRIBUTING.md](CONTRIBUTING.md).

## Notes & limits

- x86 only: the Steam client API is 32-bit.
- Do not place `SAM.exe` inside the Steam installation folder (the app refuses to run there).
- Achievements you unlock show up in the Steam client, but global/rare stats may take a while to refresh.
- Personal library data is never published: every screenshot in this repo is a **concept mock**, not a real library.

## License

Same as upstream: see [LICENSE.txt](LICENSE.txt). Upstream credit: Gibbed's Steam Achievement Manager.
