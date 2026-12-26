# D.Orlo's Multi-Net Scanner: help, feature list and test status

Every feature and option in the app, what it does, and whether it passed its last test. This is also the bug list:
anything that fails is marked here until it's fixed.

- **Version tested:** 2.0.0
- **Last full test:** 2026-12-23: 129 features. 120 pass (2 of them fixed during the test), 9 partly tested (they would launch other programs, need admin rights or change your real settings), 0 failing. The engine's 106 unit tests pass too.
- **Since then:** 2.0.10 to 2.0.46 renamed and reworked the toolbar, export window, Report Creator and HTML report. Rows marked 🆕 describe the current app and are waiting for the next full test.
- **How it's tested:** an automated run drives the real app window off-screen (it never takes over the mouse or the
  screen), clicks through every feature and checks the result. Exports are opened and checked. Features that would
  change another device, such as Wake-on-LAN, remote shutdown, or launching other programs, are tested only up to the
  point where they would act, and say so.

**Status key:** ✅ Pass · ❌ Fail (bug, see note) · 🔧 Fixed during this test · ⚠️ Partly tested (see note) · ⏳ Not tested yet

---

## 1. Scan page: what to scan

| Feature | What it does | Status |
|---|---|---|
| Networks to scan box | Type what to scan, one per line or with commas: `192.168.1.0/24`, `10.0.0.1-200`, `172.16.*.*`, a host name. | ✅ two lines read as: 304 addresses in 2 ranges |
| My networks button | Lists the networks this PC is connected to; pick one to add it, or "Scan all my real networks". "Clear the list" empties the box. | ✅ 5 items: 192.168.1.0/24   Wi-Fi / 192.168.56.0/24   Ethernet 2 (virtual) / 172.23.64.0/20   vEthernet (WSL (Hyper-V firewall)) (virtual) / Scan all my real networks / Clear the list |
| Favorites button | Saves the current list as a named favorite, loads one back, or deletes one. | ✅ saved one and it's listed with Delete: Test favorite / Save this list as a favorite… / Delete a favorite / Test favorite |
| Profile (Fast, Standard, Deep, Custom) | How hard to look: Fast is quick ports and short waits; Deep checks 140+ ports and packet loss; Custom is your own settings. | ✅ switched Deep → Fast → Standard |
| Agents | How many addresses are worked on at once, spread over every CPU core. Pings and ARP stay within safe limits. | ✅ set to 64 and back |
| Scan (F5) | Starts the scan. Every subnet in the list is scanned at the same time. | ✅ scanned 127.0.0.1-40: 40 answered, Done. 40 live devices on 40 addresses in 4.5 s (9/s) |
| Pause / resume | Pauses the scan and picks it up again. | ✅ paused at 768 addresses; nothing more scanned for 1.5 s; resumed |
| Stop | Stops the scan and keeps what was found so far. | ✅ stopped part-way; the 780 found so far are kept |
| Start every scan plan tab with this one | When ticked, Scan starts every tab at once and Stop stops them all. Each tab keeps its own results. | ✅ Scan on the first tab started 2 tabs; Stop stopped them all |
| Enable Recurring Scan | Scans again every 5 to 90 minutes (Scanned Time Interval slider) while you work; the status bar counts down. Unticking stops it. | 🆕 changed in 2.0.x; not yet re-run in the full test |

## 2. Scan plan tabs

| Feature | What it does | Status |
|---|---|---|
| Tabs above the results | Each tab is a scan plan with its own networks, settings and results. | ✅ 2 tabs shown |
| First tab is named after the default adapter | The first tab takes the name of the adapter that carries the default route (Ethernet, Wi-Fi…), with an icon for wired, Wi-Fi or virtual. Rename it and your name stays. | ✅ new first tab → “Wi-Fi” (WiFi icon), default route Wi-Fi; renamed to “My office” it stays |
| Interface Selector (+ or Add a scan plan) | A plain list of this PC's adapters, each with its icon. Pick one and a new tab opens for that adapter, with no networks yet: type them in or use My networks. Click away to add nothing. | ✅ 3 adapters, each with an icon, nothing else; picked Wi-Fi → new tab “Wi-Fi”, no networks yet |
| Long adapter names are shortened | A name longer than 16 characters shows as Interface Wired, Interface WiFi or Interface Virtual, numbered (1, 2…) when more than one of a kind is shortened. Hover the tab for the full name and address. | 🔧 Ethernet, Interface Wired, Wi-Fi, Interface WiFi 2, Interface WiFi 1, Interface Virtual |
| Rename this scan plan | Gives the tab a new name. | ✅ renamed to “Loopback test” |
| Close this scan plan | Removes the tab. | ✅ 2 → 1 tabs |
| Clear results (Scan menu or Clear button) | Empties this tab's results; the list of networks stays. Greyed out when there's nothing to clear. | ✅ the loopback tab is empty again |

