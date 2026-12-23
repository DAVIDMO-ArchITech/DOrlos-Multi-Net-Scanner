# Changelog

## 1.8.92 (2026-12-23)

- The **New** filter is now **New Since Scan**, at the end of the filter buttons after All addresses.

## 1.8.91 (2026-12-23)

- Three clear buttons: **Workbook Export** (pick the columns, then open in Excel), **Report Creator** (design a PDF report) and **Export**.
- **Export** asks what kind of file first: PDF, Word, Excel, web page, plain or raw text, CSV, tab-separated, XML, JSON, an IP list (for Nmap and Angry IP Scanner) or an IP:port list. Then it asks for the columns where they apply.
- New **Word export** (.docx): a summary and a table of the columns you pick, on landscape pages. Also on the command line: `--out scan.docx`.
- The left menu's NETWORK and APP labels, which looked like menu items that did nothing, are replaced by a thin divider.
- The "shown · live" count moved to the summary line, so the toolbar no longer overlaps on smaller windows.

## 1.8.90 (2026-12-23)

- The report designer closes once the PDF is created, and the PDF opens. If saving fails, it stays open so nothing is lost.

## 1.8.89 (2026-12-23)

**Fixes and changes from testing**

- Fixed: the Live / New / Open ports / Web pages / Shared folders / All addresses buttons showed an error.
- The menu on the left slides away when a scan starts, so the results get the room. The arrow on its edge (or **View → Menu on the left**) brings it back.
- The details panel opens when you select a device and is hidden otherwise. Click a clear part of the window, or its arrow, to close it and deselect.
- Scan plan tabs now sit on top of the scan page, where they're easier to see.
- **Clear** button for the results, and a **PDF report** button (also **File → PDF report**, `Ctrl+P`).
- Export and Open in Excel ask which columns to include. The usual ones start ticked, and your choice is remembered.
- A device's own SNMP answer now names its maker: a Brother printer shows "Brother" rather than the maker of its network card, which is listed separately.
- Icons on each piece in the report designer.

**Since 1.0.1**

- **PDF reports with a designer.** Three built-in designs or your own: add, remove and drag pieces, pick each chart's data and style (donut, bars, meters, table), add a logo, accent colour and paper size, and preview the PDF as you edit. Designs export and import as `.mnreport` files. Also a plain-text report.
- **Exact models over SNMP** (v1, v2c and v3) from the shared device database: 695 product families from 297 makers. v3 passwords are stored encrypted (DPAPI) and never written to scan files or reports.
- **Printers and copiers** through the Printer MIB: model, serial and supply levels.
- **No-login identity readers** for Philips Hue, Shelly, QNAP, HPE iLO, Redfish, UniFi, VMware and NUT.
- **Find devices** card: neighbor table, ARP sweep, listening for LLDP/CDP/MikroTik/Ubiquiti announcements, and one-address SNMP identify. Listening also runs during a scan.
- **Device history matches across scans** by MAC, serial number and name. It is now off by default, and the app names the file it will create before turning it on.
- **Doorbell** for new devices, an **IP conflict** badge, and **Where is it?** (switch port, switch location and LLDP/CDP).
- **Settings in the registry or one file beside the app** (`DOrlos_NetScan_Settings.json`). Passwords are never carried over when switching.
- **Missing-file prompt:** if a settings, history or MAC database file the app made is deleted, the app asks you to browse for it or continue with blank settings.
- The downloaded MAC database is now `DOrlos_MAC_Database_<date>.db`, and the app asks before creating it. The newest matching file is used.
- Scan plan tabs, and the MAC and device databases moved into the open-source [D.Orlo's Network Engine](https://github.com/DAVIDMO-ArchITech/DOrlos-Network-Engine).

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
