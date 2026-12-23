# SELF.md — Zapor Living Project Memory

## Origin

**Zapor** started as Spandan's open-source, allowlist-first (**default-deny**) study lockdown system — built to feel like a minimal, zero-bloat dark-slate desktop tool inspired by the Kazhdyy aesthetic, with aggressive anti-bypass friction and humorous personal accountability copy.

## Current Phase

**v1.0 — Windows Base Scaffold + Live Web Site (`zapor.pages.dev`)**

- Solution scaffold (`Zapor.Core`, `Zapor.Watcher`, `Zapor.Network`, `Zapor.App`) is in place as clean `.NET 8` architecture & stubs.
- Static website (`web-blocked/`) is upgraded with the custom purple **Z** logo, full landing page, interactive Test Block preview, upgraded `/blocked` screen, and strict CSP headers.
- No `.exe` builds or native Windows enforcement hooks have been implemented yet.

## Commit History

- `681af4e` — `chore: initialize Zapor v1.0 Windows base scaffold and Cloudflare Pages site`
- *(Pending)* — Purple accent switch across web/WPF/C#, custom purple Z logo & favicon integration, upgraded `web-blocked/` landing page & `/blocked` screen, 7 synchronized rotating roast messages, Russian text removal, and Kazhdyy-style docs (`README.md`, `AGENTS.md`, `SELF.md`).

## Key Design Decisions

1. **Purple Accent Palette:** Switched from initial `#3B82F6` blue to `#8B5CF6` primary purple (`#A78BFA` hover/glow, `rgba(139, 92, 246, 0.14)` subtle tint) on `#111318` / `#14171D` / `#1C2029` / `#262B36` dark slate to match the custom purple **Z** logo.
2. **No Russian Text:** Removed `Запор` / `(Запор)` across titles, UI copy, constants, and docs — brand is strictly **`ZAPOR`**.
3. **Dual-Timer Rules:**
   - **Current Focus Time** keeps running across distractions (`CustomTimer` counts down; `StrictStopwatch` counts up).
   - **Deep Focus Time** resets straight to `00:00` whenever a blocked domain or app triggers.
4. **Spandan Roast Copy:** Canonical `BLOCKED!` headline, `"Spandan thinks it's bad to be distracted"` sub-message, and 7 rotating roasts kept in sync across `RoastMessages.cs`, `web-blocked/assets/blocked.js`, and `blocked-offline.html`.
5. **Security & Zero Bloat:**
   - `web-blocked/` uses zero build tooling, zero inline scripts/styles, `textContent` only, and strict CSP in `web-blocked/_headers`.
   - `wrangler.toml` stays at the repository root so it is never publicly served.
   - Fonts use CSP-safe, offline-ready local/system stacks (`Space Grotesk` / `Plus Jakarta Sans` + `JetBrains Mono` / `Cascadia Code`).

## Open Tasks (Next Up)

- [ ] **`Zapor.Watcher` real hooks:** Implement active window/process monitoring, IPC named-pipe notifications (`Zapor.Watcher.Ipc.v1`), and Windows Service auto-restart recovery.
- [ ] **`Zapor.Network` loopback redirect:** Implement hosts-file guard and local `127.0.0.1:47891` HTTP redirector to `https://zapor.pages.dev/blocked?site=<domain>&deep_reset=1` with `blocked-offline.html` fallback.
- [ ] **WPF desktop polish:** Drop the processed Zapor logo image into `MainWindow.xaml` (`LogoPlaceholderSlot`) and wire live `DualTimerEngine` bindings.
- [ ] **Firebase Firestore sync:** Connect `IFirebaseSyncService` for cross-platform allowlist, lock state, and Deep Focus streak sync (Windows ↔ Android).
- [ ] **GitHub Releases auto-updater:** Wire `IAutoUpdateService` once the first signed `.exe` release is ready.
- [ ] **Android companion app:** Build mobile lockdown client synced with the Windows schema.
