# AGENTS.md — AI Coding Agent Guidelines for Zapor

Read this before modifying anything in `SpandanBiswaz/Zapor`.

## Repository Structure

- `src/Zapor.Core/` — Pure `.NET 8` domain models, `DualTimerEngine`, `SessionStateMachine`, `RoastMessages`, `ZaporConstants`, sync/update interfaces and stubs.
- `src/Zapor.Watcher/` — `.NET 8` Windows Service skeleton for process/window monitoring and anti-bypass watchdog enforcement.
- `src/Zapor.Network/` — `.NET 8` contracts and stubs for `127.0.0.1` loopback redirect, hosts-file guard, domain matcher, and offline fallback HTML (`Fallback/blocked-offline.html`).
- `src/Zapor.App/` — `.NET 8` WPF desktop shell (`Themes/KazhdyyDark.xaml`, views, view models).
- `web-blocked/` — Static, zero-dependency site deployed to Cloudflare Pages (`zapor.pages.dev`).
  - `index.html` — Main landing page with interactive `/blocked` demo.
  - `blocked/index.html` — Live blocked screen reading `?site=<domain>&deep_reset=1`.
  - `assets/` — `styles.css`, `landing.js`, `blocked.js`, `zapor-logo.png`, `favicon.png`.
  - `_headers` — Security headers including strict CSP.
- `wrangler.toml` — Cloudflare Pages configuration. **MUST stay at repo root** so it is never publicly served.
- `README.md`, `AGENTS.md`, `SELF.md` — Project docs and living memory.

## Design Tokens (Strict)

Maintain exact visual consistency across web (`styles.css`), offline fallback (`blocked-offline.html`), WPF (`KazhdyyDark.xaml`), and C# (`ZaporConstants.cs`):

| Token | Value |
| --- | --- |
| Background | `#111318` |
| Surface | `#14171D` |
| Elevated Surface | `#1C2029` |
| Subtle Border | `#262B36` |
| Primary Accent | `#8B5CF6` (purple) |
| Accent Hover / Glow | `#A78BFA` |
| Subtle Accent Tint | `rgba(139, 92, 246, 0.14)` (`#248B5CF6` in XAML) |
| Text Primary | `#F3F4F6` |
| Text Secondary | `#9CA3AF` |
| Danger | `#EF4444` |

- Brand name is strictly **`ZAPOR`** (no Cyrillic / Russian text anywhere in UI, titles, constants, or docs).
- Typography uses CSP-safe, offline-ready font stacks (`Space Grotesk` / `Plus Jakarta Sans` UI + `JetBrains Mono` / `Cascadia Code` mono). Do not add external CDN font links that violate CSP or break offline.

## Security & CSP Rules

- `web-blocked/_headers` enforces:
  `default-src 'self'; style-src 'self'; script-src 'self'; font-src 'self'; img-src 'self' data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'`
- **Zero `innerHTML`**, `outerHTML`, `document.write`, or string-interpolated HTML in any web script. Always render query parameters (`?site=`) and dynamic text with **`textContent` only**.
- **No inline `<script>` or inline `style=""` attributes** in `web-blocked/`. Keep JS in `web-blocked/assets/*.js` and CSS in `web-blocked/assets/styles.css`.
- Because `form-action 'none'` is set, interactive widgets (like the Test Block demo) must navigate via JS (`window.location.href`) rather than native HTML form submission.
- Keep `wrangler.toml` at the repository root — never copy it into `web-blocked/`.

## Copy Sync Rule

The canonical `BLOCKED!` headline, sub-message (`"Spandan thinks it's bad to be distracted"`), and rotating roast list must stay synchronized across:

1. `src/Zapor.Core/Engine/RoastMessages.cs`
2. `web-blocked/assets/blocked.js`
3. `src/Zapor.Network/Fallback/blocked-offline.html`

## Build & Scope Constraints

- **Do NOT build `.exe` binaries, installers, or publish artifacts** unless the user explicitly asks.
- **Do NOT implement native `Zapor.Watcher` hooks or `Zapor.Network` hosts/loopback enforcement** prematurely; keep changes strictly scoped to the current task.
- Keep C# code clean, idiomatic `.NET 8` with file-scoped namespaces, nullable safety, and minimal dependencies.
- Keep `web-blocked/` zero-dependency (no npm build step, no frameworks, pure static HTML/CSS/JS).
