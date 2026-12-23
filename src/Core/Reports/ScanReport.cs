using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MultiNetScanner.Core;

/// <summary>
/// Draws a <see cref="ReportDesign"/> as a PDF: its pieces in order, two half-width pieces side by side, charts from
/// the chosen data source. Built from the scan results alone, offline.
/// </summary>
public static class ScanReport
{
    private const string Dark = "#111827", Ink = Charts.Ink, Ink2 = Charts.Ink2, Rule = "#e6e6e6", Soft = "#f5f7fa";
    private const string Mono = "Consolas";

    /// <summary>The design the app has selected; used when no design is passed.</summary>
    public static ReportDesign? Active { get; set; }

    public static void Write(string path, IReadOnlyList<HostResult> hosts, string scanTitle, ReportDesign? design = null) =>
        File.WriteAllBytes(path, Render(hosts, scanTitle, design));

    public static byte[] Render(IReadOnlyList<HostResult> hosts, string scanTitle, ReportDesign? design = null)
    {
        QuestPDF.Settings.License = LicenseType.Community; // free for open-source projects
        QuestPDF.Settings.UseSystemFonts = true;           // Segoe UI and Consolas ship with Windows
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false;
        var d = design ?? Active ?? ReportDesign.Full();
        var title = d.Title.Length > 0 ? d.Title : scanTitle;
        var live = hosts.Where(h => h.IsAlive).OrderBy(h => h.IpValue).ToList();
        foreach (var h in live.Where(h => h.Evidence.Count == 0)) h.Evidence = EvidenceBuilder.Build(h);
        var m = new Model(live);
        var logo = d.Logo;

        return Document.Create(doc =>
        {
            if (d.Cover) doc.Page(p => Cover(p, d, title, logo, m));
            doc.Page(p =>
            {
                Base(p, d, title, logo);
                p.Content().Column(c =>
                {
                    c.Spacing(12);
                    for (int i = 0; i < d.Blocks.Count; i++)
                    {
                        var b = d.Blocks[i];
                        if (b.Half && Halfable(b) && i + 1 < d.Blocks.Count && d.Blocks[i + 1] is { Half: true } next && Halfable(next))
                        {
                            c.Item().Row(r =>
                            {
                                r.Spacing(12);
                                r.RelativeItem().Column(x => Block(x, d, b, m, half: true));
                                r.RelativeItem().Column(x => Block(x, d, next, m, half: true));
                            });
                            i++;
                        }
                        else if (b.Half && Halfable(b))
                            c.Item().Row(r => { r.Spacing(12); r.RelativeItem().Column(x => Block(x, d, b, m, half: true)); r.RelativeItem(); });
                        else Block(c, d, b, m, half: false);
                    }
                });
            });
        }).WithMetadata(new DocumentMetadata { Title = title, Author = d.Company.Length > 0 ? d.Company : d.PreparedBy, Creator = "D.Orlo's Multi-Net Scanner", Producer = "D.Orlo's Multi-Net Scanner (open source)" })
          .GeneratePdf();
    }

    private static bool Halfable(ReportBlock b) => b.Kind is BlockKind.Chart or BlockKind.Text or BlockKind.Heading;

    private static void Block(ColumnDescriptor c, ReportDesign d, ReportBlock b, Model m, bool half)
    {
        switch (b.Kind)
        {
            case BlockKind.Heading: Heading(c, d, b.Title, b.Text.Length > 0 ? b.Text : null); break;
            case BlockKind.Text: c.Item().Text(b.Text).LineHeight(1.35f); break;
            case BlockKind.Numbers: Numbers(c, m); break;
            case BlockKind.Chart: Chart(c, b, m, half); break;
            case BlockKind.AddressMap: AddressMaps(c, d, b, m); break;
            case BlockKind.Connections: Connections(c, d, b, m); break;
            case BlockKind.WorthALook: WorthALook(c, d, b, m); break;
            case BlockKind.Devices: Inventory(c, d, b, m); break;
            case BlockKind.About: About(c, d, b); break;
            case BlockKind.PageBreak: c.Item().PageBreak(); break;
        }
    }

    // ── Page frame ────────────────────────────────────────────────────────────

