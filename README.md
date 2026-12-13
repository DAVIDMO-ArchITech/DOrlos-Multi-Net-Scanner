<div align="center">

<img src="docs/images/icon.png" width="112" alt="D.Orlo's Multi-Net Scanner icon">

# D.Orlo's Multi-Net Scanner

**Find every device on any number of networks at once, and see what each one is. Free, private and offline.**

Cameras, IP phones, printers, UPSes, HVAC controllers, card readers, NAS boxes, TVs, phones and PCs are named, typed and linked to their maker. Then open them in Excel with one click.

[![Download](https://img.shields.io/badge/Download-Windows%20x64-0E7490?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/releases/latest)

[![Latest release](https://img.shields.io/github/v/release/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner?color=06B6D4)](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/total?color=19A979)](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-6A717B)](LICENSE)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![MAC database](https://img.shields.io/badge/MAC%20database-59%2C678%20blocks-2563EB)

<br>

<img src="docs/images/scan.png" alt="The scan page: 33 devices on two subnets, typed, grouped by chips, with the details panel open" width="900">

<sub>All screenshots show a made-up office network. Open it yourself from <b>Help → Open the demo office network</b>.</sub>

</div>

## Screenshots

<table>
<tr>
<td width="50%"><img src="docs/images/filter-cameras.png" alt="Filtered to security cameras"><br><sub><b>One click per device type</b>: the chips filter to just the cameras, phones, printers and so on. <b>NEW</b> marks devices never seen before.</sub></td>
<td width="50%"><img src="docs/images/context-menu.png" alt="Right-click menu"><br><sub><b>Right-click any device</b> to open it in a browser, ping it, wake it up, rescan, copy, comment or restart it remotely.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/images/lookup.png" alt="MAC lookup"><br><sub><b>MAC lookup</b>: paste any number of MACs in any format, or search makers by name. No internet needed.</sub></td>
<td width="50%"><img src="docs/images/device-history.png" alt="Device history and Wake-on-LAN"><br><sub><b>Device history</b>: every device ever seen, when it was first and last seen, and Wake-on-LAN by MAC.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/images/settings.png" alt="Settings"><br><sub><b>Every option</b>: profiles, scan agents, CPU cores, ping/ARP limits, ports, identity checks and your own "Open with" commands.</sub></td>
<td width="50%"><img src="docs/images/light-theme.png" alt="Light theme"><br><sub><b>Light, dark</b> or match Windows.</sub></td>
</tr>
</table>

**Shortcuts:** `F5` scan · `Esc` stop · `Ctrl+F` search · `Ctrl+Shift+E` open in Excel · `Ctrl+E` export · `Ctrl+S` / `Ctrl+O` save / open a scan · `Ctrl+L` MAC lookup · `Ctrl+C` copy the selected IPs · double-click a device to open it.

## Download

Get `DOrlos-Multi-Net-Scanner-v1.0.0-win-x64.exe` from **[Releases](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/releases/latest)**. It's one file and doesn't need installing or .NET. It runs on Windows 10 and 11 (64-bit).

Windows SmartScreen may warn the first time, because the app isn't code-signed. Click **More info → Run anyway**.

## What it does

**Scans many networks at once**
- Type any mix of targets, one per line: `192.168.1.0/24`, `10.0.0.1-10.0.3.254`, `172.16.5.*`, `192.168.1.10-50`, `10.1.0.0 255.255.0.0`, or host names. All of them are scanned **at the same time**, with addresses dealt out across ranges, so one slow subnet doesn't hold up the others.
- **My networks** adds every network this PC is connected to in one click. **Favorites** saves lists you scan often.
- **Scan agents** sets how many addresses are worked on at once (default: 32 per CPU core, from 64 to 512). **CPU cores** limits the scan to some of your cores. Built-in limits on pings and ARP requests in flight stop busy Wi-Fi from dropping replies, so turning agents up never loses devices.
- Pause and resume, stop, or rescan only the selected devices.

**Finds devices other scanners miss**
- **Ping**, plus a **TCP knock** on common ports for devices that block ping.
- **ARP**, read straight from Windows' neighbor table, so devices on your own network are found even when they ignore ping (many phones, IoT gadgets and TVs do).

**Identifies what each device is.** Each device gets a type, a confidence level (High/Medium/Low) and the reason, for example "SNMP description mentions APC" or "Default gateway of this network". The clues are:
- **The device's own description:** UPnP model and maker, SNMP system name/description/location, web page titles, `Server` headers, login realms and HTTPS certificate names.
- **Its names:** DNS, Windows/NetBIOS name, workgroup and **logged-on user**, and Bonjour/mDNS.
- **Its open ports and service greetings:** SSH, FTP, SMTP, Telnet, POP, IMAP, MySQL and VNC banners.
- **Its MAC maker,** from the built-in database (below), plus TTL and randomized "private" Wi-Fi addresses.

The 30 device types include Router, Firewall, Switch/AP, PC, Server, Phone, Printer, **Security Camera, NVR, IP Phone, UPS, HVAC/Building Automation, Access Control/Card Reader**, Smart Device/IoT, Smart Speaker, TV/Media, Game Console, NAS, Virtual Machine, Hypervisor, Server Management (iDRAC/iLO/IPMI), Single-Board Computer, Industrial/PLC, AV/Conferencing, Point of Sale, Medical, Wearable, Vehicle/EV charger, and This PC.

**Shows everything it found**
- Columns for IP, name, type, MAC, maker, model, ping, TTL, OS guess, open and filtered ports, services, web pages, shared folders, workgroup, user, subnet and how each device was found. Show or hide any column.
- **Type chips** filter to just the cameras, phones or printers, with counts. Filters for Live / New / Open ports / Web pages / Shared folders / All addresses, and search across every field.
- A details panel shows each device's full report, with buttons for the actions it supports.

**Does things with devices**
- **Open with:** web browser (HTTP/HTTPS), shared folders in Explorer, Remote Desktop, SSH, Telnet, FTP, Radmin, VNC, continuous ping and trace route. Only the ones that apply are shown, and you can add your own with `{ip}` `{name}` `{mac}` `{port}` placeholders.
- **Wake-on-LAN**, **remote restart/shutdown** (Windows PCs where you're an admin), copy, and comments that are remembered per device.
- **Device history:** every device ever seen is remembered (on this PC only). New devices are flagged **NEW**, and devices that stop answering are listed as **missing**.

**Exports and saves**
- **Excel workbook (.xlsx)**: press **Open in Excel** and the results open straight in Excel, with no Save dialog, or export to a file. It has three sheets: **Devices** (every column, bold frozen header, filter buttons, real numbers for ping and TTL, NEW devices highlighted), **Summary** (counts by device type, maker and subnet) and **Open ports** (one row per device and port, ready for a pivot table).
- Also CSV (Excel-safe), TSV, an **HTML report**, JSON, XML, text, IP list and IP:port list.
- Save a whole scan (`.mnscan`) and open it later.
- **Import reports from Angry IP Scanner and Advanced IP Scanner** (CSV, TXT or XML), or any CSV with an IP column. Devices already found gain whatever the report adds, the rest are added, and everything is re-identified. If a report saw a different MAC at an IP, the details panel says so.
- **Help → Open the demo office network** shows a made-up 33-device office, so you can try every feature without scanning.

**Command line too**
```
MultiNetScanner.exe --scan "192.168.1.0/24, 10.0.0.0/24" --out scan.xlsx
MultiNetScanner.exe --scan auto --profile deep --out report.html
MultiNetScanner.exe --lookup 00:1A:2B:3C:4D:5E
MultiNetScanner.exe --update-mac-db
MultiNetScanner.exe --help
```

## The MAC database

The maker of every device comes from a database **built into the app**, so no internet is needed. It merges the three big public sources into one:

| Source | What it adds |
|---|---|
| **IEEE Registration Authority** (MA-L, MA-M, MA-S, IAB, CID) | The official registry: full legal names, countries, and the small 28- and 36-bit blocks most lookups miss |
| **maclookup.app** | Clean spellings, and private listings flagged |
| **Wireshark manuf** | Extra blocks and the community's short names |

Each block also carries a **device type** where the maker tells you (Hikvision → Security Camera, Polycom → IP Phone, APC → UPS, HID → Card Reader, and so on). Names are tidied: `TP-LINK TECHNOLOGIES CO.,LTD.` becomes `TP-Link`.

- **59,678 blocks in 700 KB.** It's Brotli-compressed and indexed with three hash tables (24-, 28- and 36-bit prefixes), and the longest match wins.
- **Loads in about 80 ms. A lookup takes about 0.2 microseconds.** A SHA-256 of the database is shown in Lookup and About.
- **MAC lookup** page: paste any number of MACs in any format, or search by maker name.
- **Update from the internet** downloads the latest lists and rebuilds the database for your user, with no app update needed. **Use the built-in copy** switches back.


## How it compares

The same /24 home network (18 devices: router, printer, PC, laptops, phones, Roku TVs, a VoIP adapter and IoT gadgets), scanned from the same Wi-Fi laptop:

| | **Multi-Net Scanner** | Advanced IP Scanner 2.5 | Angry IP Scanner 3.12 |
|---|---|---|---|
| Time (default settings) | **12–14 s** (Fast profile: 7 s) | 74 s | 31 s (97 s with every fetcher on) |
| Devices found | **18 of 18** | 17 of 18 | 18 of 18 |
| Device **type** for each device | **17 of 18, with confidence and reason** | No | No |
| Maker shown | **13 of 13 real MACs** (the other 5 flagged as phones' private addresses) | 6 of 17 | 13 of 18 |
| MAC database | **59,678 blocks, 3 sources merged, offline, updatable in-app** | Built in | Built in |
| Several subnets in one scan | **Yes, scanned side by side** | Yes (a list of ranges) | One range per scan (or an IP list file) |
| Adjustable scan agents / CPU cores | **Yes / Yes** | No / No | Max threads / No |
| Finds devices that ignore ping | ARP + TCP knock | ARP | ARP + UDP/TCP probes |
| SNMP, UPnP, mDNS, web titles, certificates, banners | **All** | Some | Some (web detect, NetBIOS) |
| Shared folders / logged-on user | Yes / Yes | Yes / Yes | No / via NetBIOS info |
| NEW devices / missing devices | **Yes** | No | No |
| Wake-on-LAN / remote shutdown / "open with" | Yes / Yes / Yes | Yes / Yes / Yes | No / No / Yes |
| Exports | **Excel .xlsx (3 sheets)**, CSV, TSV, HTML, JSON, XML, TXT, IP lists | CSV, HTML, XML | CSV, TXT, XML, IP:port |
| Imports the other two's reports | **Yes, merged into one view** | No | No |
| Command line | Yes | Yes | Yes |
| Free / open source | **Yes / MIT** | Free / closed | Yes / GPL-2.0 |

Timings will vary with your network. Nmap remains the tool for deep, scriptable security scanning, and Fing for phones. This app's goal is the fastest *readable* inventory on Windows: what's on the network, what each thing is, and what you can do with it.

## Privacy

Nothing leaves your PC. There's no telemetry and no account. The internet is only used if you press **Update from the internet** on the MAC lookup page (or run `--update-mac-db`). Settings and device history are kept in `%APPDATA%\DOrlosMultiNetScanner`.

Only scan networks you own or have permission to scan.

## FAQ

**Why does a device show "Private address (randomized by the device)"?**
Phones and some laptops use a made-up MAC address on each Wi-Fi network for privacy, so there's no maker to look up. The app still recognizes most of them as phones.

**Why are some devices found but with few details?**
Many devices answer only to ARP or one port. Try the **Deep** profile, which pings 3 times, checks 141 ports and waits longer.

**Why don't I see MAC addresses for other subnets?**
MAC addresses only travel within one network. For devices behind a router, the app uses names, ports and the device's own description instead.

**Remote shutdown says "Access is denied."**
It needs admin rights on the target PC and Windows file sharing reachable (port 445).

## Building from source

Requires the .NET 11 SDK.

```
dotnet build src/App
dotnet run --project src/App
.\publish.ps1                                    # the single-file release .exe and .zip
dotnet run --project tools/OuiBuilder            # rebuild the built-in MAC database from the latest sources
```

## Help and feedback

- Questions: [Discussions → Q&A](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/discussions/categories/q-a)
- Bugs: [open a bug report](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/new/choose)
- Ideas: [Discussions → Ideas](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/discussions/categories/ideas)

## License

[MIT](LICENSE). The MAC data comes from the IEEE, Wireshark and maclookup.app; see [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES.md).
