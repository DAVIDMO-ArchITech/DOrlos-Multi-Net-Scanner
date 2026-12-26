# Security policy

## Reporting a vulnerability

Please **don't open a public issue** for a security problem. Use GitHub's private reporting instead: **Security → Report a vulnerability** on this repository. You'll get a reply as soon as possible; this is a one-person project, so allow a few days.

Helpful details: the app version (Help → About), what an attacker could do, and the smallest way to reproduce it.

## What's in scope

- Anything the app reads off the network: SNMP replies, discovery answers, web pages, certificates, service greetings and captured frames. Most of this parsing lives in [D.Orlo's Network Engine](https://github.com/DAVIDMO-ArchITech/DOrlos-Network-Engine); report it in either repo.
- Files the app opens: saved scans (`.mnscan`), report designs (`.mnreport`), imported scanner reports and settings files.
- Stored secrets: SNMP v3 passwords are kept encrypted for the Windows user (DPAPI) and must never reach scan files, reports or exports.
- Anything that could make the app change a device without the user asking.

## Supported versions

Fixes go into the latest release. Check that the hash of your download matches the release notes: see [Verify your download](README.md#verify-your-download).
