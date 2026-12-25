# SELF.md — Zapor Living Project Memory

## Origin

**Zapor** started as Spandan's open-source, allowlist-first (**default-deny**) study lockdown system — built to feel like a minimal, zero-bloat dark-slate desktop tool inspired by the Kazhdyy aesthetic, with aggressive anti-bypass friction and humorous personal accountability copy.

## Current Phase

**Windows v1.1.0 (`v1.1.0-win`) + Android v0.3.0 (`v0.3.0`) + Live Web Site (`zapor.pages.dev`)**

- **Windows Enforcement & UI (`src/`):** Standalone single-file `Zapor-v1.1.0-win-x64.exe` with publisher metadata (`Spandan Biswaz`, `v1.1.0`):
  - **Default-Deny Browser Policy (`BrowserPolicyGuard`):** Sets `URLBlocklist = ["*"]` and `URLAllowlist = [user domains, zapor.pages.dev, 127.0.0.1:47891]` for **Google Chrome**, **Microsoft Edge**, and **Brave** (`HKLM` when elevated, `HKCU` fallback). Backs up existing policies to `%AppData%\Zapor\policy-backup.json` and restores/removes atomically on session end, `ProcessExit`, `OnExit`, `DispatcherUnhandledException`, and startup crash recovery.
  - **Redesigned WPF Dashboard & Real Branding:** Bundles real `Assets/zapor-logo.png` and multi-size `Assets/zapor.ico` (`16`–`256px`), taskbar/Alt+Tab window icons, header `IDLE`/`LOCKED`/`BLOCKED` + `ADMIN`/`STANDARD` shield pills, Strict Browser Policy status strip, red-flashing Deep Focus card on slip-up, segmented mode toggle + preset duration chips (`25m`–`120m`), **real extracted Windows app icons** via `System.Drawing.Icon.ExtractAssociatedIcon` + `+ Browse (.exe)` picker, rounded domain pill chips with inline `×`, and a modern sliding **Enforce Fullscreen on Locked Window** toggle switch.
  - **`Zapor.Watcher`:** Real Win32 polling (`GetForegroundWindow`, `GetWindowThreadProcessId`, `IsIconic`, `GetWindowRect`, `MonitorFromWindow`, `GetMonitorInfo`, `EnumChildWindows`, `QueryFullProcessImageName`), 36 auto-allowed Windows/Microsoft OS shell & service processes, explicit bypass blocking (`cmd`, `powershell`, `pwsh`, `wt`, `taskmgr`, `regedit`, `mmc`, `control`, `SystemSettings`, `msedge`), and minimize/fullscreen-exit detection (~800ms debounce).
  - **`Zapor.Network`:** Loopback `127.0.0.1:47891` HTTP redirector with embedded offline fallback (`blocked-offline.html`), elevated atomic `hosts` file guard, and `BrowserPolicyGuard` (now targeting `net8.0-windows` for native `Microsoft.Win32.Registry`).
- **Android (`android/`):** v0.3.0 released on GitHub Releases (`v0.3.0`).
- **Static Website (`web-blocked/`):** Live on `zapor.pages.dev` with strict CSP headers (untouched by Windows work).

## Commit History

- `681af4e` — `chore: initialize Zapor v1.0 Windows base scaffold and Cloudflare Pages site`
- `4f6d0fb` — `feat(android): release v0.3 with app icons, default apps, return chooser, streaks, and achievements`
- `63cfaa6` — `docs: enliven README and add MIT license`
- `905d852` / `v1.0.0-win` — `feat(windows): implement watcher, loopback redirector, minimize/fullscreen guard, docs, and v1.0.0 exe`
- `v1.1.0-win` — `feat(windows): default-deny browser policy, real logo/icons, UI overhaul, and v1.1.0 exe`

## Key Design Decisions

1. **Purple Accent Palette:** `#8B5CF6` primary purple (`#A78BFA` hover/glow, `rgba(139, 92, 246, 0.14)` subtle tint) on `#111318` / `#14171D` / `#1C2029` / `#262B36` dark slate across Web, Windows WPF, Offline Fallback, and Android.
2. **Zero Russian Text:** Brand is strictly **`ZAPOR`** everywhere.
3. **True Default-Deny Web Blocking:** Even when a user allowlists `msedge`, `chrome`, or `brave`, `BrowserPolicyGuard` applies `URLBlocklist = ["*"]` with only the user's allowlisted study domains + `zapor.pages.dev` + `127.0.0.1:47891` permitted.
4. **Dual-Timer Rules:** Current Focus keeps running across distractions; Deep Focus flashes red and resets immediately to `00:00` on every block trigger.
5. **Spandan Roast Copy:** Canonical `BLOCKED!` headline, `"Spandan thinks it's bad to be distracted"` sub-message, and 7 rotating roasts kept in sync across `RoastMessages.cs`, `web-blocked/assets/blocked.js`, and `blocked-offline.html`.
6. **Crash-Safe System Restoration:** Both `policy-backup.json` and `hosts.backup` are never overwritten while un-restored and are restored automatically on unlock, exit, crash handler, and next startup.

## Open Tasks (Next Up)

- [ ] **Cross-Platform Sync:** Connect `IFirebaseSyncService` for live Firestore sync of allowlist, lock state, and Deep Focus streaks (Windows ↔ Android).
- [ ] **GitHub Releases Auto-Updater:** Wire `IAutoUpdateService` against `v*-win` releases.
- [ ] **Code Signing / Installer (Optional):** Evaluate code-signing certificates to remove SmartScreen warnings on unsigned open-source builds.
