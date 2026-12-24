# Security model

## Current status

This document describes intended behavior. The implementation is not complete and no protection claim should be interpreted as verified until automated tests exist.

## Threat model

NØVA aims to reduce exposure to:
- cross-site tracking and known advertising trackers;
- unnecessary browser fingerprinting entropy;
- accidental disclosure through DNS, WebRTC or incorrect proxy routing;
- persistent local browsing data after a private session.

NØVA does not guarantee protection against a compromised operating system, malicious browser extensions, endpoint malware, a user voluntarily identifying themselves, traffic correlation by a capable adversary, or vulnerabilities in the underlying browser engine.

## Network modes

### Standard protected mode
Uses the configured network connection with tracker protections and browser privacy hardening. It does not hide the user's IP address from websites.

### Tor mode
Must route browser traffic through Tor and verify the route before allowing navigation. If Tor is unavailable or the route check fails, navigation must be blocked rather than sent directly. DNS and auxiliary traffic must not bypass the Tor route.

### Additional proxy routes
Any future proxy mode must show the operator, route type and trust limitations. NØVA must not describe an arbitrary proxy as equivalent to Tor.

## Engineering requirements

- Do not implement custom cryptography.
- Keep the browser engine and network-routing components updated.
- Treat extensions as a significant attack surface.
- Do not persist private-session history, cookies or cache after session teardown.
- Make diagnostics opt-in and scrub sensitive values.
- Maintain regression tests for DNS, WebRTC, IPv6 and proxy bypass behavior.
- Publish known limitations and security advisories.

## Verification policy

A feature is not marked complete because a setting exists. It is complete only after its behavior is tested on supported Windows versions and the result is documented.
