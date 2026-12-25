# NØVA Browser architecture

## Direction

NØVA is a Windows browser project prioritizing privacy, predictable behavior, and low overhead. The implementation is split by responsibility rather than rewritten wholesale in one language.

- Rust native core: small, auditable security-sensitive primitives such as hostname policy evaluation. It is compiled as a Windows x64 DLL and called through a narrow C ABI.
- .NET 8 / WPF: Windows desktop shell, window lifecycle, tabs, controls, and user-facing settings.
- WebView2 / Chromium: current web compatibility engine. The browser engine is not authored by NØVA, and its own network stack remains a major trust boundary.

## Rust integration

The first Rust component is native/nova_core. It contains no custom cryptography and no unsafe network stack. The C ABI is intentionally narrow. Rust unit tests cover exact-domain matching, subdomain boundaries, case normalization, and lookalike-domain rejection.

If the native library cannot load, the current application uses a small managed fallback list so browsing remains available. This fallback is not equivalent to a fully verified native security boundary.

## Privacy roadmap

1. Replace the initial tracker sample with maintained, versioned filter lists and deterministic update verification.
2. Introduce isolated normal/private profiles and reliable session teardown.
3. Add a network-routing layer with explicit fail-closed behavior for any future Tor mode.
4. Test DNS, IPv6, WebRTC, proxy bypass, and direct-connection behavior before making protection claims.
5. Reduce fingerprinting only through measured, compatibility-aware controls; avoid random spoofing that makes the browser more unique.
6. Add reproducible performance and memory benchmarks before claiming optimization wins.

## Non-goals

- Do not write a browser engine from scratch as an early milestone.
- Do not invent cryptography or TLS.
- Do not describe a VPN, arbitrary proxy, or tracker blocker as anonymity.
- Do not claim Tor protection until all browser traffic is routed and bypass tests pass.

## Performance principles

- Keep the Rust FFI surface small and avoid per-request allocations where practical.
- Keep UI work off the browser/network hot path.
- Prefer measured release-build benchmarks over language-based performance assumptions.
- Avoid adding background services, telemetry, or heavy dependencies without a concrete need.