    private static void Base(PageDescriptor p, ReportDesign d, string title, byte[]? logo)
    {
        p.Size(d.A4 ? PageSizes.A4 : PageSizes.Letter);
        p.Margin(36);
        p.PageColor(Colors.White);
        p.DefaultTextStyle(t => t.FontSize(9).FontColor(Ink).FontFamily("Segoe UI"));
        p.Header().PaddingBottom(8).BorderBottom(1).BorderColor(Rule).Row(r =>
        {
            if (logo != null) r.ConstantItem(70).Height(20).AlignLeft().AlignMiddle().Image(logo).FitArea();
            r.RelativeItem().PaddingLeft(logo != null ? 8 : 0).AlignMiddle().Text(title).SemiBold().FontSize(10);
            r.AutoItem().AlignMiddle().Text((d.Company.Length > 0 ? d.Company + "  ·  " : "") + $"{DateTime.Now:MMMM d, yyyy}").FontColor(Ink2);
        });
        p.Footer().PaddingTop(6).Row(r =>
        {
            r.RelativeItem().Text(d.PreparedBy.Length > 0 ? $"Prepared by {d.PreparedBy} · D.Orlo's Multi-Net Scanner (open source)" : "D.Orlo's Multi-Net Scanner · open source").FontColor(Ink2).FontSize(8);
            r.AutoItem().Text(t => { t.DefaultTextStyle(s => s.FontSize(8).FontColor(Ink2)); t.Span("Page "); t.CurrentPageNumber(); t.Span(" of "); t.TotalPages(); });
        });
    }

    private static void Cover(PageDescriptor p, ReportDesign d, string title, byte[]? logo, Model m)
    {
        p.Size(d.A4 ? PageSizes.A4 : PageSizes.Letter);
        p.Margin(0);
        p.PageColor(Dark);
        p.DefaultTextStyle(t => t.FontColor("#ffffff").FontFamily("Segoe UI"));
        p.Content().Column(c =>
        {
            c.Item().Height(10).Background(d.Accent);
            if (logo != null)
                c.Item().PaddingHorizontal(54).PaddingTop(40).Height(70).AlignLeft().Background("#ffffff").CornerRadius(8).Padding(10).Image(logo).FitArea();
            c.Item().PaddingHorizontal(54).PaddingTop(logo != null ? 50 : 120).Column(t =>
            {
                t.Spacing(6);
                if (d.Subtitle.Length > 0) t.Item().Text(d.Subtitle.ToUpperInvariant()).FontSize(11).LetterSpacing(0.15f).FontColor("#9fb3c8");
                t.Item().Text(title).FontSize(32).Bold();
                var nets = string.Join("  ·  ", m.Subnets.Select(s => s.Label).Where(l => !title.Contains(l)));
                if (nets.Length > 0) t.Item().Text(nets).FontSize(12).FontColor("#c9d4e0");
                var by = string.Join("  ·  ", new[] { d.Company, d.PreparedBy.Length > 0 ? "Prepared by " + d.PreparedBy : "" }.Where(x => x.Length > 0));
                t.Item().PaddingTop(4).Text($"{DateTime.Now:dddd, MMMM d, yyyy · h:mm tt}" + (by.Length > 0 ? "  ·  " + by : "")).FontSize(10).FontColor("#9fb3c8");
            });
            c.Item().PaddingHorizontal(54).PaddingTop(60).Row(r =>
            {
                r.Spacing(12);
                foreach (var (v, l) in new[] { (m.Hosts.Count, "devices found"), (m.Identified, "identified"), (m.WithModel, "exact models"), (m.PortsInUse, "open ports"), (m.Evidence, "facts gathered") })
                    r.RelativeItem().Background("#1f2a3c").CornerRadius(8).Padding(12).Column(x =>
                    {
                        x.Item().Text(v.ToString("N0")).FontSize(26).Bold();
                        x.Item().Text(l).FontSize(9).FontColor("#9fb3c8");
                    });
            });
            c.Item().PaddingHorizontal(54).PaddingTop(28).Text(
                "Found by ping, ARP, TCP and listening; identified by asking every device the ways it answers: SNMP, the Printer MIB, " +
                "UPnP, Bonjour, NetBIOS, IPP, AirPlay, Cast, Roku, WS-Discovery, MikroTik and Ubiquiti discovery, LLDP and CDP, " +
                "then matched against a device database of tens of thousands of models.")
                .FontSize(10).FontColor("#c9d4e0").LineHeight(1.4f);
            c.Item().ExtendVertical().AlignBottom().PaddingHorizontal(54).PaddingBottom(36)
                .Text("D.Orlo's Multi-Net Scanner  ·  open source, built on the D.Orlo's Network Engine").FontSize(9).FontColor("#7d8ea3");
        });
    }

