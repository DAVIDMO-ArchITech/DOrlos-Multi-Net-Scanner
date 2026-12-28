# Changelog

## 2.0.52 (2026-12-28)

- **The MAC database's third source is runZero's mac-tracker**, in place of maclookup.app (engine 0.52.0). 59,850 blocks from 34,308 makers. Blocks IEEE has withdrawn keep the last owner they had. The About box, the MAC lookup page, the update prompt and the report credits name it.
- **KVM, Proxmox and QEMU virtual machines are named and typed**, and no longer called a phone with a private address. Their 52:54:00 MACs have the same locally administered bit as a randomized Wi-Fi address. Bochs, PearPC and Cooperative Linux guests are named too.
- **Blocks IEEE lists more than once show every owner**, for example 08:00:30: Network Research Corporation / Royal Melbourne Inst of Tech / CERN.

## 2.0.51 (2026-12-26)

- The scan robot is drawn in the accent colour, the same as the "No devices yet" icon.

## 2.0.50 (2026-12-26)

- **A little robot dances while a scan waits for its first devices.** He takes the place of "No devices yet" from the moment Scan is pressed until the first device shows up. He is drawn in raised line art and stops dancing when he's off screen.
- **Export Options and Open in Excel say "Run a scan first"** in a short note that fades away, instead of a status line that was easy to miss. During a scan that hasn't found anything yet, the note says to export once devices turn up.

## 2.0.49 (2026-12-26)

Quiet wrong answers found in a review. None of them crashed the app.

- **SNMP, NetBIOS and Bonjour answers no longer vanish when a packet gets lost** (engine 0.51.1). A printer could show its model, serial and supplies on one scan and not the next. The question is now sent again halfway through the timeout, so scans take no longer.
- **Wi-Fi devices get a switch port, shown behind their access point** (engine 0.51.1). Before, the access point's port was taken for an uplink.
- **A device whose web page never finishes no longer holds up the scan** (engine 0.51.1).
- **Numbers and dates are the same on every Windows language.** On a German or French PC:
  - imported reports read "1.5 ms" as 15 ms
  - report headers showed a 12-hour time with no AM or PM
  - Word and Excel files got creation dates in the wrong format

  The app is in English, so files and reports now use English formats, as the screens already did.
- **Rescanning addresses that were dead no longer lists them twice** when dead addresses are shown.
- **A target with a huge number in it** (for example 192.168.1.99999999999) is reported as a bad target instead of stopping the whole list.
- Removed code and a picture nothing used.

## 2.0.48 (2026-12-26)

- **Device types come from D.Orlo's Network Engine.** The classifier and the evidence list moved into the engine (0.51.0), so IT.Show can use the same rules. Every answer stays the same: the old and new code were run side by side on the demo network and 20,000 generated devices, and they matched on type, confidence, reason, votes, OS guess and evidence. The engine also knows a few more firewall and switch names (SonicOS, Fireware, Firepower, Arista and others).
- Fixes from a real home-network scan:
  - This PC's DNS name read **host.docker.internal** when Docker Desktop was installed: Docker writes that name into the Windows hosts file. Names like that are now ignored.
  - A TV with Google Cast built in showed **"Google" as its model**. The model column now only uses discovery answers that name a model.
  - A Roku showed a **device UUID as its serial number**, and its OS guess read **"Apple / Linux"**. Both are fixed in the engine.
  - A Roku was **named by its serial number**, because that is the Bonjour name it advertises. Its own name (from UPnP) is shown instead.
  - "Why we think so" read **"Google Cast: media"** for a device that didn't name its model. It now reads "answers Google Cast".

## 2.0.47 (2026-12-26)

