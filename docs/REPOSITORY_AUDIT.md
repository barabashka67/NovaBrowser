# Repository audit — Rust + CEF migration

Audit date: 2026-12-29
Repository: barabashka67/NovaBrowser
Audited ref: main
Migration branch: rust-cef-foundation

## Confirmed baseline

- The solution is a .NET 8 Windows WPF application.
- The browser host uses Microsoft.Web.WebView2 1.0.2903.40.
- MainWindow.xaml.cs owns WebView2 initialization, tab creation, navigation, download events, profile paths, private-window setup, and request filtering.
- The Rust library is a cdylib named nova_core and exports nova_should_block_host through a C ABI.
- The Rust library contains a small hard-coded tracker hostname list and unit tests for exact matches, subdomains, lookalikes, case normalization, null pointers, and regular hosts.
- The managed application contains a second copy of the tracker list as a fallback. This duplication can drift and should be removed after the policy interface is migrated and tested.
- Private windows use separate temporary WebView2 user-data directories. This is local profile isolation, not IP anonymity.
- The project documentation explicitly states that Tor routing, verified DNS/WebRTC/IPv6 leak protection, and hardened anti-fingerprinting are not implemented.
- The project file conditionally embeds the native DLL if it exists, then extracts it to LocalAppData at runtime. The managed fallback means the app can appear to work even when the native library is absent; build/release checks should make that state visible.

## Risks and gaps

### Architecture
- Most application and browser lifecycle logic remains in C#/WPF; the current Rust crate is a narrow hostname matcher, not a Rust browser core.
- CEF is a C/C++ API with subprocess, callback, reference-counting, and thread-affinity requirements. A Rust migration needs an explicit FFI adapter and a pinned CEF distribution.
- No CEF host, subprocess executable, CEF resources/locales packaging, or Rust-native desktop shell was found in the inspected files.

### Privacy and security
- The built-in domain list is not a maintained content-blocking ruleset and does not provide comprehensive ad/tracker protection.
- WebView2 private profile cleanup is best-effort and cannot be represented as forensic secure deletion.
- Network routing, DNS policy, WebRTC/IPv6 leak tests, Tor isolation, and fail-closed proxy enforcement are not implemented in the audited baseline.
- Disabling password autosave/autofill is useful data minimization but is not a substitute for browser sandboxing or a hardened engine.

### Maintainability and release
- The Rust crate is built as a cdylib for interop; no root Cargo workspace or Rust-specific CI gate was present on the inspected main ref.
- The inspected project file and solution show a Windows WPF application. The existing release workflow was not located during this targeted file audit, so its exact packaging steps remain to be reviewed.
- The README describes a single-file NOVA.exe release, but WebView2 Runtime remains an external prerequisite or first-run installation.

## First implementation slice on rust-cef-foundation

- Added a root Cargo workspace containing the existing native/nova_core crate.
- Added a stable Rust toolchain declaration with rustfmt and Clippy.
- Added a Windows x64 GitHub Actions workflow for formatting, Clippy, tests, and release compilation.
- Added the Rust + CEF architecture and migration plan.

## Next required work

1. Trigger and inspect the new Rust CI workflow; fix all formatting, lint, test, and target-build failures.
2. Remove duplicated tracker policy by making one Rust policy implementation authoritative and adding explicit FFI contract tests.
3. Record a reproducible baseline for startup time, idle memory, per-tab memory, navigation latency, and CPU.
4. Evaluate current CEF Rust bindings against CEF version support, Windows x64 support, callback coverage, maintenance, and licensing. Prefer a narrow C++ shim if bindings are stale or incomplete.
5. Build a minimal CEF proof of concept on a separate feature branch before committing to a full Rust UI migration.
6. Keep the WebView2 app and its release path intact until the CEF replacement reaches functional parity and passes security review.

## Audit boundary

This was a targeted source audit based on the README, security/design documentation, project file, solution, WPF window, application entry point, and native Rust crate. It is not a complete line-by-line review of every repository file, a successful local build, or a penetration test.