    private static void Heading(ColumnDescriptor c, ReportDesign d, string title, string? lead = null)
    {
        // A heading never sits alone at the bottom of a page: with less than ~180 pt left, it starts the next one.
        c.Item().EnsureSpace(180).Column(h =>
        {
            h.Spacing(6);
            if (title.Length > 0)
                h.Item().PaddingTop(4).Row(r =>
                {
                    r.ConstantItem(4).Background(d.Accent);
                    r.RelativeItem().PaddingLeft(8).Text(title).FontSize(15).SemiBold();
                });
            if (lead != null) h.Item().Text(lead).FontColor(Ink2).LineHeight(1.3f);
        });
    }

    private static void Card(ColumnDescriptor c, string title, Action<ColumnDescriptor> body) =>
        c.Item().Border(1).BorderColor(Rule).CornerRadius(6).Padding(12).Column(k =>
        {
            k.Spacing(6);
            if (title.Length > 0) k.Item().Text(title).SemiBold().FontSize(10);
            body(k);
        });

    // ── Pieces ────────────────────────────────────────────────────────────────

    private static void Numbers(ColumnDescriptor c, Model m) =>
        c.Item().Row(r =>
        {
            r.Spacing(10);
            foreach (var (v, l) in new[] { (m.Hosts.Count, "live devices"), (m.Identified, "identified"), (m.WithModel, "exact model"), (m.NewCount, "new on this network"), (m.Flagged, "worth a look") })
                r.RelativeItem().Background(Soft).CornerRadius(6).Padding(10).Column(t =>
                {
                    t.Item().Text(v.ToString("N0")).FontSize(20).Bold();
                    t.Item().Text(l).FontColor(Ink2);
                });
        });

