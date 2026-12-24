<!-- NØVA BROWSER / REPOSITORY LANDING PAGE -->

<div align="center">

<img src="Gemini_Generated_Image_9f098eb4674b1bad.jpeg" width="112" alt="NØVA Browser mark" />

# NØVA BROWSER

### PRIVATE BY DESIGN · SECURE BY DEFAULT

A Windows-first browser project built around **privacy, clarity and deliberate control**.

[![Platform](https://img.shields.io/badge/PLATFORM-WINDOWS_10%2F11-242A30?style=for-the-badge)](#)
[![Status](https://img.shields.io/badge/STATUS-EARLY_DEVELOPMENT-59636E?style=for-the-badge)](#)
[![License](https://img.shields.io/badge/LICENSE-TBD-242A30?style=for-the-badge)](#)

[OVERVIEW](#overview) · [DESIGN](#design-language) · [SECURITY](#security-model) · [ROADMAP](#roadmap)

</div>

---

## OVERVIEW

NØVA is an independent browser project for Windows 10 and 11. Its purpose is to make privacy controls understandable, visible and dependable instead of hiding them behind technical menus.

The project is being developed with a **hybrid privacy model**: conventional browsing with hardened privacy protections, plus an explicitly selected Tor-backed mode for traffic that must use the Tor network.

> NØVA is under active development. It is not yet a released browser and must not be relied on for sensitive activity.

## DESIGN LANGUAGE

The product and its developer-facing materials share one visual system derived from the NØVA identity:

| Foundation | Direction |
|:--|:--|
| Palette | Obsidian, graphite, brushed silver, restrained ice-white highlights |
| Surfaces | Layered dark glass, subtle borders, controlled depth |
| Typography | Wide, heavy display headings; highly legible UI text |
| Icons | One consistent outline icon family, uniform stroke and proportions |
| Motion | Quiet, purposeful transitions; no distracting effects |
| Layout | Spacious, precise, editorial and minimal |

The browser interface will use a cohesive icon set and a typography system with extended display styles. Emoji are not part of the product interface.

See [DESIGN SYSTEM](docs/DESIGN_SYSTEM.md).

## PRIVACY ARCHITECTURE

- **Network modes:** direct hardened browsing and an explicitly enabled Tor mode.
- **Tracker protection:** block known tracking domains and third-party tracking techniques.
- **Fingerprinting resistance:** reduce unnecessary entropy and avoid unstable, self-defeating spoofing.
- **Leak controls:** test DNS, WebRTC and route isolation; report the limits of each protection.
- **Local data controls:** clear session data and provide understandable storage controls.
- **No hidden telemetry:** diagnostics must be opt-in, minimal and documented.

### Important security boundaries

NØVA will not claim perfect anonymity. Tor does not make a user invulnerable, and browser fingerprinting cannot be solved by changing a few exposed values. Tor mode must fail closed if its required route is unavailable; it must never silently fall back to a direct connection.

See [SECURITY MODEL](docs/SECURITY.md).

## ROADMAP

- [x] Establish project identity and initial repository documentation
- [x] Define initial Windows application structure and supported runtime
- [ ] Build the Windows desktop shell and navigation
- [ ] Integrate a maintained browser engine
- [ ] Implement privacy dashboard and tracker controls
- [ ] Add isolated Tor mode and route verification
- [ ] Add automated privacy and leak regression tests
- [ ] Publish signed preview builds and release documentation

## DEVELOPMENT PRINCIPLES

1. Prefer maintained, independently reviewed components over custom security code.
2. Make privacy state visible and understandable.
3. Keep network modes explicit; never silently change a user's route.
4. Test claims with repeatable checks.
5. Do not collect browsing history, page contents or identifiers for analytics.

## PROJECT STATUS

NØVA is currently in the architecture and foundation phase. The first Windows preview source is now in the repository. It uses the Microsoft Edge WebView2 runtime as a temporary functional shell. Tor routing, tracker filtering, hardened fingerprinting defenses, and verified leak prevention are not implemented yet. Do not use this preview for sensitive activity.

<div align="center">

**NØVA BROWSER**

<sub>Quiet interface. Clear controls. Privacy without theatre.</sub>

</div>


## BUILDING THE PREVIEW

Requirements: Windows 10/11, .NET 8 SDK, and Microsoft Edge WebView2 Runtime.

```powershell
dotnet restore NovaBrowser.sln
dotnet run --project src/NovaBrowser/NovaBrowser.csproj
```

A Windows x64 preview artifact is configured through the GitHub Actions workflow at `.github/workflows/windows-build.yml`.