## 3. Results list

| Feature | What it does | Status |
|---|---|---|
| Search devices (Ctrl+F) | Filters the list by anything: IP, name, MAC, maker, type, port, comment. | ✅ “printer” shows 2 of 33 |
| Live filter | Devices that answered. | ✅ 33 shown |
| Open ports filter | Devices with at least one open port. | ✅ 32 shown |
| Web pages filter | Devices with a web page. | ✅ 22 shown |
| Shared folders filter | Devices sharing folders. | ✅ 4 shown |
| All addresses filter | Also lists addresses that didn't answer. | ✅ 33 shown |
| New Since Scan filter | Devices this PC hasn't seen on this network before (needs device history on). Shows how many. | ✅ 2 shown |
| Device Categories | A menu of the kinds of device found (printers, cameras…) with counts; tick one or more to show only those. | 🆕 changed in 2.0.x; not yet re-run in the full test |
| Custom Filters | Filters on any column: show only, or don't show, results that include some text. All must match; part of a word is enough, in any order, punctuation ignored. | 🆕 changed in 2.0.x; not yet re-run in the full test |
| Shown · live count | How many rows are shown and how many devices answered. | ✅ 33 shown · 33 live |
| Toggle Columns and header right-click | Shows or hides columns. | 🆕 changed in 2.0.x; not yet re-run in the full test |
| App Intelligence Detection column (App.I.D.) | Tags what the scan checked and confirmed (GATEWAY OK, SNMP OK, SWITCHPORT OK, LLDP/CDP OK, +PORTS OK) and warnings (CONFLICT, CHECK). It and Switchport are only as wide as their contents. | 🆕 changed in 2.0.x; not yet re-run in the full test |
| Sort by a column | Click a header to sort. | ✅ sorted 32 names |
| Columns in the list | IP, NEW badge, name, status, device type with confidence, MAC, maker, model, switch port, ping, TTL, OS, open ports, filtered ports, services, web, shares, workgroup, user, subnet, found by, comment. | ✅ 21 columns |
| Empty list message | "No devices yet: press Scan (F5)". | ⚠️ after Clear the list is empty; the hint wording was checked by eye in the screenshot |

## 4. Right-click a device

