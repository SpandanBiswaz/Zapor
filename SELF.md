# SELF.md — Zapor Living Project Memory

## Origin

**Zapor** started as Spandan's open-source, allowlist-first (**default-deny**) study lockdown system — built to feel like a minimal, zero-bloat dark-slate desktop tool inspired by the Kazhdyy aesthetic, with aggressive anti-bypass friction and humorous personal accountability copy.

## Current Phase

**Windows v1.0.0 (`v1.0.0-win`) + Android v0.3.0 (`v0.3.0`) + Live Web Site (`zapor.pages.dev`)**

- **Windows Enforcement (`src/`)** is live and published as a standalone single-file executable (`Zapor-v1.0.0-win-x64.exe`):
  - `Zapor.Watcher`: Real Win32 polling (`GetForegroundWindow`, `GetWindowThreadProcessId`, `IsIconic`, `GetWindowRect`, `MonitorFromWindow`, `GetMonitorInfo`, `EnumChildWindows`, `Process.GetProcessById`, `QueryFullProcessImageName`).
  - **OS / Microsoft Auto-Allow (`WindowsSystemAllowlist`):** Automatically allows Zapor itself, windowless background services, 36 core Windows/Microsoft OS shell & service processes, and non-bypass `System32`/`SysWOW64` binaries. Keeps `Taskmgr`, `regedit`, `SystemSettings` (unwrapped from `ApplicationFrameHost`), terminals (`cmd`, `powershell`, `pwsh`, `wt`), `mmc`, `control`, and non-allowlisted browsers (`msedge`, Chrome, Firefox, etc.) blocked unless explicitly added to the Allowlist.
  - **Minimize & Fullscreen Detection:** Tracks the active locked study window handle (`HWND`), immediately triggers `BLOCKED!` on minimize (`IsIconic`), and optionally detects exiting fullscreen/maximized bounds when **Enforce Fullscreen on Locked Window** is enabled (~800ms anti-loop debounce).
  - **IPC (`ZaporLockPipe`):** Named-pipe server in `Zapor.App` receives block notifications from `Zapor.Watcher` (both in-process and standalone Windows Service modes) and `Zapor.Network`, pops the fullscreen Alt+Tab-resistant `BLOCKED!` overlay, and resets **Deep Focus Time** to `00:00` via `DualTimerEngine.OnBlocked()`.
  - **`Zapor.Network`:** `TcpListener`-based loopback redirector on `127.0.0.1:47891` serving HTTP 302 redirects to `https://zapor.pages.dev/blocked?site=<domain>&deep_reset=1` with embedded offline fallback (`blocked-offline.html`), 2s per-domain cooldown, and atomic elevated `hosts` file guard with guaranteed backup/restore + crash recovery.
  - **`Zapor.App`:** Atomic JSON config & records persistence at `%AppData%\Zapor\config.json`, read-only Allowlist/Settings while locked, close prevention (`CustomTimer` locked until `00:00`, `StrictStopwatch` requires `StrictStopDialog`), and **Return to Allowed App** / **Back to Zapor** overlay buttons.
- **Android (`android/`):** v0.3.0 released on GitHub Releases (`v0.3.0`).
- **Static Website (`web-blocked/`):** Live on `zapor.pages.dev` with strict CSP headers (untouched by Windows v1.0.0 work).

## Commit History

- `681af4e` — `chore: initialize Zapor v1.0 Windows base scaffold and Cloudflare Pages site`
- `4f6d0fb` — `feat(android): release v0.3 with app icons, default apps, return chooser, streaks, and achievements`
- `63cfaa6` — `docs: enliven README and add MIT license`
- `v1.0.0-win` — `feat(windows): implement watcher, loopback redirector, minimize/fullscreen guard, docs, and v1.0.0 exe`

## Key Design Decisions

1. **Purple Accent Palette:** `#8B5CF6` primary purple (`#A78BFA` hover/glow, `rgba(139, 92, 246, 0.14)` subtle tint) on `#111318` / `#14171D` / `#1C2029` / `#262B36` dark slate across Web, Windows WPF, Offline Fallback, and Android.
2. **Zero Russian Text:** Brand is strictly **`ZAPOR`** everywhere.
3. **Dual-Timer Rules:**
   - **Current Focus Time** keeps running across distractions (`CustomTimer` counts down; `StrictStopwatch` counts up).
   - **Deep Focus Time** resets straight to `00:00` whenever a blocked app, minimized/un-fullscreened window, or blocked domain triggers.
4. **Spandan Roast Copy:** Canonical `BLOCKED!` headline, `"Spandan thinks it's bad to be distracted"` sub-message, and 7 rotating roasts kept in sync across `RoastMessages.cs`, `web-blocked/assets/blocked.js`, and `blocked-offline.html`.
5. **Single-File Windows Architecture:** `Zapor.App` references `Zapor.Core`, `Zapor.Network` (with embedded `blocked-offline.html`), and `Zapor.Watcher` so the standalone `Zapor-v1.0.0-win-x64.exe` delivers full enforcement out of the box without requiring separate files or a Windows Service install.
6. **Non-Destructive Hosts Guard Safety:** Only writes `hosts` when elevated as Administrator, snapshots to `%AppData%\Zapor\hosts.backup` without overwriting un-restored backups, writes atomically, and restores on session end, `ProcessExit`, `OnExit`, `DispatcherUnhandledException`, and next startup.

## Open Tasks (Next Up)

- [ ] **Cross-Platform Sync:** Connect `IFirebaseSyncService` for live Firestore sync of allowlist, lock state, and Deep Focus streaks (Windows ↔ Android).
- [ ] **GitHub Releases Auto-Updater:** Wire `IAutoUpdateService` against `v*-win` releases.
- [ ] **Code Signing / Installer (Optional):** Evaluate signing `Zapor-v1.0.0-win-x64.exe` and optional `ZaporWatcherService` installer script.
