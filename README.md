<div align="center">

<img src="docs/images/banner.svg" alt="D.Orlo's Multi-Net Scanner: every network at once, every device named, typed and placed on its switch port" width="100%">

[![Download](https://img.shields.io/badge/Download-Windows%20x64-0E7490?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/releases/latest)

[![Latest release](https://img.shields.io/github/v/release/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner?color=06B6D4)](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/total?color=19A979)](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-6A717B)](LICENSE)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![MAC database](https://img.shields.io/badge/MAC%20blocks-59%2C678-F59E0B)
![Device database](https://img.shields.io/badge/exact%20models-14%2C513-22C55E)
[![Built on D.Orlo's Network Engine](https://img.shields.io/badge/Built%20on-D.Orlo's%20Network%20Engine-7C3AED)](https://github.com/DAVIDMO-ArchITech/DOrlos-Network-Engine)

**[Track development](https://github.com/users/DAVIDMO-ArchITech/projects/1) · [Milestones](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/milestones) · [Changelog](CHANGELOG.md) · [Verify your download](#verify-your-download)**

</div>

---

**Find every device on any number of networks at once, and see what each one is. Free, private and offline, in one EXE.**

Cameras, IP phones, printers, UPSes, HVAC controllers, card readers, NAS boxes, TVs, phones and PCs are named, typed and linked to their maker, with the reason the app decided. Then open them in Excel with one click.

Built on **[D.Orlo's Network Engine](https://github.com/DAVIDMO-ArchITech/DOrlos-Network-Engine)**, my open-source library that holds the discovery code and the MAC, device and port databases.

<div align="center">
<img src="docs/images/scan.png" alt="The scan page: 33 devices on two subnets, each typed and tagged, with the details panel open on a printer" width="900">
</div>

## At a glance

| | |
|---|---|
| 🌐 **Every network at once** | Any mix of ranges, CIDRs, wildcards and host names, scanned side by side. **My networks** adds every network this PC is on in one click, with a tab per network adapter. |
| 🔎 **What each thing is** | 29 device types, each with a confidence level and the reason. SNMP names the exact model on 14,513 products from 255 makers. |
| 🧾 **Shows its work** | **Why we think so** lists every clue behind a device type. **App.I.D.** tags what was checked and confirmed, with CONFLICT and CHECK in red. |
| 🧭 **Where is it?** | Switch, port and VLAN for every device, from the switches' own read-only SNMP tables and LLDP/CDP. |
| 👂 **Listens with nothing installed** | Hears LLDP, CDP, MikroTik and Ubiquiti announcements through Windows Packet Monitor. No driver, no SPAN port. |
| 🔔 **Catches newcomers** | **Recurring Scan** every 5 to 90 minutes, a **NEW** badge, a taskbar flash, and an IP conflict alarm when two MACs claim one address. |
| 🖨️ **Toner without a login** | Any printer brand: model, serial, page count and every toner and drum level, from the standard Printer MIB. |
| 📊 **Reports people read** | A PDF report you design on the page, an offline HTML report with charts and search, and a three-sheet Excel workbook. |
| 🏷️ **Who made it** | 59,850 MAC blocks from three sources merged into one, built in and updatable from the app. Private (randomized) MACs are spotted, never guessed. |
| 📴 **One EXE, offline, MIT** | Nothing to install, nothing leaves your PC, no account. Settings in the registry or one portable file. |

<img src="docs/images/how-it-works.svg" alt="How a scan works: several networks at once, then find (ping, ARP, TCP knock, mDNS, UPnP, listening), ask (MAC maker, SNMP, Printer MIB, switch tables, web titles, greetings), decide (weighted votes into a type with confidence and a reason) and share (Excel, PDF, HTML, Word, CSV, JSON, XML)" width="100%">

<details open>
<summary><b>Also in the box</b></summary>
<br>

<table>
<tr>
<td width="33%" valign="top">

**Works with what you already use**
- Imports Angry IP Scanner and Advanced IP Scanner reports, or any CSV with an IP column, and merges them into one view
- A command line for scripted scans and exports
- Your own "Open with" commands with `{ip}` `{name}` `{mac}` `{port}`

</td>
<td width="33%" valign="top">

**Remembers devices**
- Device history matches by MAC, then serial, then name, so a phone with a random MAC is still recognized
- Missing devices are listed
- Comments are kept per device

</td>
<td width="33%" valign="top">

**Scans that behave**
- Scan agents and CPU cores you can set
- Limits on pings and ARP in flight, so busy Wi-Fi never drops replies
- Pause, resume, or rescan only the selected devices

</td>
</tr>
<tr>
<td valign="top">

**Does things with devices**
- Browser, Explorer, Remote Desktop, SSH, Telnet, FTP, Radmin and VNC, only where they apply
- Wake-on-LAN, remote restart and shutdown
- Continuous ping and trace route

</td>
<td valign="top">

**Asks without a login**
- UPnP, mDNS, NetBIOS, web titles, certificates and service greetings
- Hue, Shelly, QNAP, HPE iLO, Redfish, UniFi, VMware and NUT UPS servers name themselves
- SNMP v3 passwords kept encrypted for your Windows user

</td>
<td valign="top">

**On the way** ([board](https://github.com/users/DAVIDMO-ArchITech/projects/1))
- VLANs seen on a trunk port
- Compare two saved scans
- Cisco details over SSH
- Signed releases

</td>
</tr>
</table>

</details>

## Why this exists

Most free network scanners give you a list of IP addresses, MAC addresses and, if you're lucky, a maker. Then you walk around the office trying to work out which "unknown device" is the camera in the lobby, which is the UPS and which is the card reader on the back door. Scanning several subnets usually means several scans, and the maker lookup often comes back blank.

This app answers the question you actually have: **what is on my network, and what is each thing?** It scans every network you give it at the same time, names each device's type with the reason it decided, and works completely offline. It's free and open source, so you can read exactly what it does. That matters when fake download sites for popular scanners have been used to spread malware.

It replaces **D.Orlo's Multi-Net Inventory**, an earlier app that could only compare reports from other scanners. Importing and comparing those reports is now built in here, alongside live scanning.

> **Honest note:** Nmap is still the tool for deep, scriptable security scanning, and Fing for scanning from a phone. This app aims to give you the fastest *readable* inventory on Windows.

<img src="docs/images/why.svg" alt="Why we think so: 10.20.0.41, cam-parking. Its MAC is Hikvision, its web page title is Hikvision Web Client, ports 554 and 8000 are open, it sits on core-sw1 port Gi1/0/41 in VLAN 40, and TTL 64 says embedded Linux. Verdict: Security Camera, high confidence, because the web page title mentions Hikvision" width="100%">

## Screenshots

<table>
<tr>
<td width="50%"><img src="docs/images/filter-cameras.png" alt="Device Categories menu, filtered to security cameras"><br><sub><b>Device Categories</b>: tick the cameras, phones, printers and so on, with counts. <b>NEW</b> marks devices never seen before.</sub></td>
<td width="50%"><img src="docs/images/custom-filters.png" alt="Custom Filters"><br><sub><b>Custom Filters</b> on any column: show only or don't show, all must match. Part of a word is enough, in any order: "cam park" finds cam-parking.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/images/app-id.png" alt="App Intelligence Detection tags and Why we think so"><br><sub><b>App Intelligence Detection (App.I.D.)</b>: tags for what each device runs and how it's connected, with CONFLICT and CHECK in red. <b>Why we think so</b> lists the evidence behind every device type.</sub></td>
<td width="50%"><img src="docs/images/recurring-scan.png" alt="Enable Recurring Scan"><br><sub><b>Enable Recurring Scan</b> scans again every 5 to 90 minutes while you work on a device. <b>New Since Scan</b> and the <b>NEW</b> badge catch anything that joins, and the taskbar flashes if the app is in the background.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/images/switchport-vlan.png" alt="Switch port and VLAN in the details panel"><br><sub><b>Where is it?</b> Turn on read-only SNMP on your smart switches and each device shows its switch, port and VLAN, read from the switches' MAC address tables. VLAN IDs also come from tagged frames.</sub></td>
<td width="50%"><img src="docs/images/printer-supplies.png" alt="Printer supplies in the details panel"><br><sub><b>Printers of any brand</b> answer the standard Printer MIB: model, serial, page count and every toner and drum level. No login needed.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/images/context-menu.png" alt="Right-click menu"><br><sub><b>Right-click any device</b> to open it in a browser, ping it, wake it up, rescan, copy, comment or restart it remotely.</sub></td>
<td width="50%"><img src="docs/images/export-options.png" alt="Export Options"><br><sub><b>Export Options</b>: Plain Text, Spreadsheet and Reports side by side. Tick as many formats as you like; the <b>Data Output Selection Tool</b> picks the columns.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/images/html-report.png" alt="The HTML report"><br><sub><b>HTML report</b>: one offline page with gauges, device mix, ping and top-results charts, and a searchable, sortable inventory of the columns you picked.</sub></td>
<td width="50%"><img src="docs/images/column-picker.png" alt="Column picker"><br><sub><b>Pick the columns</b> for CSV, Excel, Word, HTML, TSV and XML: Default, All or None, and your choice is remembered.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/images/lookup.png" alt="MAC lookup"><br><sub><b>MAC lookup</b>: paste any number of MACs in any format, or search makers by name. No internet needed.</sub></td>
<td width="50%"><img src="docs/images/device-history.png" alt="Device history and Wake-on-LAN"><br><sub><b>Device history</b> (turn it on in Settings): every device ever seen, when it was first and last seen, and which ones went missing. Wake-on-LAN by MAC is on the same page.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/images/report-designer.png" alt="Report Creator"><br><sub><b>Report Creator</b>: click anything on the PDF page to edit it, drag widgets onto the page (they make room), pick the Modern or Classic look, and build it from the live scan or a saved one. <b>Export Now</b> saves the PDF.</sub></td>
<td width="50%"><img src="docs/images/find-devices.png" alt="Find devices card"><br><sub><b>Find devices</b> without a full scan: neighbor table, ARP sweep, listening (LLDP/CDP) and one-address SNMP identify.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/images/settings.png" alt="Settings"><br><sub><b>Every option</b>: profiles, scan agents, CPU cores, ping/ARP limits, ports, identity checks and your own "Open with" commands.</sub></td>
<td width="50%"><img src="docs/images/light-theme.png" alt="Light theme"><br><sub><b>Light, a deep near-black dark</b>, or match Windows.</sub></td>
</tr>
</table>

<img src="docs/images/report-pages.png" alt="The Standard PDF report: page one with the counts, device mix and review notes; open ports across the network; settings to review; and the device list" width="900">

<sub>The Standard PDF report in the Modern look: page one with the counts, device mix and review notes; open ports across the network; settings to review with printer supplies; and the device list, nine devices a page.</sub>

**Shortcuts:** `F5` scan · `Esc` stop · `Ctrl+F` search · `Ctrl+Shift+E` Workbook Export (opens in Excel, no Save dialog) · `Ctrl+E` Export Options · `Ctrl+P` Report Creator · `Ctrl+S` / `Ctrl+O` save / open a scan · `Ctrl+L` MAC lookup · `Ctrl+C` copy the selected IPs · double-click a device to open it.

## Download and run

1. Go to **[Releases](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/releases/latest)** and download **`DOrlos-Multi-Net-Scanner-…-win-x64.exe`**. A `.zip` of the same file is also there.
2. [Verify your download](#verify-your-download), then double-click the executable. There's nothing to install, and .NET is built in.
3. Click **My networks** (or type your own ranges) and press **Scan** (`F5`).
4. Pick **Device Categories** to see just the cameras, printers or phones, or press **Workbook Export** to open them in Excel.

Want to look around first? **Help → Open the demo office network** loads a 33-device office without scanning anything.

### Verify your download

Download from [GitHub Releases](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/releases). In PowerShell, run this from the download folder, substituting the exact filename you downloaded.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath '.\DOrlos-Multi-Net-Scanner-v1.0.1-win-x64.exe'
```

Compare the full hash with the matching filename in that version's release notes. The ZIP and EXE have different hashes. A match confirms that the file matches the published asset. If the hash differs or your security software detects a threat, stop and investigate before running it.

**Windows SmartScreen** may warn about the unsigned build. Once the hash matches, click **More info → Run anyway**. On a work PC, follow your organization's software approval process first. You can also [build it yourself](#building-from-source). [Follow signing and Microsoft review work](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/milestone/1).

**Requirements:** Windows 10 (version 2004 or later) or Windows 11, 64-bit.

## What it does

Every feature, in detail. Click a heading to open it.

<details>
<summary><b>🌐 Scans many networks at once</b></summary>

- Type any mix of targets, one per line: `192.168.1.0/24`, `10.0.0.1-10.0.3.254`, `172.16.5.*`, `192.168.1.10-50`, `10.1.0.0 255.255.0.0`, or host names. All of them are scanned **at the same time**, with addresses dealt out across ranges, so one slow subnet doesn't hold up the others.
- **My networks** adds every network this PC is connected to in one click. **Favorites** saves lists you scan often.
- **Scan plan tabs, one per network adapter.** The first tab is named after the adapter with your default route, with an icon for wired, Wi-Fi or virtual. **+** opens the Interface Selector: pick an adapter and a new tab opens for it. Long adapter names show as *Interface Wired*, *Interface WiFi* or *Interface Virtual*.
- **Enable Recurring Scan** scans again every 5 to 90 minutes (Scanned Time Interval) while you work on something, with a countdown in the status bar.
- **Scan agents** sets how many addresses are worked on at once (default: 32 per CPU core, from 64 to 512). **CPU cores** limits the scan to some of your cores. Built-in limits on pings and ARP requests in flight stop busy Wi-Fi from dropping replies, so turning agents up never loses devices.
- Pause and resume, stop, or rescan only the selected devices.

</details>

<details>
<summary><b>📡 Finds devices other scanners miss</b></summary>

- **Ping**, plus a **TCP knock** on common ports for devices that block ping.
- **ARP**, read straight from Windows' neighbor table, so devices on your own network are found even when they ignore ping (many phones, IoT gadgets and TVs do).
- **A second chance to answer ping:** a device found by ARP, TCP or mDNS that misses the first ping (phones and TVs doze on Wi-Fi) gets up to three more, 2 seconds each, alongside the port scan.

</details>

<details>
<summary><b>🔎 Identifies what each device is</b></summary>

Each device gets a type, a confidence level (High/Medium/Low) and the reason, for example "SNMP description mentions APC" or "Default gateway of this network". The clues are:

- **The device's own description:** UPnP model and maker, SNMP system name/description/location, web page titles, `Server` headers, login realms and HTTPS certificate names.
- **Its names:** DNS, Windows/NetBIOS name, workgroup and **logged-on user**, and Bonjour/mDNS.
- **Its open ports and service greetings:** SSH, FTP, SMTP, Telnet, POP, IMAP, MySQL and VNC banners.
- **Its MAC maker,** from the built-in database (below), plus TTL and randomized "private" Wi-Fi addresses.
- **SNMP v1, v2c and v3**, matched against the shared device database of 14,513 exact models from 255 makers, so many devices get their **exact model**. v3 passwords are stored encrypted for your Windows user (DPAPI), and communities and passwords are never written to scan files or reports.
- **Printers and copiers** through the standard Printer MIB: maker, model, serial and supply levels for Brother, Canon, HP, Lexmark, Ricoh, Kyocera, Xerox, Toshiba, Samsung and others.
- **What the device tells anyone who asks, with no login:** Philips Hue bridges, Shelly relays, QNAP NAS boxes, HPE iLO, Redfish server controllers, UniFi controllers, VMware hosts and NUT UPS servers.
- **Listening during the scan:** devices that announce themselves (LLDP, CDP, MikroTik and Ubiquiti discovery) are heard and named as the scan runs.
- **The machine decides the type, not the software on it.** Services and apps a computer can run (a web server such as IIS, a database, mail, Plex, Home Assistant, AirPlay) count for very little, so a laptop running IIS or MySQL stays a PC. Server needs evidence about the machine itself: Windows Server, server hardware, domain controller roles or server names.

The 29 device types (plus Unknown) are Router, Firewall, Switch/AP, PC, Server, Phone, Printer, **Security Camera, NVR, IP Phone, UPS, HVAC/Building Automation, Access Control/Card Reader**, Smart Device/IoT, Smart Speaker, TV/Media, Game Console, NAS, Virtual Machine, Hypervisor, Server Management (iDRAC/iLO/IPMI), Single-Board Computer, Industrial/PLC, AV/Conferencing, Point of Sale, Medical, Wearable, Vehicle/EV charger, and This PC.

</details>

<details>
<summary><b>📋 Shows everything it found</b></summary>

- Columns for IP, name, type, MAC, maker, model, ping, TTL, OS guess, open and filtered ports, services, web pages, shared folders, workgroup, user, subnet, switch port, VLAN and how each device was found. **Toggle Columns** shows or hides any of them.
- **App Intelligence Detection (App.I.D.)** tags what the scan checked and confirmed: GATEWAY OK, SNMP OK, SWITCHPORT OK, LLDP/CDP OK and +PORTS OK, plus CONFLICT and CHECK warnings in red. The column is only as wide as its tags.
- **Device Categories** filters to just the cameras, phones or printers, with counts. **Custom Filters** work on any column (show only, or don't show; all must match; part of a word, in any order). Plus Live / Open ports / Web pages / Shared folders / All addresses / New Since Scan, and search across every field.
- A details panel shows each device's full report, with buttons for the actions it supports.

</details>

<details>
<summary><b>🛠️ Does things with devices</b></summary>

- **Open with:** web browser (HTTP/HTTPS), shared folders in Explorer, Remote Desktop, SSH, Telnet, FTP, Radmin, VNC, continuous ping and trace route. Only the ones that apply are shown, and you can add your own with `{ip}` `{name}` `{mac}` `{port}` placeholders.
- **Wake-on-LAN**, **remote restart/shutdown** (Windows PCs where you're an admin), copy, and comments that are remembered per device.
- **Device history** (off by default; the app tells you the file it will create first). Devices are matched across scans by MAC, then serial number, then name, so a laptop that changed network card or a phone with a random MAC is still recognized. New devices are flagged **NEW**, and devices that stop answering are listed as **missing**.
- **Doorbell:** when a scan finds a device never seen before and the app is in the background, the taskbar button flashes and Windows chimes once.
- **IP conflict alarm:** if two MACs answer for one address during a scan, the device gets a **CONFLICT** badge.
- **Where is it?** puts together the switch port a device is plugged into (from the switches' own read-only SNMP tables), where that switch says it lives, and LLDP/CDP announcements.

</details>

<details>
<summary><b>📊 Exports and saves</b></summary>

- **Report Creator for PDF reports:** the preview is the editor. Click the logo, the product name, a heading or a chart on the page and its options (text, font, size, colour, alignment) appear on the left. Double-click text to type straight into the page. Drag widgets onto the page: pie, bar graph, level bars, gauges, headline numbers, address map, device table, review notes, open ports spread, most open ports, heading, text and page break. Drop one beside a block to share the row; the text moves out of the way. Bar graphs can show values every device has, such as ping time or open ports, drawn to scale. It has undo and redo, zoom, four built-in designs (the **Standard report** by default, in the Modern look: a navy band on page one, open ports across the network, settings to review, and a device list nine devices a page with links between them) or your own, in the Modern or Classic look, your logo and product name on the cover, and Letter or A4. Designs are shared as `.mnreport` files.
- **Report Creator, from any scan:** work from the live scan or pick a saved `.mnscan` (it warns first that loading replaces the current results). Designs can be made and saved with no scan at all. **Export Now** saves the report as PDF, Word or HTML, one or several at once.
- **Export Options, in three columns:** **Plain Text** (plain text, raw text, IP list, IP:port list), **Spreadsheet** (Excel, CSV, TSV, JSON, XML) and **Reports** (PDF, Word, HTML). Tick as many formats as you like. The **Data Output Selection Tool** picks the columns (Default, All or None, remembered between sessions), **Load a Saved Report Template…** switches the PDF design, and **Edit this Report Now** opens the Report Creator.
- **HTML report:** one self-contained page that opens in any browser, offline. It has gauges, Device mix, Ping response and Top results charts that follow the filters, and a device inventory of the columns you picked, with search, subnet, type, status and findings filters. Click a device for every field. Drop a scanner CSV on the page to load it instead.
- **Excel workbook (.xlsx)**: **File → Workbook Export** (`Ctrl+Shift+E`) opens the results straight in Excel, with no Save dialog, or export to a file. It has three sheets: **Devices** (every column, bold frozen header, filter buttons, real numbers for ping and TTL, NEW devices highlighted), **Summary** (counts by device type, maker and subnet) and **Open ports** (one row per device and port, ready for a pivot table).
- Save a whole scan (`.mnscan`) and open it later.
- **Import reports from Angry IP Scanner and Advanced IP Scanner** (CSV, TXT or XML), or any CSV with an IP column. Devices already found gain whatever the report adds, the rest are added, and everything is re-identified. If a report saw a different MAC at an IP, the details panel says so.
- **Help → Open the demo office network** shows a 33-device office, so you can try every feature without scanning.

</details>

<details>
<summary><b>⌨️ Command line too</b></summary>

```
MultiNetScanner.exe --scan "192.168.1.0/24, 10.0.0.0/24" --out scan.xlsx
MultiNetScanner.exe --scan auto --profile deep --out report.html
MultiNetScanner.exe --lookup 00:1A:2B:3C:4D:5E
MultiNetScanner.exe --update-mac-db
MultiNetScanner.exe --help
```

</details>

### Ports and device identification

A port suggests a service. The computer managing a UPS may be a separate device.

| APC / Schneider Electric example | What the port means |
| --- | --- |
| TCP 502 | Modbus TCP on supported UPS models when enabled. The Deep profile includes this port. Many other products use Modbus too. |
| TCP 3052 and 6547 | PowerChute Network Shutdown web interface on the software host. This host may be a server rather than a UPS. |
| TCP 80 or 443 | PowerChute registers with the UPS Network Management Card over HTTP or HTTPS by default. These web ports alone do not identify APC hardware. |
| UDP 3052 | The card sends notifications to registered PowerChute agents. With no registered clients, the card sends no such packets. Their absence cannot rule out a UPS. |

The PowerChute entries are reference information. The scanner does not currently identify PowerChute from these ports. See Schneider Electric's [PowerChute port reference](https://www.se.com/us/en/faqs/FA373363/) and [Easy UPS network card guide](https://download.se.com/files?p_Doc_Ref=SPD_CCON-NMC3UG_EN&p_File_Name=990-91545G-EN.pdf&p_enDocType=User+guide#page=50).

## How it compares

<img src="docs/images/speed.svg" alt="Time to scan the same /24 with 18 devices: Multi-Net Scanner 12 to 14 seconds, Angry IP Scanner 31 seconds, Advanced IP Scanner 74 seconds" width="100%">

The same /24 home network (18 devices: router, printer, PC, laptops, phones, Roku TVs, a VoIP adapter and IoT gadgets), scanned from the same Wi-Fi laptop:

| | **Multi-Net Scanner** | Advanced IP Scanner 2.5 | Angry IP Scanner 3.12 |
|---|---|---|---|
| Time (default settings) | **12–14 s** (Fast profile: 7 s) | 74 s | 31 s (97 s with every fetcher on) |
| Devices found | **18 of 18** | 17 of 18 | 18 of 18 |
| Device **type** for each device | **17 of 18, with confidence and reason** | No | No |
| PDF report you can design | **Yes: charts, logo, address map** | No | No |
| Interactive HTML report | **Yes: charts, filters, search, offline** | Static table | No |
| Maker shown | **13 of 13 real MACs** (the other 5 flagged as phones' private addresses) | 6 of 17 | 13 of 18 |
| MAC database | **59,850 blocks, 3 sources merged, offline, updatable in-app** | Built in | Built in |
| Several subnets in one scan | **Yes, scanned side by side** | Yes (a list of ranges) | One range per scan (or an IP list file) |
| Adjustable scan agents / CPU cores | **Yes / Yes** | No / No | Max threads / No |
| Finds devices that ignore ping | ARP + TCP knock | ARP | ARP + UDP/TCP probes |
| SNMP, UPnP, mDNS, web titles, certificates, banners | **All** | Some | Some (web detect, NetBIOS) |
| Shared folders / logged-on user | Yes / Yes | Yes / Yes | No / via NetBIOS info |
| NEW devices / missing devices | **Yes** | No | No |
| Wake-on-LAN / remote shutdown / "open with" | Yes / Yes / Yes | Yes / Yes / Yes | No / No / Yes |
| Exports | **PDF report, Word, Excel .xlsx (3 sheets)**, CSV, TSV, HTML, JSON, XML, TXT, IP list, IP:port list | CSV, HTML, XML | CSV, TXT, XML, IP:port |
| Imports the other two's reports | **Yes, merged into one view** | No | No |
| Command line | Yes | Yes | Yes |
| Free / open source | **Yes / MIT** | Free / closed | Yes / GPL-2.0 |

Timings will vary with your network.

## The MAC database

The maker of every device comes from a database **built into the app**, so no internet is needed. It merges the three big public sources into one:

| Source | What it adds |
|---|---|
| **IEEE Registration Authority** (MA-L, MA-M, MA-S, IAB, CID) | The official registry: full legal names, countries, and the small 28- and 36-bit blocks most lookups miss |
| **runZero mac-tracker** | Every IEEE add, change and delete since about 1998, so withdrawn blocks keep their last owner |
| **Wireshark manuf** | Extra blocks and the community's short names |

Each block also carries a **device type** where the maker tells you (Hikvision → Security Camera, Polycom → IP Phone, APC → UPS, HID → Card Reader, and so on). Names are tidied: `TP-LINK TECHNOLOGIES CO.,LTD.` becomes `TP-Link`.

- **59,850 blocks in 706 KB.** It's Brotli-compressed and indexed with three hash tables (24-, 28- and 36-bit prefixes), and the longest match wins.
- **Loads in about 80 ms. A lookup takes about 0.2 microseconds.** A SHA-256 of the database is shown in Lookup and About.
- **MAC lookup** page: paste any number of MACs in any format, or search by maker name.
- **Update from the internet** downloads the latest lists and rebuilds the database, with no app update needed. It asks first, because the result is one more file to keep with the app. **Use the built-in copy** switches back.

The MAC database, the SNMP device database, the port database and the port lists all live in **[D.Orlo's Network Engine](https://github.com/DAVIDMO-ArchITech/DOrlos-Network-Engine)**, an open-source library shared with my other network apps. The engine holds the knowledge; this app decides how to use it.

## Where settings are kept

You choose, in **Settings**:

- **Windows Registry** (default), for your Windows user. Device history, if turned on, is one file in `%APPDATA%\DOrlosMultiNetScanner`.
- **One file beside the app:** `DOrlos_NetScan_Settings.json`. It's portable: copy the app folder and your settings come along. Device history, if on, is `DOrlos_NetScan_Device_History.json` in the same folder.

Switching between the two carries SNMP user names over but never passwords. A downloaded MAC database is one more file, `DOrlos_MAC_Database_<date>.db`, and the app asks before it creates it. Files are matched by the start of their name, and the newest one is used.

If a file the app made goes missing, it says which one and lets you browse for it or carry on with blank settings (or the built-in database):

<img src="docs/images/missing-file.png" alt="A file is missing: browse for the file, or continue with blank settings" width="480">

## Privacy

Nothing leaves your PC. There's no telemetry and no account. The internet is only used if you press **Update from the internet** on the MAC lookup page (or run `--update-mac-db`). Settings are kept in the registry or one file beside the app (see [Where settings are kept](#where-settings-are-kept)), and nothing about your network is stored unless you turn device history on.

Only scan networks you own or have permission to scan.

## FAQ

<details>
<summary><b>Why does a device show "Private address (randomized by the device)"?</b></summary>

Phones and some laptops use a made-up MAC address on each Wi-Fi network for privacy, so there's no maker to look up. The app still recognizes most of them as phones.

</details>

<details>
<summary><b>Why are some devices found but with few details?</b></summary>

Many devices answer only to ARP or one port. Try the **Deep** profile, which pings 3 times, checks 141 ports and waits longer.

</details>

<details>
<summary><b>Why don't I see MAC addresses for other subnets?</b></summary>

MAC addresses only travel within one network. For devices behind a router, the app uses names, ports and the device's own description instead.

</details>

<details>
<summary><b>Remote shutdown says "Access is denied."</b></summary>

It needs admin rights on the target PC and Windows file sharing reachable (port 445).

</details>

## Building from source

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) (or Visual Studio 2026 with the .NET desktop workload). The scanner builds against [D.Orlo's Network Engine](https://github.com/DAVIDMO-ArchITech/DOrlos-Network-Engine), so clone both into the same folder:

```powershell
git clone https://github.com/DAVIDMO-ArchITech/DOrlos-Network-Engine.git
git clone https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner.git
cd DOrlos-Multi-Net-Scanner
dotnet build src/App
dotnet run --project src/App
.\publish.ps1                                    # the single-file release .exe and .zip
dotnet run --project ../DOrlos-Network-Engine/tools/OuiBuilder         # rebuild the built-in MAC database
dotnet run --project ../DOrlos-Network-Engine/tools/ReferenceBuilder   # rebuild the SNMP device database
```

Want to help? See [CONTRIBUTING.md](CONTRIBUTING.md).

## Help and support

This is a one-person project, kept simple on purpose:

| I want to… | Go here |
|---|---|
| Ask a question or get help | 💬 [Discussions → Q&A](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/discussions/categories/q-a) |
| Report a bug | 🐞 [Open a bug report](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/new?template=bug_report.yml) |
| Suggest a feature | 💡 [Discussions → Ideas](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/discussions/categories/ideas) |
| Share how you use it | 🙌 [Discussions → Show and tell](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/discussions/categories/show-and-tell) |
| Report a security problem | 🔐 [SECURITY.md](SECURITY.md) |
| See what changed | 📝 [CHANGELOG](CHANGELOG.md) · [Announcements](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/discussions/categories/announcements) |

Please don't post real IP addresses, MAC addresses or device names from a network you manage. Export from the demo network, or change the details. See [SUPPORT.md](SUPPORT.md) for tips.

## Roadmap

[Follow the project board](https://github.com/users/DAVIDMO-ArchITech/projects/1) to see what's planned, in progress and done. [Milestones](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/milestones) show completion by area. Check [Releases](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/releases) for what's available to download.

**First priority — [Windows release trust](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/milestone/1)**

I want IT teams to be able to verify who published the scanner before running it on a client network. The plan is to [verify publisher identity](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/1), [sign and timestamp releases](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/2) and [request Microsoft review of incorrect detections](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/3). [SmartScreen reputation](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation) can still trigger warnings on newly signed builds.

I want to keep the scanner small enough to take on a service call. The Windows build should stay portable, and the demo office should let you try new features without touching a live network.

### Next feature — [Excel Export Designer](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/29)

This is the first reporting feature planned after Windows release trust. Turning columns on and off is already in: the **Data Output Selection Tool** in Export Options sets the columns for every export, Excel included, and remembers them. Still to come: a preview of a sample workbook, and [dragging columns into order](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/50). The exported sheet will follow the layout you see in the preview.

### Planned work

[Track device inventory and reporting](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/milestone/2)

- [ ] **[Wireshark well-known addresses (WKA)](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/28).** Show special uses such as HSRP and VRRP virtual MAC addresses alongside manufacturer results in offline lookups and Excel reports. A virtual gateway address can be shared by several routers.
- [ ] **[Cisco device parsing over SSH](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/5).** Bring the Cisco parser I wrote in 2023 into the scanner. Start with read-only output, handle login banners and unusual interface names and speeds, and carry the parsed details through to Excel.
- [ ] **[More vendors](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/6).** Add parsers for other network devices with SSH access. Publish a list of tested models and software versions so you can see what the scanner understands.
- [ ] **[Linux and macOS](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/milestone/3).** Once the main Windows features are in place, bring the scanner to both platforms. I'm considering Qt and Avalonia UI.
- [ ] **Review service labels across device families.** Start with [APC power management](#ports-and-device-identification). Evaluate card model information alongside evidence of PowerChute communication, including the case where no client is registered. Check vendor documentation for each product, distinguish TCP from UDP and separate management software from physical hardware. Flag ambiguous matches.

### Ideas I'm exploring

- **An interactive SSH console.** Review device output alongside the parsed results. Sending configuration changes would be a separate, explicit action, never part of an inventory scan.
- **Optional Windows server details.** I plan to build a separate server monitoring app and reuse parts of it here. If a device looks like a Windows server, you could select it, confirm its identity and request more details. I'm exploring Windows-managed credential storage for that step. A device classification alone would never trigger a sign-in.

### Other ideas

Ideas being considered (vote or suggest in [Ideas](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/discussions/categories/ideas)):

- [ ] Choose which network adapter to scan from (done: scan plan tabs, one per adapter, with the Interface Selector), and filter results by adapter (wired, Wi-Fi, VPN)
- [x] [Inventory filters that combine a brand with a product](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/8), such as Dell + iDRAC or HPE + iLO (done: Custom Filters, all must match)
- [ ] Attach a photo or screenshot to a device
- [ ] [Compare two saved scans side by side](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/7)
- [ ] Scheduled scans with a report of new and missing devices (Recurring Scan is in; the report is next)
- [ ] [See the VLANs on a trunk port](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/51) (in progress: tagged VLAN IDs and a VLAN column are in)
- [ ] IPv6 neighbor discovery

## License

[MIT](LICENSE). The MAC data comes from the IEEE, Wireshark and runZero's mac-tracker; see [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES.md).

Product names are trademarks of their owners and are mentioned only for comparison. This project is not affiliated with any of them.