| Feature | What it does | Status |
|---|---|---|
| Open with (web browser, HTTPS, shared folders, Remote Desktop, SSH, Telnet, FTP, Radmin, VNC, ping, trace route) | Opens the device in another program. Only the ones that fit the device's open ports are offered. | ✅ offered for the printer: Open in web browser / Open in web browser (HTTPS) / Ping continuously / Trace route (not launched: each opens another program) |
| Rescan | Scans just the selected devices again. | ✅ offered and enabled; a real rescan was tested with Scan on 127.0.0.1 (demo addresses aren't on this network) |
| Wake up (Wake-on-LAN) | Sends a magic packet to wake the selected devices. | ✅ builds the 102-byte magic packet for the selected MAC; the menu item is ready (not sent: the demo device isn't real) |
| Copy: IP, MAC, name, IP and name, everything as text, everything for Excel | Copies the selected devices to the clipboard. | 🔧 copied 10.20.0.20; the Excel copy has 3 lines. Fixed: a busy clipboard made Copy do nothing, now it retries |
| Add a comment | Saves a note on the device; it shows again whenever it's found. | ✅ comment: Front office printer |
| Add to the scan list | Puts the device's address into the networks box. | ✅ targets: 10.20.0.20 |
| Remote power: restart, shut down, cancel | Restarts or shuts down a Windows PC you have admin rights on, with a delay and a message. | ✅ the confirm dialog opens and Cancel sends nothing (not run against a real PC) |

## 5. Device details panel (right side)

| Feature | What it does | Status |
|---|---|---|
| Opens when a device is selected | Shows everything found: identity, network, services, device reports, comment. | ✅ printer selected: panel open |
| Hidden when nothing is selected | The results get the whole width. | ✅ deselected: panel hidden |
| Click a clear area to deselect | Clicking somewhere with no controls deselects and hides the panel. | ✅ a click on the status bar deselects |
| Arrow button on its edge | Opens the panel on a device, or hides it and deselects. | ✅ hides and deselects, then opens on a device |
| Drag its edge to resize | Makes the panel wider or narrower; the width is kept. | ✅ width after reopening: 460 |
| Maker and network card maker | The device's own maker (from SNMP and other reports) wins over the MAC block's maker, which is shown as the network card maker. | ✅ printer maker Brother Industries, LTD.; network card: same maker |
| Comment box | Saved on this PC and shown again whenever the device is found. | ✅ typed into the panel; the device's comment changed |

## 6. Left menu

| Feature | What it does | Status |
|---|---|---|
| Scan, MAC lookup, Network Tools, Settings | Moves between pages. | ✅ LookupPage → ToolsPage → SettingsPage → ScanPage; labels: Scan, MAC lookup, Network Tools, Settings |
| Hides when a scan starts | Gives the results more room. | ✅ width 0 once a scan starts |
| Arrow button | Opens or hides the menu; it points the way it will move. | ✅ brings the menu back; the arrow flips |
| View → Menu on the left | Same as the arrow. | ✅ hides and shows the menu |

## 7. Exporting

| Feature | What it does | Status |
|---|---|---|
| Export Options (Ctrl+E) | Three columns: Plain Text (plain, raw, IP list, IP:port list), Spreadsheet (Excel with its sheet choice, CSV, TSV, JSON, XML) and Reports (PDF, Word, HTML). Click a column's card to switch it on; tick as many formats as you like. Cancel, Export. | 🆕 changed in 2.0.x; not yet re-run in the full test |
| Data Output Selection Tool | The column chooser for the table formats: Default, All, None (the matching one is outlined), Cancel and Confirm. Remembered between sessions. | 🆕 changed in 2.0.x; not yet re-run in the full test |
| Load a Saved Report Template… / Edit this Report Now | Under Reports: use a .mnreport design for the PDF, or open the Report Creator on these devices. | 🆕 changed in 2.0.x; not yet re-run in the full test |
| Several kinds at once | Asks once for a folder and a name and saves one file of each kind. Two kinds that share an extension get a tag, e.g. "(raw)". Asks before replacing files. | ✅ PDF, Word, raw text and IP list saved in one go; raw text got the "(raw)" tag |
| Several scan plans | Exports what's shown, all plans merged, or one file per plan. | ✅ asks merged / one per plan; one per plan gave 2 sets |
| PDF export | The report, laid out with the design picked in Report Creator (the Standard report unless you pick another). | ✅ 4 pages with the Standard report; 25 with the Full report |
| Word export | A table of the chosen columns on landscape pages. | ✅ opens as a Word package with the device table |
| Excel export | Devices, Summary and Open ports sheets with filters. | ✅ 3 sheets |
| HTML report | One offline page: gauges, Device mix, Ping response and Top results charts, and an inventory of the picked columns with search and filters; click a device for every field. A dropped scanner CSV loads in its place. | 🆕 changed in 2.0.x; not yet re-run in the full test |
| Plain text / raw text | Every detail per device, or one line per device. | ✅ details 14,536 chars; raw 35 lines |
| CSV / TSV / XML / JSON | For spreadsheets, scripts and other scanners. | ✅ CSV 34 lines, TSV ok, XML parses, JSON parses |
| IP list / IP:port list | Feeds Nmap (-iL), Angry IP Scanner and other tools. | ✅ 33 addresses, 110 address:port lines |
| Workbook Export (Ctrl+Shift+E) | Column chooser (Confirm), then opens the devices in Excel with no Save dialog. Clicking away exports nothing and keeps the choice. | ⚠️ column chooser and Confirm work; Excel itself not launched in the test |
| The ticked kinds and columns are remembered | Next time starts with the same choice. | ✅ same kinds ticked next time |

## 8. Report Creator (Ctrl+P)

| Feature | What it does | Status |
|---|---|---|
| The report is the editor | The real PDF is shown; click anything on it to select it. A box goes round it and its name shows. | ✅ 116 parts found on 25 pages; clicks land on the right piece |
| Edit panel (top left) | Empty until something is selected; then shows that thing's settings and its text box. | ✅ shows the text box for text, chart settings for charts |
| Type over text on the page | Double-click (or F2) a title, name or paragraph to type over it. Enter or click away to finish, Esc to cancel. | ✅ typed a new product name on the page; saved into your own copy |
| Widgets (bottom left) | Pie chart, bar chart, gauges, table, heading, text, headline numbers, address map, network map, worth a look, device list, about, page break. | ✅ pie, bars and gauges added from the widgets |
| Drag a widget onto the page | Drop between rows for a row of its own; drop on the left or right edge of a chart or text to sit beside it (the text moves over). | ✅ beside a heading (the text moved right) and after a row |
| Click a widget | Adds it after what's selected and scrolls to it. | ✅ adds after the selection |
| Drag a piece on the page | Moves it. | ✅ moved, not copied |
| Buttons on the selected piece | Up, down, duplicate, remove. Also Alt+Up / Alt+Down, Ctrl+D and Delete. | ✅ duplicate, remove, move |
| Undo / redo (Ctrl+Z / Ctrl+Y) | Steps back and forward through changes. | ✅ undo, redo, and undo after clearing the report |
| Cover page | D.Orlo's logo (or your own, or none), the product name big and bold (can be changed), the report title, the line above it, date, company and author, scan numbers and a paragraph. Each can be clicked and changed. | ✅ logo and product name by default; both changeable |
| Bar chart from a number each device has | Time each device took to answer, open ports on each device, facts found per device; each bar is its share of the largest. Notes when every device has the same value. | ✅ answer time per device, drawn to scale |
| Gauges | Half-circle dials, all one size, wrapping onto more rows. | ✅ all the same size |
| Chart settings | What it shows (counts, levels, a number per device), how it's drawn (pie, bars, gauges, level bars, table) and how many rows. | ✅ what it shows and how it is drawn |
| Text style | Font (whole report), size, bold, alignment and colour for headings, text and chart titles. | ✅ size, bold, colour and alignment on a heading |
| Width | Full width, or half beside the next piece. | ✅ half width beside another piece |
| Report settings (gear) | Paper (Letter or A4), font, colour, cover page on or off, logo, company and author. | ✅ opens from the gear |
| Zoom | Fit width, 50%–200%, or Ctrl+mouse wheel. | ⚠️ checked by eye in screenshots (Fit width and 50–200%); not automated |
| Designs | Pick a design; New blank report, Duplicate, Rename, Delete, Import and Export (.mnreport). Built-in designs stay as they are: changing one saves your own copy. | ⚠️ changing a built-in design saved "Full report (my copy)"; Import and Export use file pickers, not opened in the test |
| Standard report (the default) | A cover and three pages: headline numbers, a pie of device types, dials for how full each network is, services and checks answered, how well each device is known, makers, How this scan works, printer supply dials, Worth a look and a one-row-per-device table. Upgrading from an older version switches to it once; your own designs stay in the list. | ✅ 4 pages on the demo network, cover included; first in the design list; older settings moved onto it |
| How this scan works | A dark panel with what's behind the results: 23 ways devices are found and asked, the unique MAC address blocks and makers in the MAC database, device models from makers' MIB sets, and port names, plus what this scan found. Also a widget. | ✅ shows 23 ways, 59,678 MAC blocks (34,224 makers), 14,513 models (256 makers' MIB sets), 12,002 port names (engine 0.50.3) |
| Device list: off, short table or cards | In Report settings (and when nothing is selected): Off, a short table with one row per device, a card per device, or cards with evidence. Off keeps a report on a big network short. | ✅ off removes it; cards with evidence make the demo report much longer; short table is one row each |
| Rows and sections stay whole | Table rows never split across pages, and a section's heading never sits alone at the bottom of a page. | ✅ checked in the rendered Standard report |
| Charts never split across pages | A chart that won't fit in what's left of a page starts the next one. | ✅ checked in the rendered pages: no chart is cut across two pages |
| Export Now | Saves the report as PDF, Word or HTML (one or several), closes Report Creator and opens the file. | 🆕 changed in 2.0.x; not yet re-run in the full test |
| Report from: Live scan / Saved scan | Build the report from the live results, or browse to a saved .mnscan and load it (after a warning that it replaces the current results). Designs can be made with no scan. | 🆕 changed in 2.0.x; not yet re-run in the full test |

## 9. File menu

| Feature | What it does | Status |
|---|---|---|
| Open a saved scan (Ctrl+O) | Opens a .mnscan file. | ✅ 33 devices back |
| Save this scan (Ctrl+S) | Saves the results as .mnscan. SNMP communities and passwords are never written into it. | ✅ 150,999 bytes, no SNMP community in it |
| Import a report from another scanner | Reads Angry IP Scanner, Advanced IP Scanner and Nmap reports and merges them; disagreements are flagged. | ✅ added the imported device; status: Imported 2 device(s) from the Angry IP Scanner report: 2 merged with these results, 0 added · 1 with a different MAC (see the details panel). |
| Open / save a Settings PlanBook | Saves every scan plan and its settings to one file, and opens it again. | ✅ saved 3,863 bytes and opened it again (1 plans) |
| Export, Report Creator, Workbook Export | As above. | ✅ all three in the File menu |
| Exit | Closes the app. | ⚠️ not clicked (it would end the test); the menu item is there |

## 10. MAC lookup (Ctrl+L)

| Feature | What it does | Status |
|---|---|---|
| Look up MACs or maker names | Paste MAC addresses or maker names (one per line, or a whole list) to get the maker. | ✅ 88 rows; first: Cloud Network Technology Singapore Pte. Ltd. |
| Download updated companion database | Gets the newest MAC maker list. | ✅ downloaded and merged 59,825 blocks (706 KB) |
| Use the built-in copy | Goes back to the copy built into the app. | ✅ built-in copy: 59,678 blocks (in use now: 59,678); button enabled. Not clicked, so your downloaded copy stays. |

## 11. Network Tools

| Feature | What it does | Status |
|---|---|---|
| Wake-on-LAN | Wakes a device by its MAC; optional last IP for devices on other subnets. | ✅ a bad MAC is refused: “That doesn't look like a MAC address (12 hex digits).” (a real wake packet wasn't sent) |
| Device history | Lists the devices this PC remembers; forget selected or forget all. | ✅ 21 remembered devices listed, with Forget selected and Forget all |
| Find devices on this network: Listen / live view | Listens for devices announcing themselves. | ⚠️ not run: listening uses Windows Packet Monitor, which needs admin rights (a UAC prompt) and Windows 10 version 2004 or later |
| Neighbor table | Reads this PC's ARP table. | ✅ 10 neighbors read from this PC's table; Windows' neighbor table lists 10 IPv4 device(s). Nothing was sent on the network. |
| ARP sweep | Asks every address on the network for its MAC. | ✅ ARP sweep of Wi-Fi done: 10 device(s) answered. |
| One address | Checks a single address. | ✅ 127.0.0.1 isn't on a network this PC is attached to, so ARP can't reach it. Identify with SNMP still can. |
| Identify with SNMP | Asks a device what it is over SNMP (read-only). | ✅ SNMP: 1 of 11 device(s) answered; the device database named the model of 1. |
| Add to scan | Puts what was found into the scan list. | ✅ button present; adds the found addresses as a new scan plan |
| This PC's networks | Shows each adapter's address, gateway and DNS; Refresh. | ✅ lists the adapters' addresses |

## 12. Settings

| Feature | What it does | Status |
|---|---|---|
| Start from a profile | Fast, Standard or Deep as a starting point. | ✅ Deep, then back to Standard |
| Speed | Timeouts, retries and agents. | ✅ timeout and retry controls present |
| Finding devices | ARP, knocking on common ports, treat every address as live, skip network and broadcast addresses. | ✅ each switch changes the scan setting and back |
| Ports | Scan ports, the port list, list filtered ports. | ✅ scan ports and list filtered ports switch |
| Identifying devices | DNS, NetBIOS, Bonjour, UPnP, SNMP, switch ports, smart second pass, device announcements, listening, web pages, service greetings, shared folders (and hidden shares). | ✅ all twelve switches work |
| SNMP communities and SNMPv3 user | Read-only access for printers, switches and UPSes. SNMPv3 passwords are stored encrypted (Windows DPAPI). | ✅ SNMPv3 user, auth and privacy controls present; passwords not typed in this test |
| Open with | Add, change or remove the programs offered on right-click. | ✅ 11 programs listed |
| Restore the defaults | Puts every setting back. | ✅ removed one program; Restore put the list back |
| Remember devices and flag new ones | Device history, needed for New Since Scan. | ✅ switch present |
| Doorbell for new devices | Tells you when a new device appears. | ✅ switch present |
| Where settings are saved | The registry, or a file beside the app (portable). Switching moves them. | ⚠️ control present; not switched in the test, because switching would overwrite your real settings in the registry |

## 13. View and Help menus

| Feature | What it does | Status |
|---|---|---|
| Theme: Match Windows, Light, Dark | Changes the look. Dark is a deep near-black, title bar included; Match Windows follows Windows while the app runs. | 🆕 changed in 2.0.x; not yet re-run in the full test |
| Getting started | A short guide. | ✅ Getting started: 1272 chars |
| Command-line options | Shows the command-line help. | ✅ Command-line options: 1162 chars |
| Open the demo office network | Opens a sample scan to try every feature without scanning. | ✅ 33 demo devices |
| Ask a question / Report a bug / Project website | Opens the GitHub pages. | ✅ links: https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/discussions/categories/q-a, https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/new/choose, https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner (not opened: it would open your browser) |
| About | Version and credits. | ✅ About: 539 chars |

## 14. Command line

| Feature | What it does | Status |
|---|---|---|
| `--scan <targets>` | Scans from the command line; `auto` scans every connected network. | ✅ scanned 127.0.0.1-127.0.0.5: 5 live in 4 s. "auto" not run here, as it would scan your home network |
| `--out <file>` and `--format` | Writes the results as xlsx, docx, pdf, csv, tsv, html, xml, json, txt, raw, ips, ipports or .mnscan. | ✅ wrote .pdf, .csv, .docx (opens, has the device), --format ips and .mnscan (opens in the app) |
| `--profile`, `--agents`, `--cores`, `--ports`, `--all`, `--assume-alive`, `--quiet` | Scan options. | ✅ Fast with 64 agents and ports 80,443; --all --assume-alive --cores 2 --quiet printed only the summary |
| `--lookup <MAC>` | Looks up a MAC's maker. | ✅ BC:F4:D4 → Cloud Network Technology Singapore, MA-L /24 |
| `--update-mac-db` | Downloads the newest MAC maker list. | ⚠️ same download code as the MAC lookup button (passed: 59,825 blocks); not run here so your data folder is left alone |
| `--help` | Shows the options. | ✅ lists every option |

## 15. Device identification (behind the scenes)

| Feature | What it does | Status |
|---|---|---|
| Device type vote | Every fact keeps its source and a confidence; the device type is a vote, not a guess. | ✅ 123 votes, 354 facts with sources |
| Printer details | Model, serial, page count and supply levels from the Printer MIB. | ✅ 2 printers with model, serial and supplies |
| Switch port of each device | Read from switches' MAC tables over SNMP (read-only). | ✅ 16 devices placed on a switch port |
| IP conflict and second router warning | Flags two devices claiming one address. | ✅ 1 flagged in the demo |

---

## Bugs found and fixed

| Date | Bug | Fix |
|---|---|---|
| 2026-12-23 | Report Creator: the text box for typing on the page closed as soon as it opened. | It now finishes only when you click away after typing in it, or press Enter. |
| 2026-12-23 | Report Creator: a half-width chart could be cut across two pages. | A chart that won't fit in what's left of a page starts on the next one. |
| 2026-12-23 | Report Creator: clicking where two pieces overlap (a heading inside its block) could pick the bigger one. | The smallest piece under the mouse wins. |
| 2026-12-23 | Report Creator: the box round the cover logo was as wide as the page. | It fits the logo. |
| 2026-12-23 | Report Creator: adding a widget didn't scroll to it. | The page scrolls to the new widget. |
| 2026-12-23 | PDF reports: a table row (a long model name, a Worth a look item) could be split across two pages, and a heading could be left alone at the bottom of a page. | Rows move to the next page whole; headings stay with what follows. |
| 2026-12-23 | PDF reports: the built-in Full report ran to 25 pages because each device got a full card. | New 4-page Standard report is the default, with a one-row-per-device table and a switch to turn the list off. |
| 2026-12-23 | Report Creator: the preview was slow to draw on long reports. | Page shadows removed; a 25-page preview is ready in about a second. |
| 2026-12-23 | Tabs: with "Ethernet" and one long-named wired adapter, the long one was called "Interface Wired 2". | Only shortened names are numbered, so it's "Interface Wired". |
| 2026-12-23 | Copy (results right-click, MAC lookup): when another program had the clipboard open, nothing was copied and nothing said so. | Copy retries for half a second, then says "Couldn't copy" in the status bar. |
