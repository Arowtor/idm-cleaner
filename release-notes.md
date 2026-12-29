## IDM Cleaner v1.0.0

Two downloads — pick one:

| Version | File | Size | Requirement |
|---|---|---|---|
| **Light** | `IdmCleaner-light.exe` | ~0.4 MB | Requires [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) (Windows ships only .NET Framework 4.8 by default — that is different). If you already have the .NET 8 runtime (e.g. you installed the SDK), this is all you need. |
| **Full** | `IdmCleaner-v1.0.0-full.zip` | ~61 MB (146 MB extracted) | Nothing to install. Self-contained: extract the zip and run `IdmCleaner.exe`. |

Both are the same app, Windows 10/11 x64. UI defaults to English; Persian (فارسی) is selectable in-app (Language dropdown, restart to apply).

### What it does
- Reconciles IDM's download list with files on disk (folders are read from IDM itself: main + category folders, any drive)
- Classifies entries: Found / Elsewhere (fixable) / Suspicious / NotFound, using IDM's stored final paths
- Safely delete stale records, repair stored paths, manually confirm suspicious entries — always with `.reg` backups
- **Full single-file backup (.idmbak) & restore**: full registry export, IDM data files, a sorted manifest (file name + path + download link + referer + size + date) and passwords — optional backup passphrase (AES-GCM). A separate links+passwords file (.idmlinks) is also produced, plus a local DPAPI password vault
- **Send links to IDM** from the app (paste/drop/import, queue-only or immediate; COM with CLI fallback)
- **Real in-IDM categories & queue priority**: assign entries to IDM categories (incl. creating custom ones) and move entries to the front of / remove from IDM's queue — via IDM's own registry structures, always with backups
- Organize IDM's `DwnlData` temp folder (orphan / completed-leftover / incomplete)
- Auto-group downloads by source host into IDM categories during smart auto-run (JDownloader-style packages) — opt-in, off by default
- Restore remaps backup paths onto your **current** IDM folders by default (main, categories, temp, and every entry's stored path), so a backup taken on another machine/layout lands correctly; uncheck to restore backup paths verbatim
- Smart auto-run with options; built-in guide (F1) and tooltips in English and Persian

### Disclaimer
Provided **"AS IS", without warranty of any kind — use at your own risk.** The authors accept no liability for any damage or data loss arising from its use (see the full disclaimer in the README). Always back up your IDM registry key before bulk operations. Not affiliated with Tonec Inc. (Internet Download Manager).
