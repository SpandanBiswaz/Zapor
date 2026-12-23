<div align="center">

<img src="web-blocked/assets/zapor-banner.svg" alt="ZAPOR Banner" width="100%" />

<br />

<img src="web-blocked/assets/zapor-logo.png" alt="ZAPOR logo" width="96" />

[![Live Site](https://img.shields.io/badge/Live-zapor.pages.dev-8B5CF6?style=for-the-badge&logo=cloudflarepages&logoColor=white)](https://zapor.pages.dev)
[![Status](https://img.shields.io/badge/Status-v1.0_in_development-1C2029?style=for-the-badge&labelColor=14171D&color=A78BFA)](https://github.com/SpandanBiswaz/Zapor)
[![Platform](https://img.shields.io/badge/Platform-Windows_%E2%86%92_Android-1C2029?style=for-the-badge&labelColor=14171D&color=8B5CF6)](#roadmap)
[![Open Source](https://img.shields.io/badge/Open_Source-Yes-1C2029?style=for-the-badge&labelColor=14171D&color=262B36)](https://github.com/SpandanBiswaz/Zapor)

[**Live Website**](https://zapor.pages.dev) · [**Preview `/blocked` Screen**](https://zapor.pages.dev/blocked?site=youtube.com&deep_reset=1) · [**Report an Issue**](https://github.com/SpandanBiswaz/Zapor/issues)

</div>

---

> **Current Status:** Base scaffold (`v1.0`) and live web frontend (`zapor.pages.dev`) are active. No `.exe`, installer, or release binaries have been built yet.

## Why Zapor?

Most blockers use a **blocklist**—meaning you have to guess every distracting app or website. Zapor flips the model to **default-deny**: while a lockdown session is active, **everything is blocked by default** except what is explicitly on your Allowlist.

* **Zero Bloat** — No feeds, no gamified clutter, no noisy dashboards.
* **High Friction** — Built to be hard to bypass mid-session.
* **Cross-Platform Vision** — Windows first (`.NET 8`), then Android (`Kotlin + Jetpack Compose`) synced over Firebase.

---

## Core Features

| Feature | How It Works |
| :--- | :--- |
| **Default-Deny Allowlist** | Only explicitly approved apps and domains (e.g., Kazhdyy, PDF reader, VS Code, `ncert.nic.in`, `github.com`, `khanacademy.org`) stay reachable while locked. |
| **Dual-Timer System** | **Current Focus Time** tracks your total session (Custom Timer countdown or Strict Stopwatch count-up) and does *not* reset on slip-ups. **Deep Focus Time** tracks unbroken discipline and resets to `00:00` on every block. |
| **Fullscreen Anti-Bypass** | Read-only config while locked, no easy quit button, Custom Timer locked until `00:00`, and high-friction exit confirmation (`StrictStopDialog`) for Strict Stopwatch sessions. |
| **Real Browser Redirect** | Loopback (`127.0.0.1`) interception redirects blocked domains straight to `https://zapor.pages.dev/blocked?site=<domain>&deep_reset=1`, backed by a self-contained offline fallback page. |
| **GitHub Releases Auto-Update** | Lightweight background update contract so anti-bypass patches can roll out without manual reinstalls. |
| **Cross-Platform Firebase Sync** | Shared Firestore document schema to sync allowlists, active lock state, and Deep Focus streaks between Windows and Android. |

```mermaid
flowchart TD
    S[Start Lockdown] --> C[Current Focus Time: keeps counting]
    S --> D[Deep Focus Time: counts unbroken streak]
    X[Blocked app or site triggered] --> D0[Deep Focus resets to 00:00]
    X --> C1[Current Focus does NOT reset]
```

## Brand & Design System

| Token | Value | Usage |
| :--- | :--- | :--- |
| Background | `#111318` | App & site canvas |
| Surface | `#14171D` | Cards & panels |
| Elevated Surface | `#1C2029` | Nested UI & badges |
| Border | `#262B36` | Subtle hairlines |
| Primary Accent | `#8B5CF6` | Buttons, active states, bolt glow |
| Accent Hover | `#A78BFA` | Hover states & highlights |
| Accent Tint | `rgba(139, 92, 246, 0.14)` | Subtle pill & badge backgrounds |
| UI Typography | `Space Grotesk` | Headings, body text, buttons |
| Mono Typography | `JetBrains Mono` | Timers, badges, URLs |

## Architecture

```text
Zapor/
├── src/
│   ├── Zapor.Core/          # .NET 8 — Dual-timer engine, state machine, roast copy, sync & update stubs
│   ├── Zapor.Watcher/       # .NET 8 Windows Service — Process/window monitoring & anti-bypass watchdog
│   ├── Zapor.Network/       # .NET 8 — Loopback (127.0.0.1:47891) redirector & offline fallback page
│   └── Zapor.App/           # .NET 8 WPF — Dark-slate purple desktop shell & BLOCKED! overlay
├── web-blocked/             # Zero-dependency static site deployed to zapor.pages.dev
│   ├── assets/              # styles.css, landing.js, blocked.js, logo, banner & favicons
│   ├── blocked/             # /blocked?site=<domain>&deep_reset=1 route
│   ├── _headers             # Strict CSP, X-Frame-Options, nosniff
│   └── index.html           # Main landing page + interactive /blocked demo
├── AGENTS.md                # AI agent conventions, design tokens & security rules
├── SELF.md                  # Living project memory, decisions & task status
├── Zapor.sln
└── wrangler.toml            # Cloudflare Pages config (kept at root so it is never served publicly)
```

```mermaid
flowchart LR
    A[User opens blocked app / site] --> B{In Allowlist?}
    B -- Yes --> C[Allowed normally]
    B -- No --> D[Zapor.Watcher / Zapor.Network]
    D --> E[302 Redirect to zapor.pages.dev/blocked]
    D --> F[Reset Deep Focus Timer to 00:00]
    E -. Offline .-> G[127.0.0.1 offline fallback]
```

## Cloudflare Pages Deployment

`zapor.pages.dev` auto-deploys from `main` with build output directory set to `web-blocked`.

To deploy manually from the repository root:

```bash
npx wrangler pages deploy web-blocked --project-name=zapor
```

## Roadmap

* [x] **v1.0 Base & Website** — Solution scaffold, purple dark-slate theme, live `zapor.pages.dev` landing page & `/blocked` screen
* [ ] **Windows Enforcement** — Native `Zapor.Watcher` window/process hooks, IPC pipe, `Zapor.Network` hosts-file guard & loopback redirect server
* [ ] **Sync & Auto-Update** — Wire live Firestore sync and signed GitHub Releases updater
* [ ] **Windows Release** — First `.exe` build and installer once enforcement is complete
* [ ] **Android Companion** — Cross-platform mobile lockdown (`Kotlin + Jetpack Compose`) synced with Windows

---

<div align="center">
<sub>Built by <a href="https://github.com/SpandanBiswaz">SpandanBiswaz</a> · Open-source study lockdown</sub>
</div>
