# Zapor (Запор) — Base Scaffold v1.0

An open-source, allowlist-first (**default deny**) distractor blocker designed for zero bloat and high-friction lockdown.

> **Status:** Base scaffold only. No `.exe`, installer, or release binaries have been built yet.

## Architecture

- **`src/Zapor.Core`** (`.NET 8`): Dual-timer engine, session state machine, allowlist model, Firestore sync schema/stub, and GitHub Releases auto-updater skeleton.
- **`src/Zapor.Watcher`** (`.NET 8 Windows`): Background Windows Service skeleton (designed with auto-restart recovery) for monitoring active windows/processes and enforcing app blocks.
- **`src/Zapor.Network`** (`.NET 8`): Loopback (`127.0.0.1`) domain interceptor, hosts-file guard contract, 302 redirect server stub to `https://zapor.pages.dev/blocked?site=<domain>&deep_reset=1`, and offline fallback HTML.
- **`src/Zapor.App`** (`.NET 8 WPF`): Zero-bloat desktop shell matching the Kazhdyy dark-slate aesthetic (`#111318`, `#14171D`, `#1C2029`, `#3B82F6`) plus the fullscreen `BLOCKED!` overlay window and high-friction stop dialog.
- **`web-blocked/`**: Zero-dependency static site for `zapor.pages.dev` and `/blocked`, configured for Cloudflare Pages via `wrangler.toml`.

## Cloudflare Pages Deployment

From the repository root:

```powershell
npx wrangler pages deploy web-blocked --project-name=zapor
```

## Logo Placeholder

No logo asset has been generated yet. See [assets/logo-placeholder.txt](assets/logo-placeholder.txt) for exact drop-in slots across the WPF app, offline fallback page, and `zapor.pages.dev`.

## Design Notes

- **Dual Timers**
  - **Current Focus Time:** Counts down in `CustomTimer` mode or up in `StrictStopwatch` mode. Does **not** reset on slip-ups.
  - **Deep Focus Time:** Tracks continuous unbroken focus. Resets to `00:00` immediately whenever a block screen or blocked domain is triggered.
- **Anti-Bypass Friction**
  - No quit button during active lockdown.
  - Allowlist and mode settings are strictly read-only while locked.
  - `CustomTimer` cannot be exited before `00:00`.
  - `StrictStopwatch` requires high-friction confirmation via `StrictStopDialog`.