- **A new Standard report, in a new Modern look.** Page one opens with a navy band: what was scanned, how many devices were identified and matched to an exact model, and a ring of the live devices. Under it: how full the networks are, new devices, open ports and review notes, the device mix, how well each device is known, and the review notes in a sentence or two, with the page they're on.
- **Open ports across the network** (page two) stays the same size on any network: one bar splitting the devices by how many ports they have open (none, 1, 2–3, 4–7, 8+), the ten most common ports, and the five devices with the most open ports, each linking to its row in the device list.
- **Settings to review**: one card per kind of setting (Telnet, FTP, SNMP v1/v2c, remote desktop, shared folders, UPnP port mapping…) with the devices it was seen on, then each printer's supply levels (and the ones it didn't report), and the scan method: what was gathered and the offline databases it was matched against.
- **The device list runs nine devices a page**, each with its open ports, the address range in each page's title line and a link back to the port overview, then the discovery responses.
- Report Creator: a **Look** choice in Report settings (Modern or Classic; your own designs keep the look they had), and three new widgets: Review notes, Open ports spread and Most open ports.

## 2.0.46 (2026-12-26)

- **The deeper dark reaches the window's edges.** The title bar, menu bar, left menu and the strip behind the scan plan tabs were still Windows' backdrop grey (#202020); in the dark theme they are now near-black (#0C0C0C) like the rest, in every window. Light mode keeps Windows' own colours.

## 2.0.45 (2026-12-26)

- **A deeper, richer dark theme.** The dark theme no longer looks washed out:
  - near-black menu bar and left menu (#0C0C0C)
  - a dark page and status bar (#141414)
  - darker cards (#1F1F1F)
  - controls, the results list and its header darken with them

  The cyan accent and white text stand out more. Light mode is unchanged, and the System theme follows Windows when it switches between light and dark while the app runs.

## 2.0.44 (2026-12-26)

- **The column picker shows which set is ticked.** Default, All or None gets an accent outline while the ticked columns are exactly that set; ticking or unticking a column updates it at once, and no button is outlined for your own mix.

## 2.0.43 (2026-12-26)

- **The column picker has a Cancel button**, to the left of Confirm. Cancel and Escape close it without changing the columns; clicking outside it still keeps the ticks, as before.
- **Export Options and Export Now: Cancel is on the left of Export.**

## 2.0.42 (2026-12-26)

- The column picker's Default, All and None buttons are plain again: the accent tint made them look switched on.

## 2.0.41 (2026-12-26)

- **Clearer column picker text.** Under Default / All / None it now reads "21 columns ticked" (the number in the accent colour, like the main window's summary line), then "Check or uncheck the data columns you want to include in or leave out of your reports and exports." and "Your data column selections are remembered between sessions."

## 2.0.40 (2026-12-26)

- **Data Output Selection Tool.** Export Options' Column Selection Tool is renamed Data Output Selection Tool.
- **Column picker presets on top.** **Default**, **All** and **None** (were Default Columns, All, None at the bottom beside Confirm) now sit under the heading, above the count, tinted in the accent colour so they stand out. The count line says columns marked “default” (was “usual”).
- The picker is a little wider, so "App Intelligence Detection" shows its "default" tag instead of cutting it off.

## 2.0.39 (2026-12-26)

- **Export Options: Open in Excel now removed.** The window ends with Export and Cancel. Opening the devices straight in Excel without saving is still File > Workbook Export… (Ctrl+Shift+E).

## 2.0.38 (2026-12-26)

- **Column Selection Tool stands out.** In Export Options it now sits right after "Select the data you want to export" instead of at the far right, a little bigger and in the blue of the Export button.
- **Default Columns.** The column picker's first button reads Default Columns (was Usual columns), and the columns it ticks are tagged "default" (was "usual").

## 2.0.37 (2026-12-26)

- **The HTML report's inventory shows the columns you picked.** Column Selection Tool now decides the table's columns as well as each device's details; with many columns the table scrolls sideways. The vendor shows under the name only when Vendor is picked but has no column of its own. App Intelligence Detection is headed App.I.D. and shows its tags as badges, with CONFLICT and CHECK in red.
- **The report's gauges and charts no longer depend on the columns picked.** Status, confidence, device type, model, ping, packet loss, open ports, services, subnet, scan plan and scan time always go in the report for them (nothing personal: no names, users or MAC addresses), so High confidence and the ping chart show even when those columns aren't picked.

## 2.0.36 (2026-12-26)

- **App Intelligence Detection and Switchport fit their contents.** App Intelligence Detection is now only as wide as the longest set of tags in the results (every row, not just those on screen), so its header reads App.I.D. Switchport is as wide as the longest switch and port ("core-sw1 port Gi1/0/7"). A longer note after the port, such as "(2 devices on this port, behind …)", ends in … and shows in full on hover and in the details panel. Both refit as results come in, and can still be dragged wider.

## 2.0.35 (2026-12-26)

- **A new HTML report design.** The HTML export is now a network-intelligence dashboard, still one offline page:
  - a banner with the scan's name, device count, subnets and scan time
  - gauges for alive devices, ping replies, high confidence and open ports
  - Device mix, Ping response and Top results charts (pick the field to rank by) that follow the filters
  - a device inventory with search, subnet, type, status and findings filters, sortable columns and 30 devices a page
  - every field of a device on click, grouped, plus a Field guide to what each column means
  - a scanner CSV or TSV dropped on the page loads in its place
  - a landscape print layout
- Search in the HTML report matches like the app: every word must appear, partial words in any order, punctuation ignored.
- The design is a separate template file in the app (report-template.html), filled with the chosen columns and the scan's name.

## 2.0.34 (2026-12-26)

- **Services and apps on a computer count for very little.** When a server's own evidence makes the call, its database, mail, Plex, UniFi controller or net-snmp clues now add only 5 each, as a tie-breaker. On a box that shows it is a computer (Windows file sharing or Remote Desktop ports, a Bonjour computer record, Windows SNMP), the AirPlay, Android debug, Home Assistant and MQTT ports count 5 too, so a Mac with AirPlay receiver on or a PC running Home Assistant stays a computer. A PC running Home Assistant showed as Smart Home and now shows as PC. No device in the demo office changed.

## 2.0.33 (2026-12-26)

- **Running a service no longer makes a device a server.** Software can run on any laptop: a database port (SQL Server, MySQL, PostgreSQL, MongoDB, Redis, Elasticsearch), mail ports, Plex, the UniFi Network application or net-snmp. These now only back up a Server call that the machine itself supports (Windows Server, server hardware such as PowerEdge or ProLiant, domain controller ports, server-style names), and never make one on their own. A laptop with MySQL open showed as Server and now shows as PC; a Windows Server running SQL still shows as Server. No device in the demo office changed.

## 2.0.32 (2026-12-26)

- **PCs running IIS are no longer called servers.** A laptop with IIS switched on answers web requests with "Server: Microsoft-IIS/10.0", and that word alone outweighed its maker and TTL, so it showed as Server. Microsoft-IIS no longer counts toward Server. An open web port never counted toward Server, and Windows Server, domain controller, database and mail evidence still do.
- **A second chance to answer ping.** Phones and TVs on Wi-Fi doze and often miss the first ping, so they were found (by ARP, TCP or mDNS) but showed no ping. A device found another way that misses the first ping now gets up to three more, 2 seconds each, stopping at the first reply. They run alongside the port scan, so a scan only takes longer when such a device is the last one left. Devices that answer the first ping are not affected.
- The App Intelligence Detection header's fit check no longer hides a built-in property name (code tidy, no visible change).

## 2.0.31 (2026-12-26)

- **Export Options, laid out in steps.** "Exporting 33 Devices" heads the window, then "Select the data you want to export" with the **Column Selection Tool** (was Columns…) on the right and how many columns are chosen, then "Select your preferred output formats below, multiple selections are permitted" over the three columns.
- **Each output type switches on and off.** Clicking Plain Text, Spreadsheet or Reports switches that column on (its usual format ready: plain text, CSV or PDF); while a column is off, its options are greyed out and nothing in it is exported. Unticking a column's last format switches it off. **Plain Text is the only one on at first**, and after that the window remembers your last choice.
- **Two report buttons under Reports:** **Load a Saved Report Template…** opens a report design saved as a .mnreport file and the PDF uses it from then on (the current design is named above the buttons), and **Edit this Report Now** opens the Report Creator on the devices being exported.
- The Report Creator's **Export Now** has the same layout with just the Reports column.

## 2.0.30 (2026-12-26)

- **Export Options in three columns.** **Plain Text** (.txt): plain text with every detail, raw text, IP list and IP:port list. **Spreadsheet** (.xlsx .csv .tsv .json .xml): Excel workbook with its sheet choice, CSV, tab-separated, JSON and XML. **Reports** (.pdf .docx .html): PDF report, Word document and HTML report. Each column has a large card on top: clicking it ticks that column's usual format (plain text, CSV or PDF), and clicking it again clears the column. Everything is visible at once; nothing is folded away.
- **"Findings" instead of "worth a look" in the headline numbers** of the PDF and HTML reports. It counts every device the Worth a look section lists (Telnet open, plain-HTTP admin pages and so on), which is more than the app's "need a look" (warning tags such as an address conflict), so the two no longer read as the same count.
- **Export Now in the Report Creator** (was Create PDF…). It opens the export window with just the Reports column: PDF report (with the design you're working on, ticked by default), Word document and HTML report, one or more. One kind asks for a file name; more ask for a folder and a name, and each adds its own extension. When it's saved, the designer closes and the report opens. It doesn't change what the main Export Options remembers.

## 2.0.29 (2026-12-26)

- **App Intelli is now App Intelligence Detection (App.I.D.).** The column shows its full name, and "App.I.D." when it is narrowed or the window is small. Columns hidden under the old name stay hidden.
- **App Intelligence Detection in exports.** It is a new export column, ticked by default after Device type, listing the tags (GATEWAY OK, SWITCHPORT OK, CONFLICT…). In the HTML report it has its own App.I.D. column with the tags drawn as in the app.

## 2.0.28 (2026-12-26)

- **A new HTML report.** The web page export was a plain table. It is now one self-contained page that opens in any browser, works offline and can be emailed: the networks and date, the headline numbers (live, identified, exact model, new, worth a look), a chip for each device category to filter by (more than one at a time), and a search box that works like Custom Filters (part of a word, any order). The table has the columns you picked, every one sortable, with IP and MAC addresses on one line, ports as small tags, and the App Intelli and NEW tags under each name. Click a row for everything known about that device, including its ports by name. The "Worth a look" findings from the PDF report follow the table, each device a link to its row. It follows the system's dark or light theme and prints in light. Without scripts (an email preview) it is still a readable table.
- **Typing over text in the Report Creator** no longer shows the old text faintly through the box.

## 2.0.27 (2026-12-26)

- **Report Creator: build from the live scan or a saved scan.** A new "Report from" line above the report switches between **Live scan** (the app's results) and **Saved scan**. With Saved scan, **Browse…** picks a .mnscan file, **Load scan** loads it and **Cancel** goes back to the live scan. Before it loads, the app warns that the scan opens in the app too, and says what it replaces: the live devices in the current scan tab are replaced by the ones in the file. If a scan is running, it asks you to stop it first.
- **Designs and PDFs without a scan.** With no results, the Report Creator opens on an empty report, and designs can be made and saved, and Create PDF works, as with results. The empty report points to Saved scan.
- **Timed scan is now Recurring Scan.** The option reads "Enable Recurring Scan", with the interval slider under it and "Scanned Time Interval" beneath the slider. The checkbox lines up with Agents and the slider with the Scan button.

## 2.0.26 (2026-12-26)

- **"OK" in App Intelli tags is white** (it was amber in 2.0.25), so GATEWAY OK, SNMP OK, SWITCHPORT OK and the rest read as a confirmation, not a warning.
- **Report Creator opens before a scan.** The left menu's Report Creator (and Ctrl+P) did nothing visible until there were results: it only wrote "Scan first" in the status bar. It now opens on an empty report, so you can set up a design (logo, colours, pieces) first; the preview fills in once there's a scan.

## 2.0.25 (2026-12-26)

- **Toolbar buttons have their official names and order:** Device Categories, Toggle Columns, Custom Filters, then Clear Results. The columns button (which was only an icon) now says Toggle Columns. When the window is narrow, the search box gets smaller first, so every view and button stays readable (the New Since Scan count was cut off).
- **"OK" in App Intelli tags is amber**, the same colour as the New Since Scan count: GATEWAY OK, SNMP OK, SWITCHPORT OK and the rest.
- **Timed scan lines up with the Scan button.** The slider now sits level with the Scan button's bottom edge, and the "Next scan in …" countdown shows under the networks box.

## 2.0.24 (2026-12-26)

- **A bigger results list.** The type chips and the row of export buttons above the device list are gone, so the list starts higher and shows more devices. The summary line ("33 live · 33 identified · …") now has its numbers in colour and its warnings in amber.
- **Select Categories.** One button opens a menu of every device category with its count. Tick one or more to show only those; "Show every category" clears them. The button shows how many are ticked.
- **Set Filters.** Make your own filters on any column: pick the column, choose "Show only results that include" or "Don't show results that include", and type. Part of a word is enough, words can come in any order, and punctuation is ignored, so "cam park" finds cam-parking and "000c9f" finds 00:00:0C:9F. With more than one filter, every filter must match. The button shows how many filters are set, and Clear Results clears them too.
- **Export Options is the one export button.** It opens the export window with Text, CSV and PDF up front as large choices, and "More formats" for Excel, Word, web page, raw text, TSV, XML, JSON and IP lists. "Open in Excel now" (was Workbook Export) is in the same window. Excel exports can put all devices on one sheet, a sheet per subnet, or a sheet per scan plan tab. There is no per-VLAN split, because a port can carry more than one VLAN.
- **Report Creator moved to the left menu**, under Network Tools.

## 2.0.23 (2026-12-26)

- **Timed scan.** Beside "Networks to scan" there is a new option: "Timed scan: scan again every 15 min", with a slider and a box for 5 to 90 minutes. After a scan finishes, the same networks are scanned again on that schedule while the app is open, and a countdown shows when the next one starts. Each one is a full scan, so a device that joins the network gets its NEW badge, and the doorbell rings if the app is in the background. Stopping a scan, unticking the box or closing the tab stops the timer. The setting is kept with each scan plan (and in Settings PlanBooks).
- **The device list reads in a new order.** Device type, App Intelli, IP address, Maker, Name, MAC address, Switchport, VLAN, then Model and the rest as before. The Status column is now **App Intelli**, and its tags say what checked out: GATEWAY OK, SNMP OK, SWITCHPORT OK (was PORT), LLDP OK, CDP OK, +PORTS OK. Warnings (CONFLICT, CHECK) are unchanged. "Switch port" is spelled **Switchport** in the list, the details panel, reports and exports. Columns you had hidden under the old names stay hidden.

## 2.0.22 (2026-12-26)

- **VLAN gets its own column.** The device list has a VLAN column, to the right of Switch port, so you can sort and read VLANs at a glance. Switch port now shows just the switch and port (and how many devices share it). The details panel and the PDF report's device details show VLAN on its own line under Switch port, and exports (Excel, Word, CSV and the other column formats) gain Switch port and VLAN columns, ticked by default. Both come from the switches' MAC tables, so they fill in when "Find each device's switch port" is on and the switches answer read-only SNMP.

## 2.0.21 (2026-12-26)

- **Settings PlanBooks no longer carry SNMP communities.** A Settings PlanBook is made to back up, share or move to another PC, but it saved every scan plan's SNMP communities as plain text. It now leaves them out, the same as scan files. When you open a PlanBook, each plan uses the communities this PC already had (or "public"). PlanBooks saved by older versions still open with the communities they contain. SNMPv3 passwords were never in PlanBooks.

## 2.0.20 (2026-12-26)

- **Settings shows the right file name.** Under "Where settings, device history and report designs are saved", the choice to keep settings in one file beside the app read "DOrlosNetScan_Settings.json": Windows took the first underscore as a keyboard shortcut and hid it. It now reads DOrlos_NetScan_Settings.json, the name the app really looks for.

## 2.0.19 (2026-12-26)

- **"Why we think so" agrees with the answer.** A gateway that says it is a firewall counts its router clues as firewall clues, and a recorder from a camera maker counts its camera clues as recorder clues. The details panel still offered those as "Could also be: Router / Gateway" or "Could also be: Security Camera", and left them out of the reasons. They are now listed as reasons, and "Could also be" only names a type that really came close. The report's "Why we think so" uses the same reasons.

## 2.0.18 (2026-12-25)

- **Listening says which Windows it needs.** Hearing ARP, LLDP and CDP uses Packet Monitor's pcapng conversion, which arrived in Windows 10 version 2004. On older Windows 10 builds, a scan with "Listen on the adapter during the scan" turned on now says "Scanning without listening" instead of skipping it silently, and the Live view message names version 2004 (it said 1809). Needs D.Orlo's Network Engine 0.50.6.

## 2.0.17 (2026-12-25)

- **Find devices: details are readable at any window size.** In Network Tools → Find devices, the Details column (address conflicts, the switch port and VLAN this PC is on, a switch's software) was squeezed to a sliver at common window sizes, such as 1920×1080 at 125% scaling. Details now get their own full-width line under any device that has them, and the Model column takes the spare width.

## 2.0.16 (2026-12-25)

- **Tagged VLANs show up.** When listening hears a frame that carries an 802.1Q tag, the device's details in Network Tools → Find devices now read "Tagged VLAN 40" (or "Tagged VLANs 100 / 40" for QinQ, outer tag first), next to the port VLAN a switch announces in LLDP or CDP. A scan's LLDP/CDP note gets the same ", tagged VLAN …". Many adapter drivers remove tags before Windows sees them, so most PCs only hear untagged frames. Needs D.Orlo's Network Engine 0.50.5.

## 2.0.15 (2026-12-25)

- **Port lists come from the engine.** The ports whose web pages are read, the ports knocked on to find devices, the ports asked again on flood-protected devices, and the ports behind "Open in web browser" are now read from D.Orlo's Network Engine 0.50.4 instead of copies in the app. Each engine list holds everything the app's copy had, plus the engine's own: web pages are now also read on 8880 and on 4443, 8843, 7443, 9443 and 11443 (FortiGate, Sophos and UniFi consoles) when those ports are open. No extra ports are scanned. Needs engine 0.50.4.
- **The smart second pass now reads what it finds.** When the second pass (ports this kind of device usually has) finds a web port open, its page is read if no page came back in the first pass, and its greeting is read on greeting ports, as in the first pass. Before, ports found by the second pass were only listed.

## 2.0.14 (2026-12-25)

- **Demo office: the Roku TV has Roku's port.** The demo's Conference Room TV (10.20.0.80, a Roku TV 7000X) listed Google Cast's ports 8008 and 8009 plus 8443, which Roku TVs don't use. It now has Roku's own control port, 8060, so its details read "8060 (Roku)". Data change only, in `docs/demo-office.mnscan`.

## 2.0.13 (2026-12-25)

- **Port names use what the device told us.** When one port means several things, the name now fits the device: its maker first, then its device type, then the usual ranking. In the demo office, the Hikvision cameras and recorder show "8000 (Hikvision)" instead of "8000 (HTTP-alt)". Applies to the details pane, the Services column, the CSV, HTML and Excel exports, and reports. Needs D.Orlo's Network Engine 0.50.2.

## 2.0.12 (2026-12-25)

- **Status bar counts are labelled correctly.** It said "MAC database: 59,678 makers", but 59,678 is the number of address blocks. It now reads "MAC database: 59,678 blocks · 34,224 makers".

## 2.0.11 (2026-12-25)

- **MAC lookup says when an address is private.** A randomized (locally administered) MAC that isn't in any registry now reads "Private (randomized) address: no maker" in the Maker column, and a group address reads "Multicast/group address: no maker". Before, the Maker column said only "Not registered", and the explanation sat in the Note column, which is off-screen at the default window width.

## 2.0.10 (2026-12-25)

Smoke-test fixes found while making the 3.0 video. From here on, each fix ships as its own version (2.0.10, 2.0.11, ...).

- **Demo office scan shows an exact model.** The demo's core switch (10.20.0.2) now reports a real SNMP sysObjectID, 1.3.6.1.4.1.9.1.2436, so the Model column shows the device database's exact match, "Catalyst 9300 24-port PoE+ switch", instead of the raw SNMP description. Before this, no device in the demo showed the exact-model feature. Data change only, in `docs/demo-office.mnscan`.

## 2.0.0 (2026-12-23)

The first full release: everything from the 1.8 and 1.9 builds, tested feature by feature (see the [Help and feature list](docs/HELP.md)).

**Report Creator, redesigned**

- New built-in **Standard report**, the default: a cover and three pages with pie charts, dials and bar graphs: headline numbers, what's on the network, how full each network is, services, checks answered, how well each device is known, makers, printer supply dials, things worth a look and a one-row-per-device table. Edit any part of it in the Report Creator; the longer **Full report** is still in the list. Upgrading moves you onto it once; your own designs stay in the list.
- New **How this scan works** section and widget: the 23 ways devices are found and asked, the MAC database's unique address blocks and makers, device models from makers' MIB sets, port names, and what this scan got from them.
- **Device list** switch in Report settings: off (keeps reports on big networks short), a short table, a card per device, or cards with evidence.
- Table rows no longer split across two pages, and headings no longer sit alone at the bottom of a page.

- The preview is the editor. Click anything on the page (the logo, product name, a heading, a chart) and a box shows what you picked. Its options appear at the top left: text, font, size, colour, bold and alignment. Double-click text, or press F2, to type into the page itself.
- Widgets at the bottom left: drag one onto the page, or click to add it. Pie, bar graph, level bars, gauges, numbers, device table, heading, text, page break and more. Drop one beside a block and they share the row, as in website builders; drop it above or below and the text moves out of its way.
- Bar graphs can show values every device has, such as **ping time**, **open ports** or **facts found**, drawn to scale with their unit. All gauges are the same size.
- A more polished cover: your logo (the D.Orlo's logo by default, or none) and the product name big and bold. Both can be changed.
- Undo and redo (Ctrl+Z, Ctrl+Y), duplicate (Ctrl+D), move (Alt+Up/Down), delete, zoom (Ctrl+wheel) and a Report settings panel for paper, accent colour, font and logo.
- Charts no longer split across two pages.

**Exports**

- Export takes several kinds at once: click a kind to tick it, click again to untick. **Continue** shows how many you picked.
- **Export Options** opens the column picker. It has one **Confirm** button; clicking away keeps your choice too.

**Scan plan tabs**

- The first tab is named after the adapter with your default route (Ethernet, Wi-Fi…), with an icon for wired, Wi-Fi or virtual.
- **+** and **Scan → Add a scan plan** open the **Interface Selector**: a plain list of your adapters. Pick one and a new tab opens for it with no networks yet; add them yourself or with **My networks**.
- Long adapter names show as **Interface Wired**, **Interface WiFi** or **Interface Virtual** (numbered when there's more than one). Hover a tab for the full name.

**Other**

- **Tools** is now **Network Tools**.
- New [Help and feature list](docs/HELP.md): every feature, what it does, and whether it passed its last test.
- Copy no longer fails silently when another program has the clipboard open: it retries, then says so in the status bar.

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
