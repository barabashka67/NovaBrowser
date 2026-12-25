<!-- NØVA BROWSER / REPOSITORY LANDING PAGE -->

<div align="center">

<img src="Gemini_Generated_Image_9f098eb4674b1bad.jpeg" width="112" alt="NØVA Browser mark" />

# NØVA BROWSER

### PRIVATE BY DESIGN · SECURE BY DEFAULT

A Windows-first browser project built around **privacy, clarity and deliberate control**.

[![Platform](https://img.shields.io/badge/PLATFORM-WINDOWS_10%2F11-242A30?style=for-the-badge)](#)
[![Status](https://img.shields.io/badge/STATUS-EARLY_PREVIEW-59636E?style=for-the-badge)](#)
[![Engine](https://img.shields.io/badge/ENGINE-WEBVIEW2-242A30?style=for-the-badge)](#)

</div>

---

## CURRENT PREVIEW

The repository contains a Windows desktop browser shell using Microsoft Edge WebView2, with a small native Rust policy library for hostname filtering. The current interface uses a graphite glass visual system and the project logo.

Implemented in the current preview:
- Address bar with URL normalization and DuckDuckGo search.
- Independent browser tabs with per-tab navigation state, title updates and close controls.
- Back, forward, reload, stop and start-page navigation for the selected tab.
- A small built-in tracker-domain denylist evaluated by the Rust native library (with a managed fallback). The Shield switch enables or disables this filter and reports the number of blocked requests.
- A graphite glass interface, local brand mark, and keyboard shortcuts for common navigation.
- Local JSON bookmarks saved under the user's local NØVA application data directory.
- A clear-browsing-data action for the active WebView2 profile.
- A local bookmark manager with open/remove actions.
- A download save dialog and a dedicated NØVA downloads folder.
- Separate private windows using temporary WebView2 user-data directories, with best-effort cleanup on close. Private windows use the normal network route and do not provide IP anonymity.
- Persistent browser profile; password autosave and general autofill are disabled.
- GitHub Actions Windows x64 build workflow.

## SECURITY STATUS — READ BEFORE USE

This is an early development preview, **not an anonymous or hardened browser**.

The Rust module is currently a small hostname-matching library, not a replacement browser engine. The tracker filter is a small built-in domain list, not a maintained EasyList/uBlock-class content blocker. It can miss trackers and may occasionally block legitimate resources. It does not remove tracking parameters, inspect page scripts, or prevent first-party tracking.

The current network route is direct. **Tor is not integrated.** There is no verified DNS/WebRTC/IPv6 leak protection, no Tor circuit isolation, and no hardened anti-fingerprinting implementation. WebView2 is Chromium-based and does not inherit Tor Browser's privacy hardening. Do not use this preview for sensitive activity or rely on it for anonymity.

NØVA will not label a connection as Tor or secure unless the route is implemented and independently tested. Tor mode must fail closed rather than silently fall back to a direct connection.

## DESIGN

Obsidian and graphite surfaces, restrained silver highlights, spacious layouts, readable typography and consistent outline iconography. No emoji-led UI and no neon/cyberpunk styling.

See [DESIGN SYSTEM](docs/DESIGN_SYSTEM.md) and [SECURITY MODEL](docs/SECURITY.md).

## BUILD

Development requirements: Windows 10/11 x64, .NET 8 SDK, Rust stable and Microsoft Edge WebView2 Runtime. The downloadable release is a single self-contained `NOVA.exe` and does not require a separately installed .NET runtime.

```powershell
cargo build --manifest-path native/nova_core/Cargo.toml --release --target x86_64-pc-windows-msvc
dotnet restore NovaBrowser.sln
dotnet run --project src/NovaBrowser/NovaBrowser.csproj
```

The Rust DLL is optional for local development; if it has not been built, the browser uses the small managed fallback tracker list. GitHub Actions builds the Rust module and embeds it into the single-file application; the app extracts it into its private application-data runtime folder when needed.

GitHub Actions publishes exactly one Windows x64 file: `NOVA.exe`. The .NET runtime and native application payload are bundled. If Microsoft WebView2 Runtime is missing, NØVA downloads and runs Microsoft's official bootstrapper automatically on first launch; an internet connection is therefore required for that first-time setup on machines without WebView2. The browser is not an offline all-in-one package, and the release targets Windows 10/11 x64 rather than every operating system or CPU architecture.

## ROADMAP

- [x] Windows desktop shell and navigation
- [x] Basic tracker-domain request filtering with a user-visible switch
- [x] Local bookmarks and bookmark manager
- [x] Download save flow
- [x] Temporary-profile private windows (local-session privacy only)
- [x] Clear profile browsing data
- [x] Real multi-tab architecture
- [x] Rust native hostname-policy module and unit tests
- [x] Graphite glass interface and keyboard navigation
- [ ] Maintained filter-list updates and exception controls
- [ ] Isolated Tor routing with fail-closed enforcement
- [ ] Fingerprinting and DNS/WebRTC/IPv6 leak mitigations
- [ ] Automated privacy regression tests
- [ ] Code signing and installer

<div align="center">

**NØVA BROWSER**

<sub>Quiet interface. Clear controls. Privacy without theatre.</sub>

</div>
