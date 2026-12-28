# Third-party notices

D.Orlo's Multi-Net Scanner is MIT-licensed (see [LICENSE](LICENSE)). It includes or uses the following.

## Software

**CommunityToolkit.Mvvm** 8.4.2 (.NET Foundation and contributors), MIT License.
https://github.com/CommunityToolkit/dotnet

**D.Orlo's Network Engine** (MIT): the shared MAC maker and reference databases. Its own notices list the data sources, including the IANA port registry.

**QuestPDF** 2026.9.2 (QuestPDF contributors), QuestPDF Community License, free for open-source projects; draws the PDF reports. Uses **SkiaSharp** / **Skia** (MIT / BSD-3-Clause).
https://github.com/QuestPDF/QuestPDF · https://www.questpdf.com/license/

**Microsoft.Data.Sqlite** (.NET Foundation and contributors), MIT License, with **SQLite** (public domain) via SQLitePCLRaw (Apache License 2.0).
https://github.com/dotnet/efcore · https://sqlite.org

**.NET runtime and WPF** (Microsoft), MIT License, bundled in the self-contained release.
https://github.com/dotnet/runtime · https://github.com/dotnet/wpf

## MAC address data

The built-in MAC vendor database (`oui.db`, part of D.Orlo's Network Engine, `DOrlos-Network-Engine/src/Engine/Data/oui.db`) is compiled from these public lists. Vendor names, prefixes and countries are factual registry data. The device-type labels, name clean-up and file format are this project's own.

**IEEE Registration Authority.** Public listings of MA-L, MA-M, MA-S, IAB and CID assignments.
https://standards.ieee.org/products-programs/regauth/

**mac-tracker** by runZero, Inc. (`data/macs.json`): the history of every IEEE MAC assignment since about 1998, used for blocks IEEE has since withdrawn.
https://github.com/runZeroInc/mac-tracker · MIT License, Copyright (c) 2017-2026 runZero, Inc., Copyright (c) 2015-2016 HD Moore, Copyright (c) 2014 dutchcoders.

**Wireshark `manuf`.** The Wireshark project's manufacturer list.
https://www.wireshark.org/tools/oui-lookup.html · Wireshark is distributed under GPL-2.0-or-later. Only factual prefix-to-name data is used from it, and no Wireshark code is included.

The **Update from the internet** button (and `--update-mac-db`) downloads these same lists directly from their publishers.

## Other projects

Angry IP Scanner (GPL-2.0) and Advanced IP Scanner were used only as benchmarks and feature references. No code from either is included.
