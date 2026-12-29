# NØVA Rust + Chromium/CEF architecture

## Decision

NØVA is a Windows-first browser whose application logic and native subsystems are Rust-first. Chromium remains the web compatibility engine and is integrated through CEF. Rust does not replace Chromium's HTML, CSS, JavaScript, networking, sandbox, or rendering implementations.

The migration is incremental. The existing .NET 8/WPF + WebView2 application remains the known-good reference until the Rust/CEF host can pass the same navigation, profile, download, and security regression tests. Do not remove the current application or change the default release artifact until the replacement is demonstrably buildable and usable.

## Target components

- nova-shell: Windows application lifecycle, windows, menus, commands, accessibility, and UI state.
- nova-browser: CEF lifecycle, browser instances, navigation, callbacks, and process coordination.
- nova-policy: request policy, host normalization, filter-list evaluation, exceptions, and policy tests.
- nova-profile: profile lifecycle, storage partitioning, private-session cleanup, and data controls.
- nova-network: explicit proxy configuration, DNS policy, route diagnostics, and fail-closed proxy enforcement. It must not claim VPN or Tor anonymity merely because a proxy setting exists.
- nova-updater: signed and authenticated update metadata and safe update installation (later phase).

The current native/nova_core crate is retained as the first Rust component during migration. Its existing C ABI is a temporary compatibility boundary for the WebView2 preview, not the long-term architecture contract.

## CEF integration constraints

CEF exposes a C/C++ API and owns multiple subprocess roles. Rust integration therefore requires a carefully maintained FFI boundary or a reviewed binding layer. Keep CEF callbacks, reference counting, thread affinity, and shutdown ordering behind a small adapter. Never call UI-thread-only CEF APIs from arbitrary Rust worker threads. Keep CEF binaries, resources, locales, subprocess executable, and licenses/version metadata aligned with the exact CEF distribution.

Before selecting a binding crate, verify its maintenance activity, supported CEF version, Windows x64 support, callback coverage, licensing, and ability to build reproducibly. Do not choose an unmaintained wrapper just to avoid writing a small C++ shim.

## Security invariants

1. A failed or unavailable configured proxy route must never silently fall back to direct navigation in a mode labelled anonymous/private-networked.
2. Private browsing means separate ephemeral browser storage; it does not itself hide the network address or prevent traffic correlation.
3. Browser engine sandboxing must remain enabled. Do not add broad command-line switches that disable Chromium security features.
4. Downloaded files are outside browser-profile cleanup and must be described clearly to the user.
5. Filter rules are untrusted input: parse defensively, cap resource use, and test malformed lists.
6. Do not implement cryptographic primitives. Use maintained, audited libraries and platform facilities.
7. No telemetry or diagnostics containing browsing URLs, search terms, cookies, or identifiers by default.
8. A security feature is complete only after automated regression tests and documented manual verification.

## Performance principles

- Measure cold start, warm start, idle memory, per-tab memory, navigation latency, and CPU under a repeatable workload.
- Avoid duplicate browser processes and unnecessary background polling.
- Bound caches and filter-list memory; use efficient immutable snapshots for request-time policy checks.
- Keep expensive parsing and list updates off latency-sensitive CEF callback paths.
- Do not disable site isolation, sandboxing, or other browser protections to improve benchmark scores.

## Migration stages

1. Establish a Rust workspace, formatting/lint/test CI, and a documented security/performance baseline.
2. Extract and test request policy and host normalization in Rust without changing the existing UI.
3. Add a minimal CEF host prototype on a dedicated branch/build target; verify startup, subprocesses, navigation, shutdown, and packaging.
4. Implement profiles, downloads, tabs, and permissions behind explicit interfaces; add parity tests against the preview.
5. Add maintained filter-list ingestion, update signatures, exceptions, and regression tests.
6. Implement and test proxy/Tor routing as a separate feature with fail-closed semantics and leak tests.
7. Only after parity and security review, make the Rust/CEF application the default release and retire WebView2.

## Current status

This branch establishes the Rust workspace and CI foundation. It does not yet contain a CEF integration or a replacement browser UI. The existing WebView2 preview remains the only implemented browser host until subsequent stages are completed.
