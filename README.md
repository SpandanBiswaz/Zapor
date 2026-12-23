# ZAPOR

Default-deny study lockdown for **Windows & Android** — open-source, allowlist-first, and built for zero bloat and high-friction focus discipline.

> **Status:** `v1.0` in development — base scaffold and live web frontend (`zapor.pages.dev`). No `.exe`, installer, or release binaries have been built yet.

## Brand & Theme

- **Brand Name:** `ZAPOR`
- **Palette (Kazhdyy Dark-Slate, Purple Accent):**
  - Background: `#111318`
  - Surface: `#14171D`
  - Elevated Surface: `#1C2029`
  - Subtle Border: `#262B36`
  - Primary Accent: `#8B5CF6`
  - Accent Hover / Glow: `#A78BFA`
  - Subtle Accent Tint: `rgba(139, 92, 246, 0.14)`
- **Typography:** Space Grotesk / Plus Jakarta Sans UI stacks + JetBrains Mono / Cascadia Code for timers and status badges (CSP-safe, offline-ready).
- **Logo:** Custom purple **Z** mark located at [`web-blocked/assets/zapor-logo.png`](web-blocked/assets/zapor-logo.png) with matching favicons in [`web-blocked/assets/favicon.png`](web-blocked/assets/favicon.png) and [`web-blocked/favicon.ico`](web-blocked/favicon.ico).

## Architecture

```text
Zapor/
├── src/
│   ├── Zapor.Core/        # .NET 8 — Dual-timer engine, session state machine, RoastMessages, Firebase sync & auto-update stubs
│   ├── Zapor.Watcher/     # .NET 8 Windows Service — Background watchdog & process/app blocker contracts
│   ├── Zapor.Network/     # .NET 8 — Loopback (127.0.0.1) redirect server stub, hosts-file guard contract & offline fallback HTML
│   └── Zapor.App/         # .NET 8 WPF — Dark-slate desktop shell, fullscreen BLOCKED! overlay & StrictStopDialog
├── web-blocked/           # Zero-dependency static site for zapor.pages.dev & /blocked
│   ├── assets/            # styles.css, landing.js, blocked.js, zapor-logo.png, favicon.png
│   ├── blocked/           # /blocked?site=<domain>&deep_reset=1 page
│   ├── _headers           # Strict CSP & security headers
│   ├── favicon.ico
│   └── index.html         # Main Zapor landing page with interactive block preview
├── AGENTS.md              # Instructions and rules for AI coding agents
├── SELF.md                # Living project memory, decisions & roadmap
├── Zapor.sln
└── wrangler.toml          # Cloudflare Pages config (kept at repo root, never served publicly)
```

## Core Features

- **Default-Deny Allowlist:** Only explicitly approved apps and domains stay reachable while locked; everything else is blocked by default.
- **Dual-Timer System:**
  - **Current Focus Time:** Counts down in `CustomTimer` mode or up in `StrictStopwatch` mode. Does **not** reset on slip-ups.
  - **Deep Focus Time:** Tracks continuous unbroken focus. Resets to `00:00` immediately whenever a block screen or blocked domain is triggered.
- **Fullscreen Anti-Bypass Lockdown:** Read-only config during active sessions, no easy quit button, `CustomTimer` locked until `00:00`, and high-friction exit confirmation via `StrictStopDialog`.
- **Real Browser Redirect:** Loopback (`127.0.0.1`) interception redirects blocked domains to `https://zapor.pages.dev/blocked?site=<domain>&deep_reset=1`, with a self-contained offline fallback page at [`src/Zapor.Network/Fallback/blocked-offline.html`](src/Zapor.Network/Fallback/blocked-offline.html).
- **Auto-Update via GitHub Releases:** Lightweight update service contract backed by GitHub Releases.
- **Cross-Platform Firebase Sync:** Shared Firestore document schema designed to sync allowlists, lock state, and Deep Focus streaks between Windows and Android.

## Cloudflare Pages Deployment

From the repository root (keep `wrangler.toml` at the root so it is never served publicly):

```bash
npx wrangler pages deploy web-blocked --project-name=zapor
```

## Roadmap

1. **v1.0 Base & Website** — Solution scaffold, dark-slate purple theme, live `zapor.pages.dev` landing page & `/blocked` screen *(in progress)*
2. **Windows Enforcement** — Native `Zapor.Watcher` window/process hooks, IPC pipe, `Zapor.Network` hosts-file guard & loopback redirect server
3. **Sync & Auto-Update** — Wire live Firestore sync and signed GitHub Releases updater
4. **Windows Release** — First `.exe` build and installer once enforcement is complete
5. **Android Companion** — Cross-platform mobile lockdown synced with Windows