    /// <summary>One prebuilt chart over one data source.</summary>
    private static void Chart(ColumnDescriptor c, ReportBlock b, Model m, bool half)
    {
        var data = m.Data(b.Source);
        var title = b.Title.Length > 0 ? b.Title : Names.Source(b.Source);
        int width = half ? 250 : 520;
        Card(c, title, k =>
        {
            if (data.Rows.Count == 0) { k.Item().Text("Nothing to show for this scan.").FontColor(Ink2); return; }
            switch (b.Chart)
            {
                case ChartKind.Donut:
                    var parts = Charts.Fold(data.Rows.Select(r => (r.Label, (int)r.Value)), Math.Clamp(b.Top, 2, 6) - 1);
                    int total = parts.Sum(p => p.Value);
                    int size = half ? 96 : 130;
                    k.Item().Row(x =>
                    {
                        x.ConstantItem(size).Svg(Charts.Donut(parts, total.ToString(), data.Unit, size));
                        x.RelativeItem().PaddingLeft(8).AlignMiddle().Column(l => Legend(l, parts, total));
                    });
                    break;
                case ChartKind.Bars:
                    k.Item().Svg(Charts.Bars(data.Rows.Take(b.Top).Select(r => (r.Label, (int)r.Value)).ToList(), width, half ? 110 : 170));
                    break;
                case ChartKind.Meters:
                    foreach (var r in data.Rows.Take(b.Top))
                    {
                        k.Item().Row(x =>
                        {
                            x.RelativeItem().Text(r.Label).SemiBold().ClampLines(1);
                            x.AutoItem().Text(r.Max > 0 ? data.Percent ? $"{r.Value:0}%" : $"{r.Value:N0} of {r.Max:N0} ({r.Value * 100 / r.Max:0.#}%)" : r.Note ?? $"{r.Value:N0}").FontColor(Ink2);
                        });
                        if (r.Max > 0) k.Item().Svg(Charts.Meter(r.Value / r.Max, width - 24));
                    }
                    break;
                case ChartKind.Table:
                    double sum = data.Rows.Sum(r => r.Value);
                    k.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cd => { cd.RelativeColumn(3); cd.ConstantColumn(50); cd.ConstantColumn(50); });
                        Header(t, Names.Source(b.Source), data.Percent ? "Level" : "Count", data.Percent ? "" : "Share");
                        foreach (var r in data.Rows.Take(b.Top))
                            Cells(t, r.Label, data.Percent ? (r.Max > 0 ? $"{r.Value:0}%" : r.Note ?? "") : $"{r.Value:N0}", data.Percent || sum <= 0 ? "" : $"{r.Value * 100 / sum:0}%");
                    });
                    break;
            }
        });
    }

    private static void Legend(ColumnDescriptor c, IEnumerable<(string Label, int Value, string Color)> parts, int total)
    {
        foreach (var (label, value, color) in parts.Where(p => p.Value > 0))
            c.Item().Row(r =>
            {
                r.ConstantItem(10).Height(10).Background(color).CornerRadius(2);
                r.RelativeItem().PaddingLeft(6).Text(label).FontSize(8).ClampLines(1);
                r.ConstantItem(44).AlignRight().Text($"{value}  ({(total > 0 ? value * 100.0 / total : 0):0}%)").FontSize(8).FontColor(Ink2);
            });
    }

    private static void AddressMaps(ColumnDescriptor c, ReportDesign d, ReportBlock b, Model m)
    {
        var blocks = m.Hosts.Select(h => h.IpValue & 0xFFFFFF00).Distinct().OrderBy(x => x).Take(8).ToList();
        foreach (var (block, i) in blocks.Select((x, i) => (x, i)))
        {
            if (i > 0) c.Item().PageBreak();
            c.Item().ShowEntire().Column(x =>
            {
                x.Spacing(8);
                if (i == 0) Heading(x, d, b.Title, "Every address of each /24 that was scanned. Blue: a device answered. Orange: new on this network. Red: worth a look. The tag names the kind of device.");
                var used = m.Hosts.Where(h => (h.IpValue & 0xFFFFFF00) == block).ToDictionary(h => h.IpValue, h => (Tag(h.DeviceType), h.IsNew, m.Looks.ContainsKey(h)));
                x.Item().Text($"{IpUtil.ToText(block)}/24 · {used.Count} in use, {256 - used.Count} free").SemiBold();
                x.Item().AlignCenter().Svg(Charts.AddressMap(block, used, 30));
            });
        }
    }

    private static void Connections(ColumnDescriptor c, ReportDesign d, ReportBlock b, Model m)
    {
        Heading(c, d, b.Title, "Routers come from this PC's routing table; switch ports from the switches' own MAC address tables (SNMP, read-only); neighbors from the LLDP and CDP announcements switches, phones and access points send.");
        var routers = m.Hosts.Where(h => h.IsGateway).Select(h => $"{(h.Name.Length > 0 ? h.Name.Split('.')[0] : "Router")}\n{h.Ip}").ToList();
        var bySwitch = m.Hosts.Where(h => h.Location != null).GroupBy(h => h.Location!.SwitchName).OrderBy(g => g.Key).ToList();
        var branches = bySwitch.Take(4).Select(g => (Name: g.Key, Groups: (IReadOnlyList<(string, int)>)Groups(g))).ToList();
        var unplaced = m.Hosts.Where(h => h.Location == null && !h.IsGateway).ToList();
        if (unplaced.Count > 0) branches.Add((bySwitch.Count > 0 ? "Not placed / Wi-Fi" : "This network", Groups(unplaced)));
        c.Item().AlignCenter().Svg(Charts.Topology(routers, branches, 520));

        if (bySwitch.Count > 0)
            Card(c, "Switch ports", k => k.Item().Table(t =>
            {
                t.ColumnsDefinition(cd => { cd.RelativeColumn(2); cd.RelativeColumn(2); cd.ConstantColumn(40); cd.RelativeColumn(4); });
                Header(t, "Switch", "Port", "VLAN", "Devices");
                foreach (var g in bySwitch)
                    foreach (var port in g.GroupBy(h => (h.Location!.Port, h.Location.Vlan)).OrderBy(p => p.Key.Port, StringComparer.OrdinalIgnoreCase))
                        Cells(t, g.Key, port.Key.Port, port.Key.Vlan?.ToString() ?? "", string.Join(", ", port.Select(h => $"{h.Ip} {h.Name}".Trim())));
            }));
        var neighbors = m.Hosts.SelectMany(h => h.Discovery.Where(x => x.Source is "LLDP" or "CDP").Select(x => (h, x))).ToList();
        if (neighbors.Count > 0)
            Card(c, "LLDP / CDP neighbors", k => k.Item().Table(t =>
            {
                t.ColumnsDefinition(cd => { cd.ConstantColumn(90); cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(); });
                Header(t, "Address", "Name", "Model", "Announced");
                foreach (var (h, x) in neighbors) Cells(t, h.Ip, x.Name ?? "", x.MakerModel ?? "", x.Detail ?? "");
            }));
        var shared = m.Hosts.Where(h => h.MacValue != null).GroupBy(h => h.MacValue).Where(g => g.Count() > 1).ToList();
        if (shared.Count > 0)
            c.Item().Text("One MAC, several addresses: " + string.Join("; ", shared.Select(g => $"{g.First().Mac} → {string.Join(", ", g.Select(h => h.Ip))}")) +
                          " (normal for routers and firewalls with several networks).").FontColor(Ink2);
    }

    private static void WorthALook(ColumnDescriptor c, ReportDesign d, ReportBlock b, Model m)
    {
        Heading(c, d, b.Title, "Things the scan noticed on the way. This isn't a security audit: it only reports what devices showed while being identified.");
        if (m.Findings.Count == 0) { c.Item().Text("Nothing stood out.").FontColor(Ink2); return; }
        c.Item().Table(t =>
        {
            t.ColumnsDefinition(cd => { cd.ConstantColumn(58); cd.RelativeColumn(3); cd.RelativeColumn(4); });
            Header(t, "", "Finding", "Devices");
            foreach (var f in m.Findings)
            {
                t.Cell().PaddingVertical(4).AlignMiddle().Element(x =>
                    x.Background(f.Check ? Charts.Critical : Charts.Warning).CornerRadius(3).PaddingHorizontal(4).PaddingVertical(1)
                     .Text(f.Check ? "! CHECK" : "i NOTE").FontSize(7).Bold().FontColor(f.Check ? "#ffffff" : Ink));
                t.Cell().PaddingVertical(4).Column(x => { x.Item().Text(f.Title).SemiBold(); x.Item().Text(f.Why).FontColor(Ink2).FontSize(8); });
                t.Cell().PaddingVertical(4).Text(string.Join(", ", f.Hosts.Take(12).Select(h => h.Ip)) + (f.Hosts.Count > 12 ? $" and {f.Hosts.Count - 12} more" : ""));
            }
        });
    }

    private static void Inventory(ColumnDescriptor c, ReportDesign d, ReportBlock b, Model m)
    {
        Heading(c, d, b.Title, $"{m.Hosts.Count} devices, by address.");
        foreach (var h in m.Hosts)
            c.Item().ShowEntire().Element(box => box.Border(1).BorderColor(Rule).CornerRadius(6).Column(k =>
            {
                k.Item().Background(Soft).PaddingHorizontal(10).PaddingVertical(6).Row(r =>
                {
                    r.ConstantItem(96).Text(h.Ip).FontFamily(Mono).SemiBold().FontSize(10);
                    r.RelativeItem().Text(h.Name.Length > 0 ? h.Name : "(no name)").SemiBold().FontSize(10);
                    r.AutoItem().Text(h.DeviceTypeName.Length > 0 ? $"{h.DeviceTypeName} · {h.DeviceConfidence}" : "Unidentified").FontColor(Ink2);
                    foreach (var badge in h.Badges.Take(4))
                        r.AutoItem().PaddingLeft(4).Element(x => x.Background(badge.Warn ? Charts.Critical : d.Accent).CornerRadius(3).PaddingHorizontal(4)
                            .Text(badge.Text).FontSize(7).Bold().FontColor("#ffffff"));
                });
                k.Item().Padding(10).Column(body =>
                {
                    body.Spacing(4);
                    body.Item().Row(r =>
                    {
                        r.Spacing(14);
                        r.RelativeItem().Column(x => Facts(x, Left(h)));
                        r.RelativeItem().Column(x => Facts(x, Right(h)));
                    });
                    if (h.Printer is { Supplies.Count: > 0 } pr)
                        body.Item().Row(r =>
                        {
                            r.ConstantItem(80).Text("Supplies").FontColor(Ink2);
                            r.RelativeItem().Column(s =>
                            {
                                foreach (var sup in pr.Supplies)
                                    s.Item().Row(x =>
                                    {
                                        x.ConstantItem(140).Text(sup.Name).FontSize(8);
                                        if (sup.Percent is int pct) { x.ConstantItem(120).AlignMiddle().Svg(Charts.Meter(pct / 100.0, 120, 6)); x.AutoItem().PaddingLeft(6).Text($"{pct}%").FontSize(8); }
                                        else x.AutoItem().Text(sup.Note ?? "level not reported").FontSize(8).FontColor(Ink2);
                                    });
                            });
                        });
                    if (h.OpenPorts.Count > 0)
                        body.Item().Row(r =>
                        {
                            r.ConstantItem(80).Text("Open ports").FontColor(Ink2);
                            r.RelativeItem().Text(string.Join("  ·  ", h.OpenPorts.Select(p => PortDatabase.Shared.Short(p) is { } s ? $"{p} {s}" : p.ToString())));
                        });
                    var why = h.TypeVotes.Where(v => v.Type == h.DeviceType && v.Weight > 0).OrderByDescending(v => v.Weight).Select(v => v.Reason).Distinct().Take(4).ToList();
                    if (why.Count > 0)
                        body.Item().Row(r =>
                        {
                            r.ConstantItem(80).Text("Why we think so").FontColor(Ink2);
                            r.RelativeItem().Text(string.Join("  ·  ", why));
                        });
                    if (b.Evidence && h.Evidence.Count > 0)
                        body.Item().PaddingTop(2).Table(t =>
                        {
                            t.ColumnsDefinition(cd => { cd.ConstantColumn(70); cd.RelativeColumn(3); cd.RelativeColumn(3); cd.ConstantColumn(40); });
                            Header(t, "Fact", "Value", "Source", "Conf.");
                            foreach (var e in h.Evidence.Where(e => e.Fact is not (DOrlos.Network.Facts.FoundBy or DOrlos.Network.Facts.Type)).OrderByDescending(e => e.Confidence).Take(10))
                                Cells(t, e.Fact, e.Value, e.Source, $"{e.Confidence}");
                        });
                });
            }));
    }

    private static void About(ColumnDescriptor c, ReportDesign d, ReportBlock b)
    {
        Heading(c, d, b.Title);
        c.Item().Text(
            "Made by D.Orlo's Multi-Net Scanner, free and open source. Everything here was read from devices that answered on the network: " +
            "nothing was logged into, changed or exploited, and SNMP passwords and communities are never written into reports or scan files. " +
            "Device models come from a database built from makers' MIB files, the IANA enterprise registry and open-source projects; " +
            "every fact keeps its source so it can be checked.").LineHeight(1.35f).FontColor(Ink2);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static void Header(TableDescriptor t, params string[] heads) =>
        t.Header(h => { foreach (var x in heads) h.Cell().BorderBottom(1).BorderColor(Rule).PaddingVertical(3).Text(x).SemiBold().FontSize(8).FontColor(Ink2); });

    private static void Cells(TableDescriptor t, params string[] values)
    {
        foreach (var v in values) t.Cell().BorderBottom(0.5f).BorderColor("#f0f0f0").PaddingVertical(3).PaddingRight(4).Text(v).FontSize(8);
    }

    private static void Facts(ColumnDescriptor c, IEnumerable<(string Label, string? Value)> rows)
    {
        foreach (var (label, value) in rows)
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            c.Item().Row(r => { r.ConstantItem(80).Text(label).FontColor(Ink2); r.RelativeItem().Text(value); });
        }
    }

    private static IEnumerable<(string, string?)> Left(HostResult h) =>
    [
        ("MAC", h.Mac is null ? null : h.Mac + (h.RandomizedMac ? " (private)" : "")),
        ("Maker", h.Vendor),
        ("Model", h.Model.Length > 0 ? h.Model : null),
        ("Serial", h.Printer?.Serial ?? h.Discovery.Select(x => x.Serial).FirstOrDefault(s => !string.IsNullOrEmpty(s))),
        ("Firmware", h.Discovery.Select(x => x.Firmware).FirstOrDefault(s => !string.IsNullOrEmpty(s))),
        ("Pages printed", h.Printer?.PageCount is long pc ? pc.ToString("N0") : null),
        ("OS", h.OsGuess),
    ];

    private static IEnumerable<(string, string?)> Right(HostResult h) =>
    [
        ("Names", string.Join(" · ", new[] { h.DnsName, h.NetBiosName, h.MdnsName, h.Snmp?.Name, h.Upnp?.FriendlyName }.Where(x => !string.IsNullOrEmpty(x)).Distinct())),
        ("Switch port", h.Location?.ToString()),
        ("Location", h.Snmp?.Location),
        ("Found by", h.FoundByText),
        ("Seen before", h.KnownNote),
        ("SNMP", h.SnmpAccess),
        ("IPv6", h.Ipv6.Count > 0 ? string.Join(", ", h.Ipv6.Take(2)) : null),
        ("Ping", h.PingMs is null ? null : $"{h.PingText} · TTL {h.Ttl}"),
    ];

    private static List<(string, int)> Groups(IEnumerable<HostResult> hosts) =>
        hosts.GroupBy(h => h.DeviceTypeName.Length > 0 ? h.DeviceTypeName : "Unidentified").OrderByDescending(g => g.Count()).Take(7).Select(g => (g.Key, g.Count())).ToList();

    private static string Tag(DeviceType t) => t switch
    {
        DeviceType.Router => "RTR", DeviceType.Firewall => "FW", DeviceType.NetworkEquipment => "NET", DeviceType.Printer => "PRN",
        DeviceType.PC => "PC", DeviceType.ThisComputer => "YOU", DeviceType.Server => "SRV", DeviceType.Nas => "NAS",
        DeviceType.TvMedia => "TV", DeviceType.PhoneTablet => "PHN", DeviceType.SecurityCamera => "CAM", DeviceType.Nvr => "NVR",
        DeviceType.IpPhone => "VOIP", DeviceType.SmartHome => "IOT", DeviceType.SmartSpeaker => "SPK", DeviceType.Unknown => "?",
        _ => t.ToString().Length > 4 ? t.ToString()[..4].ToUpperInvariant() : t.ToString().ToUpperInvariant(),
    };

    // ── The numbers behind the report ─────────────────────────────────────────

    internal sealed record Finding(string Title, string Why, bool Check, List<HostResult> Hosts);
    internal sealed record Subnet(string Label, long? Size, int Live);
    /// <summary>One chart row: a count (Max = the whole it's part of) or a level in percent.</summary>
    internal sealed record Row(string Label, double Value, double Max = 0, string? Note = null);
    internal sealed record Series(List<Row> Rows, string Unit = "devices", bool Percent = false);

    internal sealed class Model
    {
        public readonly List<HostResult> Hosts;
        public readonly List<Subnet> Subnets;
        public readonly int Identified, WithModel, NewCount, PortsInUse, Evidence, Flagged;
        public readonly List<Finding> Findings;
        public readonly Dictionary<HostResult, bool> Looks = [];

        public Model(List<HostResult> hosts)
        {
            Hosts = hosts;
            Subnets = hosts.GroupBy(h => string.IsNullOrEmpty(h.Subnet) ? "Scanned addresses" : h.Subnet)
                .Select(g => new Subnet(g.Key, TargetParser.ParseOne(g.Key)?.Count, g.Count())).ToList();
            Identified = hosts.Count(h => h.DeviceType != DeviceType.Unknown);
            WithModel = hosts.Count(h => h.Model.Length > 0);
            NewCount = hosts.Count(h => h.IsNew);
            PortsInUse = hosts.Sum(h => h.OpenPorts.Count);
            Evidence = hosts.Sum(h => h.Evidence.Count);
            Findings = BuildFindings(hosts);
            foreach (var f in Findings.Where(f => f.Check)) foreach (var h in f.Hosts) Looks[h] = true;
            Flagged = Findings.Where(f => f.Title != NewTitle).SelectMany(f => f.Hosts).Distinct().Count();
        }

        /// <summary>The rows behind a chart, largest first unless the order means something.</summary>
        public Series Data(DataSource s)
        {
            int n = Hosts.Count;
            Series Counts(IEnumerable<string?> items) => new(items.Where(x => !string.IsNullOrEmpty(x)).GroupBy(x => x!)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => new Row(g.Key, g.Count(), n)).ToList());
            switch (s)
            {
                case DataSource.DeviceTypes: return Counts(Hosts.Select(h => h.DeviceTypeName.Length > 0 ? h.DeviceTypeName : "Unidentified"));
                case DataSource.Makers: return Counts(Hosts.Select(h => h.RandomizedMac ? "Private MAC" : h.VendorShort ?? h.Vendor));
                case DataSource.Services: return Counts(Hosts.SelectMany(h => h.OpenPorts.Select(p => PortDatabase.Shared.Short(p) is { } sv ? $"{p} {sv}" : p.ToString())));
                case DataSource.OperatingSystems: return Counts(Hosts.Select(h => SimpleOs(h.OsGuess)));
                case DataSource.FoundBy: return Counts(Hosts.SelectMany(h => h.FoundBy));
                case DataSource.Confidence: return Counts(Hosts.Select(h => h.DeviceConfidence is { Length: > 0 } c ? c + " confidence" : null));
                case DataSource.NewVsKnown: return new([new("Seen before", Hosts.Count(h => !h.IsNew), n), new("New on this network", NewCount, n)]);
                case DataSource.ChecksAnswered:
                    return new(new List<(string, int)>
                    {
                        ("SNMP", Hosts.Count(h => h.Snmp != null)), ("Printer MIB", Hosts.Count(h => h.Printer != null)),
                        ("UPnP", Hosts.Count(h => h.Upnp != null)), ("Bonjour (mDNS)", Hosts.Count(h => h.MdnsName != null)),
                        ("NetBIOS", Hosts.Count(h => h.NetBiosName != null)), ("DNS name", Hosts.Count(h => h.DnsName != null)),
                        ("Web page", Hosts.Count(h => h.Web.Count > 0)), ("Service greeting", Hosts.Count(h => h.Banners.Count > 0)),
                    }.Concat(Hosts.SelectMany(h => h.Discovery.Select(x => x.Source).Distinct()).GroupBy(x => x).Select(g => (g.Key, g.Count())))
                     .Where(x => x.Item2 > 0).OrderByDescending(x => x.Item2).Select(x => new Row(x.Item1, x.Item2, n)).ToList());
                case DataSource.IdentificationDepth:
                    bool Exact(HostResult h) => h.SnmpIdentity?.Match == SnmpMatch.Model || h.Printer?.Model != null || h.Discovery.Any(x => !string.IsNullOrEmpty(x.Model)) || h.Upnp?.Model != null;
                    int exact = Hosts.Count(Exact);
                    int sure = Hosts.Count(h => !Exact(h) && h.DeviceType != DeviceType.Unknown && h.DeviceConfidence is "High" or "Medium");
                    int unknown = Hosts.Count(h => h.DeviceType == DeviceType.Unknown);
                    return new([new("Exact model", exact, n), new("Kind of device, sure", sure, n), new("Kind of device, likely", Math.Max(0, n - exact - sure - unknown), n), new("Unidentified", unknown, n)]);
                case DataSource.SubnetUsage:
                    return new(Subnets.Select(x => new Row(x.Label, x.Live, x.Size ?? 0)).ToList(), "addresses");
                case DataSource.PrinterSupplies:
                    return new(Hosts.Where(h => h.Printer != null).SelectMany(h => h.Printer!.Supplies.Select(sp =>
                        new Row($"{(h.Name.Length > 0 ? h.Name.Split('.')[0] : h.Ip)} · {sp.Name}", sp.Percent ?? 0, sp.Percent != null ? 100 : 0, sp.Note ?? "level not reported"))).ToList(), "supplies", Percent: true);
                default: return new([]);
            }
        }

        private static string? SimpleOs(string? os) => os switch
        {
            null or "" => null,
            _ when os.Contains("Windows", StringComparison.OrdinalIgnoreCase) => "Windows",
            _ when os.Contains("Linux", StringComparison.OrdinalIgnoreCase) => "Linux",
            _ when os.Contains("Android", StringComparison.OrdinalIgnoreCase) => "Android",
            _ when os.Contains("iOS", StringComparison.OrdinalIgnoreCase) || os.Contains("iPadOS", StringComparison.OrdinalIgnoreCase) => "iOS / iPadOS",
            _ when os.Contains("mac", StringComparison.OrdinalIgnoreCase) => "macOS",
            _ => os.Split(' ', 2)[0],
        };

        private const string NewTitle = "New on this network";

        private static List<Finding> BuildFindings(List<HostResult> hosts)
        {
            var list = new List<Finding>();
            void Add(string title, string why, bool check, IEnumerable<HostResult> who)
            {
                var l = who.ToList();
                if (l.Count > 0) list.Add(new Finding(title, why, check, l));
            }
            Add("Address conflict or a second router", "Two devices claimed the same address, or something else answered for the router.", true, hosts.Where(h => h.IpConflict != null));
            Add("Telnet is open", "Telnet sends passwords as plain text; SSH does the same job safely.", true, hosts.Where(h => h.OpenPorts.Contains(23)));
            Add("FTP is open", "FTP logins travel as plain text.", false, hosts.Where(h => h.OpenPorts.Contains(21)));
            Add("Answers SNMP v1/v2c", "Community strings travel as plain text; SNMPv3 encrypts them.", false, hosts.Where(h => h.SnmpAccess is { } a && !a.StartsWith("v3", StringComparison.OrdinalIgnoreCase)));
            Add("Admin page without HTTPS", "The device's web page answers on HTTP only, so its login isn't encrypted.", false,
                hosts.Where(h => h.DeviceType is DeviceType.Router or DeviceType.Firewall or DeviceType.NetworkEquipment or DeviceType.Printer or DeviceType.SecurityCamera or DeviceType.Nvr
                                 && h.OpenPorts.Contains(80) && !h.OpenPorts.Contains(443)));
            Add("Remote desktop reachable", "RDP or VNC answers; fine when intended, worth knowing when not.", false, hosts.Where(h => !h.IsThisPc && (h.OpenPorts.Contains(3389) || h.OpenPorts.Contains(5900))));
            Add("Shared folders visible", "Folders anyone on the network can list.", false, hosts.Where(h => !h.IsThisPc && h.Shares.Count > 0));
            Add("Router lets devices open ports (UPnP)", "Apps can open ports in the router on their own.", false, hosts.Where(h => h.IsGateway && h.Upnp?.DeviceType?.Contains("InternetGatewayDevice", StringComparison.OrdinalIgnoreCase) == true));
            Add("Imported report disagrees", "Another tool's report says something different about these devices.", false, hosts.Where(h => h.Conflict != null));
            Add(NewTitle, "Never seen by this PC before this scan.", false, hosts.Where(h => h.IsNew));
            return list;
        }
    }
}
