<div align="center">

<img src="web-blocked/assets/zapor-banner.svg" alt="ZAPOR Banner" width="100%" />

<br />

<img src="web-blocked/assets/zapor-logo.png" alt="ZAPOR logo" width="96" />

# ⚡ ZAPOR

**Zero bloat. Default-deny. Built to stay locked when your willpower doesn't.**

[![Live Site](https://img.shields.io/badge/Live-zapor.pages.dev-8B5CF6?style=for-the-badge&logo=cloudflarepages&logoColor=white)](https://zapor.pages.dev)
[![Windows Release](https://img.shields.io/badge/Windows-v1.1.0_EXE-8B5CF6?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/SpandanBiswaz/Zapor/releases/tag/v1.1.0-win)
[![Android Release](https://img.shields.io/badge/Android-v0.3.0_APK-8B5CF6?style=for-the-badge&logo=android&logoColor=white)](https://github.com/SpandanBiswaz/Zapor/releases/tag/v0.3.0)
[![License: MIT](https://img.shields.io/badge/License-MIT-1C2029?style=for-the-badge&labelColor=14171D&color=8B5CF6)](LICENSE)

[**🌐 Live Website**](https://zapor.pages.dev) · [**🚫 Preview `/blocked` Screen**](https://zapor.pages.dev/blocked?site=youtube.com&deep_reset=1) · [**⬇️ Releases (Win v1.1.0 · Android v0.3.0)**](https://github.com/SpandanBiswaz/Zapor/releases) · [**🐛 Report an Issue**](https://github.com/SpandanBiswaz/Zapor/issues)

</div>

---

> **⚡ Current Status:** **Windows v1.1.0 `.exe`** and **Android v0.3.0 `.apk`** are now released on [**GitHub Releases**](https://github.com/SpandanBiswaz/Zapor/releases).
>
> **Built for real focus:** Most blockers play whack-a-mole with a blocklist. **ZAPOR flips the script to default-deny** — while a lockdown is active, *everything* is blocked except the exact apps and study domains you allow.

---

## ⬇️ Download & Run

Grab the latest standalone builds from [**GitHub Releases**](https://github.com/SpandanBiswaz/Zapor/releases):

* **Windows (`Zapor-v1.1.0-win-x64.exe`):** Standalone single-file `.exe` (no separate .NET runtime install required).
  * **Default-deny browser policy:** Automatically enforces `URLBlocklist = ["*"]` + `URLAllowlist` in **Google Chrome**, **Microsoft Edge**, and **Brave** during lockdown (`HKLM` when run as Administrator, `HKCU` fallback otherwise) — with atomic backup & restore at `%AppData%\Zapor\policy-backup.json`.
  * **Windows SmartScreen:** Because this is an unsigned open-source build, Windows may show *"Windows protected your PC"* on first launch. Click **More info → Run anyway**.
  * **Hosts file extra layer:** Right-click and choose **Run as Administrator** to also enable the atomic Windows `hosts` file guard alongside `HKLM` browser policies.
  * Local config, allowlist, fullscreen toggle, and records persist at `%AppData%\Zapor\config.json`.
* **Android (`zapor-v0.3.0-debug.apk`):** Sideload on Android 8.0+ (API 26+).
  * If **Google Play Protect** prompts on install, review and allow installation for the open-source APK.
  * On **Android 13+**, if the Accessibility toggle is grayed out (**Restricted Settings**), open **App Info → ⋮ (3 dots) → Allow restricted settings**, then enable the shield.

---

## 🎯 Why ZAPOR Hits Different

* **Default-Deny Allowlist** — Stop guessing every distracting app or website. Approve only what helps you study; ZAPOR locks out the rest.
* **Dual-Timer Accountability** — One timer tracks your total grind (**Current Focus**). The second tracks your unbroken discipline (**Deep Focus**) — and resets straight to `00:00` the instant you slip up.
* **High-Friction Anti-Bypass** — Read-only config while locked, `com.android.settings` blocked mid-lockdown on Android, `Custom Timer` locked until `00:00`, and a strict typed confirmation for `Strict Stopwatch`.
* **Roast-Powered `BLOCKED!` Screen** — Every distraction gets greeted with a fullscreen dark-slate purple wall and rotating roasts synced across Web, Windows, and Android.
* **Zero Bloat & Privacy-First** — On-device Android DNS filtering (`VpnService`) with zero external servers, zero tracking, and zero browsing data leaving your phone.

---

## ✨ Core Features

| Feature | Platform | What It Does |
| :--- | :--- | :--- |
| **Default-Deny Allowlist** | Windows · Android | Only approved apps and domains (e.g., `ncert.nic.in`, `github.com`, `khanacademy.org`, `zapor.pages.dev`) stay accessible while locked. |
| **Dual-Timer Engine** | Windows · Android | **Current Focus** keeps counting through slip-ups. **Deep Focus** resets immediately to `00:00` on every block. |
| **Win32 App & Window Guard** | Windows | Real `GetForegroundWindow` / `IsIconic` / `GetWindowRect` polling with OS/Microsoft service auto-allow, `SystemSettings`/`Taskmgr`/`regedit` blocking, and minimize + optional fullscreen-exit detection. |
| **Default-Deny Browser Policy** | Windows | Writes `URLBlocklist = ["*"]` and `URLAllowlist` for Chrome, Edge, and Brave (`HKLM` when Admin, `HKCU` fallback) with atomic backup & restore + `hosts` guard and `127.0.0.1:47891` loopback fallback. |
| **On-Device DNS Shield** | Android | Local `VpnService` intercepts DNS queries, returns `NXDOMAIN` for non-allowed domains, auto-allows OS/captive-portal DNS, and raises `BLOCKED!` only for foreground apps. |
| **System Auto-Allow Guard** | Android | Automatically exempts launchers, keyboards/IMEs, System UI, permission controllers, and non-launchable services so you never lock yourself out of your phone. |
| **In-App Permission Guides** | Android | Clear dark-slate helper dialogs walk users through Accessibility (including Android 13+ Restricted Settings), Local DNS VPN, and optional Device Admin. |
| **Real App Icons & Return Chooser** | Android | Shows cached launcher icons in the app picker, allowed-app chips, and the `BLOCKED!` screen's **Return to Study App** chooser. |
| **Daily Streaks & Achievements** | Android | Tracks daily streaks (`current` & `longest`) plus 6 clean badges (**First Bolt**, **Clean Run**, **Deep 15**, **Deep 60**, **3-Day Streak**, **7-Day Streak**). |
| **Real Browser Redirect** | Web · Windows | Blocked domains redirect to `https://zapor.pages.dev/blocked?site=<domain>&deep_reset=1`, backed by an offline fallback page. |

```mermaid
flowchart TD
    S[⚡ Start Lockdown] --> C[Current Focus Time<br/>counts steadily]
    S --> D[Deep Focus Time<br/>unbroken streak]
    X[🚫 Blocked app or site opened] --> D0[Deep Focus RESETS to 00:00]
    X --> C1[Current Focus keeps going]
    X --> B[Fullscreen BLOCKED! overlay + Roast]
```

---

## 📱 Android App (`android/`)

Built with **Kotlin + Jetpack Compose + Material 3**, automatically compiled on GitHub Actions into a downloadable debug `.apk`.

### Download the Latest APK
1. Open [**Actions → Android Debug APK**](https://github.com/SpandanBiswaz/Zapor/actions/workflows/android-apk.yml).
2. Click the latest green workflow run on `main`.
3. Under **Artifacts**, download **`zapor-v0.2-debug-apk`** *(or **`zapor-v0.3-debug-apk`** once PR #5 merges)*.
4. Install the `.apk` on your Android device (Android 8.0+ / API 26+).

### First-Time Setup (No README Required!)
ZAPOR includes built-in helper dialogs for every permission:
* **Accessibility Shield** — Detects foreground app switches (and blocks `Settings` mid-lockdown). On Android 13+, if the toggle is grayed out: tap **Open App Info → ⋮ (3 dots) → Allow restricted settings**.
* **Display Over Other Apps** — Raises the fullscreen `BLOCKED!` overlay.
* **Local DNS Shield (VPN)** — Runs **100% on-device** to filter domains against your allowlist.
* **Device Admin Guard *(Optional)*** — Prevents uninstalling ZAPOR mid-lockdown. Disable Device Admin first whenever you want to uninstall.

---

## 🏗️ Architecture

```text
Zapor/
├── android/                 # Kotlin + Jetpack Compose + Material 3 Android app
│   └── app/src/main/java/com/spandan/zapor/
│       ├── data/            # AllowlistModels, RoastMessages, ZaporPreferences, StreakAndAchievements
│       ├── engine/          # StateFlow-driven DualTimerEngine
│       ├── blocker/         # AppBlockerAccessibilityService, ZaporVpnService, ZaporDeviceAdminReceiver
│       └── ui/              # ZaporTheme, DashboardScreen, BlockedActivity, PermissionsHelper, AppIconImage
├── src/
│   ├── Zapor.Core/          # .NET 8 — Dual-timer engine, state machine, roast copy, sync & update stubs
│   ├── Zapor.Watcher/       # .NET 8 Windows Service — Process/window monitoring & watchdog
│   ├── Zapor.Network/       # .NET 8 — Loopback (127.0.0.1:47891) redirector & offline fallback HTML
│   └── Zapor.App/           # .NET 8 WPF — Dark-slate purple desktop shell & BLOCKED! overlay
├── web-blocked/             # Zero-dependency static site deployed to zapor.pages.dev
│   ├── assets/              # styles.css, landing.js, blocked.js, logo, banner & favicons
│   ├── blocked/             # /blocked?site=<domain>&deep_reset=1 route
│   ├── _headers             # Strict CSP, X-Frame-Options, nosniff
│   └── index.html           # Landing page + interactive /blocked demo
├── .github/workflows/
│   └── android-apk.yml      # Automated JDK 17 Gradle debug APK build & artifact upload
├── AGENTS.md                # AI coding agent guidelines, design tokens & CSP rules
├── SELF.md                  # Living project memory & task notes
├── LICENSE                  # MIT License (Copyright 2026 Spandan Biswas)
├── Zapor.sln
└── wrangler.toml            # Cloudflare Pages config (kept at root, never served publicly)
```

```mermaid
flowchart LR
    A[User opens app / site] --> B{On Allowlist?}
    B -- Yes --> C[✅ Allowed normally]
    B -- No --> D[ZAPOR Guard<br/>Accessibility / VPN / Watcher]
    D --> E[🚫 Fullscreen BLOCKED! + Roast]
    D --> F[⏱️ Deep Focus reset to 00:00]
    E -. Web / Offline .-> G[zapor.pages.dev/blocked<br/>or local fallback]
```

---

## 🎨 Brand & Design System

Every platform — Web, Windows WPF, Offline Fallback, and Android Compose — shares the exact same dark-slate purple design tokens:

| Token | Value | Usage |
| :--- | :--- | :--- |
| Background | `#111318` | App & site canvas |
| Surface | `#14171D` | Cards & panels |
| Elevated Surface | `#1C2029` | Nested UI & chips |
| Border | `#262B36` | Subtle hairlines |
| Primary Accent | `#8B5CF6` | Buttons, active states, bolt glow |
| Accent Hover | `#A78BFA` | Highlights & hover states |
| Accent Tint | `rgba(139, 92, 246, 0.14)` | Pills, badges & unlocked achievements |
| Text Primary | `#F3F4F6` | Headings & primary values |
| Text Secondary | `#9CA3AF` | Descriptions & metadata |
| Danger | `#EF4444` | Slip-up resets & strict unlock actions |

---

## 🚀 Cloudflare Pages Deployment

`zapor.pages.dev` auto-deploys from `main` with build output directory set to `web-blocked`.

Deploy manually from the repository root:

```bash
npx wrangler pages deploy web-blocked --project-name=zapor
```

---

## 🗺️ Roadmap

* [x] **Web & Base Scaffold** — Live `zapor.pages.dev` landing page, CSP-hardened `/blocked` screen, and `.NET 8` desktop solution scaffold
* [x] **Android v0.1** — Jetpack Compose app, dual-timer engine, Accessibility blocker, local DNS VPN, Device Admin guard & CI APK workflow
* [x] **Android v0.2** — Dynamic system/launcher/IME auto-allow, background OS DNS fix & in-app permission helper dialogs
* [x] **Android v0.3** — Real cached app icons, installed-only default study/web apps, `BLOCKED!` return-app chooser, Daily Streaks & Achievements *(released as `v0.3.0`)*
* [x] **Windows Enforcement (`v1.0.0-win`)** — Real `Zapor.Watcher` Win32 polling, OS/Microsoft service auto-allow, minimize/fullscreen detection, `ZaporLockPipe` IPC, `Zapor.Network` loopback redirector (`127.0.0.1:47891`), atomic `hosts` guard, and `%AppData%\Zapor\config.json` persistence
* [x] **Windows v1.1 (`v1.1.0-win`)** — Default-deny Chromium browser policy guard (Chrome, Edge, Brave), redesigned WPF UI with real Zapor logo & `.exe` icon, extracted app icons, domain pill chips, timer presets (`25m`–`120m`), and publisher metadata
* [ ] **Cross-Platform Sync** — Live Firebase Firestore sync between Windows & Android

---

## 📄 License

Licensed under the [**MIT License**](LICENSE) — Copyright © 2026 **Spandan Biswas**.

---

<div align="center">
<sub>⚡ Built by <a href="https://github.com/SpandanBiswaz">SpandanBiswaz</a> · Open-source study lockdown</sub>
</div>
