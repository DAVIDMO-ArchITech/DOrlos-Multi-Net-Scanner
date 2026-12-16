# Changelog

## 1.0.1 (2026-12-16)

- Fixed garbled characters in the scan status text at the bottom of the window (for example "Â·" instead of "·").

## 1.0.0 (2026-12-13)

First release.

- Scans any number of subnets, ranges and host names at the same time, with adjustable scan agents and CPU cores.
- Finds devices by ping, ARP (Windows neighbor table) and a TCP knock on common ports.
- Identifies 30 device types (cameras, NVRs, IP phones, UPSes, HVAC, card readers, printers, NAS, TVs, phones, PCs and more) from UPnP, SNMP, web pages, certificates, names, ports, service greetings and the MAC maker, with a confidence level and the reason.
- Built-in offline MAC database: 59,678 blocks merged from the IEEE registry, maclookup.app and Wireshark, with device types per maker, updatable from inside the app.
- Device history with NEW and missing devices, comments, Wake-on-LAN, remote restart/shutdown, and customizable "Open with" commands.
- Exports to Excel workbooks (.xlsx: Devices, Summary and Open ports sheets), with one-click "Open in Excel", plus CSV, TSV, HTML, JSON, XML, text and IP lists. Saved scans (.mnscan).
- Imports Angry IP Scanner and Advanced IP Scanner reports and merges them with the results, flagging MAC conflicts. Also shows when one MAC answers at several IPs.
- A built-in demo office network (Help menu).
- Command-line mode for scripted scans and MAC lookups.
