# Security model

## Current status

This is an early preview. The implementation is incomplete; no anonymity, leak-prevention or hardened-browser claim is made.

## Threat model

NØVA aims to reduce exposure to:
- cross-site tracking and known advertising trackers;
- unnecessary browser fingerprinting entropy;
- accidental disclosure through DNS, WebRTC or incorrect proxy routing;
- persistent local browsing data after a private session.

NØVA does not guarantee protection against a compromised operating system, malicious browser extensions, endpoint malware, a user voluntarily identifying themselves, traffic correlation by a capable adversary, or vulnerabilities in the underlying browser engine.

## Network modes

### Standard mode (current)
Uses the normal system network route. The current preview applies a small built-in tracker-host denylist and disables password autosave and general autofill in WebView2. It does not hide the user's IP address, and DNS, WebRTC and IPv6 leak protection have not been verified. Do not treat this mode as hardened.

### Private window (current)
Uses a separate temporary WebView2 user-data directory for that window and attempts to delete it after the window closes. This is local-session data minimization, not network anonymity. Downloaded files intentionally remain where the user saved them. Filesystem deletion is best-effort and is not a forensic secure erase.

### Tor mode (not implemented)
Must route browser traffic through Tor and verify the route before allowing navigation. If Tor is unavailable or the route check fails, navigation must be blocked rather than sent directly. DNS and auxiliary traffic must not bypass the Tor route.

### Additional proxy routes
Any future proxy mode must show the operator, route type and trust limitations. NØVA must not describe an arbitrary proxy as equivalent to Tor.

## Engineering requirements

- Do not implement custom cryptography.
- Keep the browser engine and network-routing components updated.
- Treat extensions as a significant attack surface.
- Keep private-window cookies, cache and site storage in a separate temporary profile and attempt cleanup after close; verify cleanup behavior on Windows versions.
- Make diagnostics opt-in and scrub sensitive values.
- Maintain regression tests for DNS, WebRTC, IPv6 and proxy bypass behavior.
- Publish known limitations and security advisories.

## Verification policy

A feature is not marked complete because a setting exists. It is complete only after its behavior is tested on supported Windows versions and the result is documented.
