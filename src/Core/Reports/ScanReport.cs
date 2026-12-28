using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MultiNetScanner.Core;

/// <summary>
/// Draws a <see cref="ReportDesign"/> as a PDF: its pieces in order, two half-width pieces side by side, charts from
/// the chosen data source. Built from the scan results alone, offline.
/// </summary>
public static partial class ScanReport
{
    private const string Dark = "#111827", Ink = Charts.Ink, Ink2 = Charts.Ink2, Rule = "#e6e6e6", Soft = "#f5f7fa";
    private const string Mono = "Consolas";

    /// <summary>The design the app has selected; used when no design is passed.</summary>
    public static ReportDesign? Active { get; set; }

    /// <summary>
    /// The prefix of the invisible links a tagged render puts around each part of the report, so the designer can find
    /// where every part landed on the page (see <see cref="PdfLinks"/>). Exported PDFs are never tagged.
    /// </summary>
    public const string TagPrefix = "mns-part:";
    [ThreadStatic] private static bool _tagged;

    /// <summary>Wraps a part in an invisible link naming it, when rendering for the designer.</summary>
    private static IContainer Part(this IContainer c, string id) => _tagged ? c.Hyperlink(TagPrefix + id) : c;

    public static void Write(string path, IReadOnlyList<HostResult> hosts, string scanTitle, ReportDesign? design = null) =>
        File.WriteAllBytes(path, Render(hosts, scanTitle, design));

    public static byte[] Render(IReadOnlyList<HostResult> hosts, string scanTitle, ReportDesign? design = null, bool tagged = false)
    {
        _tagged = tagged;
        try { return Draw(hosts, scanTitle, design); }
        finally { _tagged = false; }
    }

    /// <summary>Which piece sits beside which: a half-width piece pairs with the next one when that is half-width too.
    /// Returns the partner's index, or -1.</summary>
    public static int Partner(IReadOnlyList<ReportBlock> blocks, int index)
    {
        for (int i = 0; i < blocks.Count; i++)
        {
            if (!(blocks[i].Half && Halfable(blocks[i]))) continue;
            if (i + 1 < blocks.Count && blocks[i + 1].Half && Halfable(blocks[i + 1]))
            {
                if (index == i) return i + 1;
                if (index == i + 1) return i;
                i++;
            }
        }
        return -1;
    }

    private static byte[] Draw(IReadOnlyList<HostResult> hosts, string scanTitle, ReportDesign? design)
    {
        QuestPDF.Settings.License = LicenseType.Community; // free for open-source projects
        QuestPDF.Settings.UseSystemFonts = true;           // Segoe UI and Consolas ship with Windows
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false;
        var d = design ?? Active ?? ReportDesign.Standard();
        var title = d.Title.Length > 0 ? d.Title : scanTitle;
        var live = hosts.Where(h => h.IsAlive).OrderBy(h => h.IpValue).ToList();
        foreach (var h in live.Where(h => h.Evidence.Count == 0)) h.Evidence = HostClassifier.Evidence(h);
        var m = new Model(live);
        var logo = d.ShownLogo;
        if (d.Style == ReportStyle.Modern) return DrawModern(d, title, logo, m);

        return Document.Create(doc =>
        {
            if (d.Cover) doc.Page(p => Cover(p, d, title, logo, m));
            doc.Page(p =>
            {
                Base(p, d, title, logo);
                p.Content().Column(c =>
                {
                    c.Spacing(12);
                    if (d.Blocks.Count == 0)
                        c.Item().Part("empty").Height(160).Border(1).BorderColor(Rule).CornerRadius(8).AlignCenter().AlignMiddle()
                            .Text("Drag a widget here to start the report.").FontColor(Ink2).FontSize(12);
                    for (int i = 0; i < d.Blocks.Count; i++)
                    {
                        var b = d.Blocks[i];
                        int at = i;
                        void One(IContainer x, ReportBlock blk, int index, bool half) =>
                            x.Part($"b{index}").Column(k => { k.Spacing(12); Block(k, d, blk, m, half, $"b{index}"); });
                        if (Partner(d.Blocks, i) == i + 1)
                        {
                            var next = d.Blocks[i + 1];
                            c.Item().Row(r =>
                            {
                                r.Spacing(12);
                                One(r.RelativeItem(), b, at, true);
                                One(r.RelativeItem(), next, at + 1, true);
                            });
                            i++;
                        }
                        else if (b.Half && Halfable(b))
                            c.Item().Row(r => { r.Spacing(12); One(r.RelativeItem(), b, at, true); r.RelativeItem(); });
                        else One(c.Item(), b, at, false);
                    }
                });
            });
        }).WithMetadata(new DocumentMetadata { Title = title, Author = d.Company.Length > 0 ? d.Company : d.PreparedBy, Creator = "D.Orlo's Multi-Net Scanner", Producer = "D.Orlo's Multi-Net Scanner (open source)" })
          .GeneratePdf();
    }

    /// <summary>The pieces that can sit half-width, two in a row.</summary>
    public static bool Halfable(ReportBlock b) => b.Kind is BlockKind.Chart or BlockKind.Text or BlockKind.Heading;

    private static void Block(ColumnDescriptor c, ReportDesign d, ReportBlock b, Model m, bool half, string id)
    {
        switch (b.Kind)
        {
            case BlockKind.Heading: Heading(c, d, b.Title, b.Text.Length > 0 ? b.Text : null, id, b); break;
            case BlockKind.Text:
                if (b.Title.Length > 0) c.Item().Part(id + ".title").Text(b.Title).FontSize(12).SemiBold();
                c.Item().Part(id + ".text").Element(x => Aligned(x, b)).Text(t => Styled(t.Span(b.Text.Length > 0 ? b.Text : " "), b, 9).LineHeight(1.35f));
                break;
            case BlockKind.Numbers: Numbers(c, m); break;
            case BlockKind.Chart: Chart(c, b, m, half, id); break;
            case BlockKind.AddressMap: AddressMaps(c, d, b, m, id); break;
            case BlockKind.Connections: Connections(c, d, b, m, id); break;
            case BlockKind.WorthALook: WorthALook(c, d, b, m, id); break;
            case BlockKind.Devices: Inventory(c, d, b, m, id); break;
            case BlockKind.About: About(c, d, b, id); break;
            case BlockKind.Engine: Engine(c, d, b, m, id); break;
            case BlockKind.PageBreak:
                if (_tagged) c.Item().Height(1); // something for the designer to find
                c.Item().PageBreak();
                break;
        }
    }

    private static IContainer Aligned(IContainer x, ReportBlock b) => b.Align switch
    {
        TextAlign.Center => x.AlignCenter(), TextAlign.Right => x.AlignRight(), _ => x.AlignLeft(),
    };

    /// <summary>A piece's own text style: size, colour and weight, over the usual ones.</summary>
    private static TextSpanDescriptor Styled(TextSpanDescriptor t, ReportBlock b, float size, string? color = null, bool bold = false)
    {
        t.FontSize(b.Size > 0 ? (float)b.Size : size);
        if (b.Color.Length > 0) t.FontColor(b.Color); else if (color != null) t.FontColor(color);
        if (b.Bold || bold) t.SemiBold();
        return t;
    }

    // ── Page frame ────────────────────────────────────────────────────────────

    private static void Base(PageDescriptor p, ReportDesign d, string title, byte[]? logo)
    {
        p.Size(d.A4 ? PageSizes.A4 : PageSizes.Letter);
        p.Margin(36);
        p.PageColor(Colors.White);
        p.DefaultTextStyle(t => t.FontSize(9).FontColor(Ink).FontFamily(d.Font, "Segoe UI"));
        p.Header().Part("header").PaddingBottom(8).BorderBottom(1).BorderColor(Rule).Row(r =>
        {
            if (logo != null) r.ConstantItem(LogoWidth(logo, 20, 90)).Height(20).AlignLeft().AlignMiddle().Image(logo).FitArea();
            r.RelativeItem().PaddingLeft(logo != null ? 8 : 0).AlignMiddle().Text(title).SemiBold().FontSize(10);
            r.AutoItem().AlignMiddle().Text((d.Company.Length > 0 ? d.Company + "  ·  " : "") + $"{DateTime.Now:MMMM d, yyyy}").FontColor(Ink2);
        });
        p.Footer().Part("footer").PaddingTop(6).Row(r =>
        {
            r.RelativeItem().Text(d.PreparedBy.Length > 0 ? $"Prepared by {d.PreparedBy} · D.Orlo's Multi-Net Scanner (open source)" : "D.Orlo's Multi-Net Scanner · open source").FontColor(Ink2).FontSize(8);
            r.AutoItem().Text(t => { t.DefaultTextStyle(s => s.FontSize(8).FontColor(Ink2)); t.Span("Page "); t.CurrentPageNumber(); t.Span(" of "); t.TotalPages(); });
        });
    }

    /// <summary>How wide a logo is at a given height, kept between that height and a cap.</summary>
    private static float LogoWidth(byte[] logo, float height, float max)
    {
        var (w, h) = PictureSize(logo);
        return w > 0 && h > 0 ? Math.Clamp(height * w / h, height, max) : height * 2;
    }

    /// <summary>A PNG's or JPEG's size in pixels, read from its header; (0, 0) when it can't tell.</summary>
    internal static (int Width, int Height) PictureSize(byte[] b)
    {
        if (b.Length > 24 && b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G')
            return ((b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19], (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23]);
        if (b.Length > 4 && b[0] == 0xFF && b[1] == 0xD8)
            for (int i = 2; i + 9 < b.Length;)
            {
                if (b[i] != 0xFF) { i++; continue; }
                byte marker = b[i + 1];
                int len = (b[i + 2] << 8) | b[i + 3];
                if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                    return ((b[i + 7] << 8) | b[i + 8], (b[i + 5] << 8) | b[i + 6]);
                i += 2 + len;
            }
        return (0, 0);
    }

    private static void Cover(PageDescriptor p, ReportDesign d, string title, byte[]? logo, Model m)
    {
        p.Size(d.A4 ? PageSizes.A4 : PageSizes.Letter);
        p.Margin(0);
        p.PageColor(Dark);
        p.DefaultTextStyle(t => t.FontColor("#ffffff").FontFamily(d.Font, "Segoe UI"));
        p.Content().Part("cover").Column(c =>
        {
            c.Item().Height(10).Background(d.Accent);
            // The maker's mark: logo, then the product name big and bold. Both can be changed in the designer.
            c.Item().PaddingHorizontal(54).PaddingTop(logo != null ? 56 : 96).Column(top =>
            {
                top.Spacing(18);
                if (logo != null)
                    top.Item().AlignLeft().Part("cover.logo").Width(92).Height(92).Background("#ffffff").CornerRadius(18).Padding(12).Image(logo).FitArea();
                if (d.Brand.Length > 0)
                    top.Item().AlignLeft().Part("cover.brand").Text(d.Brand).FontSize(38).ExtraBold().LineHeight(1.05f);
                top.Item().Width(64).Height(4).Background(d.Accent).CornerRadius(2);
            });
            c.Item().PaddingHorizontal(54).PaddingTop(34).Column(t =>
            {
                t.Spacing(6);
                if (d.Subtitle.Length > 0) t.Item().AlignLeft().Part("cover.subtitle").Text(d.Subtitle.ToUpperInvariant()).FontSize(11).LetterSpacing(0.15f).FontColor("#9fb3c8");
                t.Item().AlignLeft().Part("cover.title").Text(title).FontSize(24).SemiBold();
                var nets = string.Join("  ·  ", m.Subnets.Select(s => s.Label).Where(l => !title.Contains(l)));
                if (nets.Length > 0) t.Item().Text(nets).FontSize(12).FontColor("#c9d4e0");
                var by = string.Join("  ·  ", new[] { d.Company, d.PreparedBy.Length > 0 ? "Prepared by " + d.PreparedBy : "" }.Where(x => x.Length > 0));
                t.Item().AlignLeft().Part("cover.by").PaddingTop(4).Text($"{DateTime.Now:dddd, MMMM d, yyyy · h:mm tt}" + (by.Length > 0 ? "  ·  " + by : "")).FontSize(10).FontColor("#9fb3c8");
            });
            c.Item().Part("cover.numbers").PaddingHorizontal(54).PaddingTop(44).Row(r =>
            {
                r.Spacing(12);
                foreach (var (v, l) in new[] { (m.Hosts.Count, "devices found"), (m.Identified, "identified"), (m.WithModel, "exact models"), (m.PortsInUse, "open ports"), (m.Evidence, "facts gathered") })
                    r.RelativeItem().Background("#1f2a3c").CornerRadius(8).Padding(12).Column(x =>
                    {
                        x.Item().Text(v.ToString("N0")).FontSize(26).Bold();
                        x.Item().Text(l).FontSize(9).FontColor("#9fb3c8");
                    });
            });
            if (d.CoverText.Length > 0)
                c.Item().PaddingHorizontal(54).PaddingTop(28).Part("cover.text").Text(d.CoverText).FontSize(10).FontColor("#c9d4e0").LineHeight(1.4f);
            c.Item().ExtendVertical().AlignBottom().PaddingHorizontal(54).PaddingBottom(36)
                .Text("Made with D.Orlo's Multi-Net Scanner  ·  open source, built on the D.Orlo's Network Engine").FontSize(9).FontColor("#7d8ea3");
        });
    }

    private static void Heading(ColumnDescriptor c, ReportDesign d, string title, string? lead = null, string? id = null, ReportBlock? style = null)
    {
        style ??= new ReportBlock();
        // A heading never sits alone at the bottom of a page: with less than ~180 pt left, it starts the next one.
        c.Item().EnsureSpace(180).Column(h =>
        {
            h.Spacing(6);
            if (title.Length > 0)
                h.Item().Element(x => id != null ? x.Part(id + ".title") : x).PaddingTop(4).Row(r =>
                {
                    r.ConstantItem(4).Background(d.Accent);
                    r.RelativeItem().PaddingLeft(8).Element(x => Aligned(x, style)).Text(t => Styled(t.Span(title), style, 15, bold: true));
                });
            if (lead != null) h.Item().Element(x => id != null ? x.Part(id + ".text") : x).Text(lead).FontColor(Ink2).LineHeight(1.3f);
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
            foreach (var (v, l) in new[] { (m.Hosts.Count, "live devices"), (m.Identified, "identified"), (m.WithModel, "exact model"), (m.NewCount, "new on this network"), (m.Flagged, "findings") })
                r.RelativeItem().Background(Soft).CornerRadius(6).Padding(10).Column(t =>
                {
                    t.Item().Text(v.ToString("N0")).FontSize(20).Bold();
                    t.Item().Text(l).FontColor(Ink2);
                });
        });

    /// <summary>One prebuilt chart over one data source.</summary>
    private static void Chart(ColumnDescriptor c, ReportBlock b, Model m, bool half, string id)
    {
        var data = m.Data(b.Source);
        var title = b.Title.Length > 0 ? b.Title : Names.Source(b.Source);
        int width = half ? 250 : 520;
        // A chart is never split across pages: when it won't fit in what's left, it starts the next page.
        int rows = Math.Min(b.Top, Math.Max(1, data.Rows.Count));
        float tall = 44 + b.Chart switch
        {
            ChartKind.Donut => half ? 110 : 140,
            ChartKind.Bars => rows * 18 + 10,
            ChartKind.Table => rows * 17 + 20,
            ChartKind.Meters => rows * 30,
            ChartKind.Gauge => (float)Math.Ceiling(rows / Math.Floor((width - 16) / (Charts.GaugeWidth + 8.0))) * (Charts.GaugeHeight + 8),
            _ => 120,
        };
        c.Item().EnsureSpace(Math.Min(tall, 620)).Border(1).BorderColor(Rule).CornerRadius(6).Padding(12).Column(k =>
        {
            k.Spacing(6);
            k.Item().Part(id + ".title").Element(x => Aligned(x, b)).Text(t => Styled(t.Span(title), b, 10, bold: true));
            if (data.Rows.Count == 0) { k.Item().Text("Nothing to show for this scan.").FontColor(Ink2); return; }
            if (data.PerDevice && data.Rows.Select(r => r.Value).Distinct().Count() < 2 && data.Rows.Count > 1)
                k.Item().Text("Every device has the same value here, so the bars are all one length.").FontColor(Ink2).FontSize(8);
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
                    k.Item().Svg(Charts.Bars(data.Rows.Take(b.Top).Select(r => (r.Label, r.Value)).ToList(), width, half ? 110 : 170, Charts.Blue, data.ValueUnit));
                    break;
                case ChartKind.Gauge:
                    // Every gauge is the same size; they wrap onto as many rows as they need.
                    double top = data.Rows.Max(r => r.Value);
                    k.Item().Inlined(g =>
                    {
                        g.Spacing(8);
                        foreach (var r in data.Rows.Take(b.Top))
                        {
                            double max = r.Max > 0 ? r.Max : top;
                            string value = data.Percent ? (r.Max > 0 ? $"{r.Value:0}%" : "?") : r.Max > 0 && !data.PerDevice ? $"{r.Value * 100 / r.Max:0}%" : $"{r.Value:0.#}{(data.ValueUnit.Length > 0 ? " " + data.ValueUnit : "")}";
                            g.Item().Width(Charts.GaugeWidth).Height(Charts.GaugeHeight).Svg(Charts.Gauge(max > 0 ? r.Value / max : 0, value, r.Label));
                        }
                    });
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

    private static void AddressMaps(ColumnDescriptor c, ReportDesign d, ReportBlock b, Model m, string id)
    {
        var blocks = m.Hosts.Select(h => h.IpValue & 0xFFFFFF00).Distinct().OrderBy(x => x).Take(8).ToList();
        foreach (var (block, i) in blocks.Select((x, i) => (x, i)))
        {
            if (i > 0) c.Item().PageBreak();
            c.Item().ShowEntire().Column(x =>
            {
                x.Spacing(8);
                if (i == 0) Heading(x, d, b.Title, id: id, lead: "Every address of each /24 that was scanned. Blue: a device answered. Orange: new on this network. Red: worth a look. The tag names the kind of device.");
                var used = m.Hosts.Where(h => (h.IpValue & 0xFFFFFF00) == block).ToDictionary(h => h.IpValue, h => (Tag(h.DeviceType), h.IsNew, m.Looks.ContainsKey(h)));
                x.Item().Text($"{IpUtil.ToText(block)}/24 · {used.Count} in use, {256 - used.Count} free").SemiBold();
                x.Item().AlignCenter().Svg(Charts.AddressMap(block, used, 30));
            });
        }
    }

    private static void Connections(ColumnDescriptor c, ReportDesign d, ReportBlock b, Model m, string id)
    {
        Heading(c, d, b.Title, id: id, lead: "Routers come from this PC's routing table; switch ports from the switches' own MAC address tables (SNMP, read-only); neighbors from the LLDP and CDP announcements switches, phones and access points send.");
        var routers = m.Hosts.Where(h => h.IsGateway).Select(h => $"{(h.Name.Length > 0 ? h.Name.Split('.')[0] : "Router")}\n{h.Ip}").ToList();
        var bySwitch = m.Hosts.Where(h => h.Location != null).GroupBy(h => h.Location!.SwitchName).OrderBy(g => g.Key).ToList();
        var branches = bySwitch.Take(4).Select(g => (Name: g.Key, Groups: (IReadOnlyList<(string, int)>)Groups(g))).ToList();
        var unplaced = m.Hosts.Where(h => h.Location == null && !h.IsGateway).ToList();
        if (unplaced.Count > 0) branches.Add((bySwitch.Count > 0 ? "Not placed / Wi-Fi" : "This network", Groups(unplaced)));
        c.Item().AlignCenter().Svg(Charts.Topology(routers, branches, 520));

        if (bySwitch.Count > 0)
            Card(c, "Switchports", k => k.Item().Table(t =>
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

    private static void WorthALook(ColumnDescriptor outer, ReportDesign d, ReportBlock b, Model m, string id) =>
        // One piece, so its heading never sits alone at the bottom of a page.
        outer.Item().EnsureSpace(130).Column(c => { c.Spacing(12); WorthALookBody(c, d, b, m, id); });

    private static void WorthALookBody(ColumnDescriptor c, ReportDesign d, ReportBlock b, Model m, string id)
    {
        Heading(c, d, b.Title, id: id, lead: "Things the scan noticed on the way. This isn't a security audit: it only reports what devices showed while being identified.");
        if (m.Findings.Count == 0) { c.Item().Text("Nothing stood out.").FontColor(Ink2); return; }
        c.Item().Table(t =>
        {
            t.ColumnsDefinition(cd => { cd.ConstantColumn(58); cd.RelativeColumn(3); cd.RelativeColumn(4); });
            Header(t, "", "Finding", "Devices");
            foreach (var f in m.Findings)
            {
                t.Cell().ShowEntire().PaddingVertical(4).AlignMiddle().Element(x =>
                    x.Background(f.Check ? Charts.Critical : Charts.Warning).CornerRadius(3).PaddingHorizontal(4).PaddingVertical(1)
                     .Text(f.Check ? "! CHECK" : "i NOTE").FontSize(7).Bold().FontColor(f.Check ? "#ffffff" : Ink));
                t.Cell().ShowEntire().PaddingVertical(4).Column(x => { x.Item().Text(f.Title).SemiBold(); x.Item().Text(f.Why).FontColor(Ink2).FontSize(8); });
                t.Cell().ShowEntire().PaddingVertical(4).Text(string.Join(", ", f.Hosts.Take(12).Select(h => h.Ip)) + (f.Hosts.Count > 12 ? $" and {f.Hosts.Count - 12} more" : ""));
            }
        });
    }

    private static void Inventory(ColumnDescriptor outer, ReportDesign d, ReportBlock b, Model m, string id) =>
        outer.Item().EnsureSpace(130).Column(c => { c.Spacing(12); InventoryBody(c, d, b, m, id); });

    private static void InventoryBody(ColumnDescriptor c, ReportDesign d, ReportBlock b, Model m, string id)
    {
        Heading(c, d, b.Title, $"{m.Hosts.Count} devices, by address.", id);
        if (b.Compact) { DeviceTable(c, m); return; }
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
                            r.RelativeItem().Text(string.Join("  ·  ", h.OpenPorts.Select(p => h.PortName(p) is { } s ? $"{p} {s}" : p.ToString())));
                        });
                    var why = HostClassifier.Reasons(h);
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

    /// <summary>Every way the scanner finds devices and asks them what they are.</summary>
    public static readonly string[] Methods =
    [
        "Ping", "ARP", "TCP ports", "Listening", "SNMP", "Printer MIB", "Switch MAC tables", "LLDP", "CDP", "UPnP", "Bonjour (mDNS)",
        "NetBIOS", "DNS", "Web page titles", "Service greetings", "Shared folders", "IPP", "AirPlay", "Google Cast", "Roku",
        "WS-Discovery", "MikroTik discovery", "Ubiquiti discovery",
    ];

    /// <summary>
    /// How the scan works: most scanners stop at a ping and the first half of a MAC address. This shows the ways each
    /// device was asked, the size of the databases behind the answers, and what this scan got from them.
    /// </summary>
    private static void Engine(ColumnDescriptor outer, ReportDesign d, ReportBlock b, Model m, string id) =>
        outer.Item().ShowEntire().Column(c => { c.Spacing(12); EngineBody(c, d, b, m, id); });

    private static void EngineBody(ColumnDescriptor c, ReportDesign d, ReportBlock b, Model m, string id)
    {
        Heading(c, d, b.Title, id: id, lead:
            "Most network scanners stop at a ping and the first half of a MAC address. This one asks every device in each way it " +
            "answers, weighs every answer, and keeps where each fact came from, so a device type is a vote of evidence, not a guess.");
        var oui = OuiDatabase.Shared; var models = DeviceDatabase.Shared; var ports = PortDatabase.Shared;
        var answered = m.Data(DataSource.ChecksAnswered).Rows.Count;
        c.Item().Background(Dark).CornerRadius(8).Padding(14).Column(k =>
        {
            k.Spacing(12);
            k.Item().Row(r =>
            {
                r.Spacing(10);
                foreach (var (v, l) in new[]
                {
                    (Methods.Length.ToString(), "ways to find and ask devices"),
                    (oui.Count.ToString("N0"), $"unique MAC address blocks, {oui.MakerCount:N0} makers"),
                    (models.ModelCount.ToString("N0"), $"device models from {models.BrandCount:N0} makers' MIB sets"),
                    (ports.ServiceCount.ToString("N0"), "port and service names"),
                })
                    r.RelativeItem().Background("#1f2a3c").CornerRadius(6).Padding(10).Column(x =>
                    {
                        x.Item().Text(v).FontSize(20).Bold().FontColor("#ffffff");
                        x.Item().Text(l).FontSize(8).FontColor("#9fb3c8");
                    });
            });
            k.Item().Inlined(g =>
            {
                g.Spacing(5);
                foreach (var name in Methods)
                    g.Item().Border(1).BorderColor(d.Accent).CornerRadius(9).PaddingHorizontal(7).PaddingVertical(2).Text(name).FontSize(7.5f).FontColor("#e6edf5");
            });
            k.Item().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(8.5f).FontColor("#c9d4e0").LineHeight(1.35f));
                t.Span("This scan: ");
                t.Span($"{m.Evidence:N0} facts").SemiBold().FontColor("#ffffff");
                t.Span($" from {answered} kinds of answer, {m.Identified} of {m.Hosts.Count} devices identified and {m.WithModel} down to the exact model. ");
                t.Span($"The MAC database merges the IEEE registry, Wireshark's list and runZero's mac-tracker (built {oui.BuiltUtc:MMMM yyyy}) and works offline; nothing in this report left the PC that made it.");
            });
        });
    }

    /// <summary>The device list as one row per device: what it is, who made it, where it's plugged in, what it offers.</summary>
    private static void DeviceTable(ColumnDescriptor c, Model m) => c.Item().Table(t =>
    {
        t.ColumnsDefinition(cd =>
        {
            cd.ConstantColumn(62); cd.RelativeColumn(3); cd.RelativeColumn(2.4f); cd.RelativeColumn(3.2f); cd.ConstantColumn(84); cd.RelativeColumn(2.4f);
        });
        Header(t, "Address", "Name", "Type", "Maker and model", "MAC", "Services");
        foreach (var h in m.Hosts)
        {
            var maker = Short(MakerAndModel(h.Vendor, h.Model), 40);
            var flags = string.Join(" ", h.Badges.Take(3).Select(x => x.Text));
            var services = Short(string.Join(", ", h.OpenPorts.Select(p => h.PortName(p) ?? p.ToString()).Distinct()), 30);
            t.Cell().ShowEntire().BorderBottom(0.5f).BorderColor("#f0f0f0").PaddingVertical(1.5f).PaddingRight(4).Text(h.Ip).FontFamily(Mono).FontSize(7.5f);
            t.Cell().ShowEntire().BorderBottom(0.5f).BorderColor("#f0f0f0").PaddingVertical(1.5f).PaddingRight(4).Text(x =>
            {
                x.ClampLines(1);
                x.Span(h.Name.Length > 0 ? h.Name : "(no name)").FontSize(7.5f);
                if (flags.Length > 0) x.Span("  " + flags).FontSize(6.5f).Bold().FontColor(h.Badges.Any(b => b.Warn) ? Charts.Critical : Ink2);
            });
            foreach (var v in new[] { h.DeviceTypeName.Length > 0 ? h.DeviceTypeName : "Unidentified", maker, h.Mac ?? "", services })
                t.Cell().ShowEntire().BorderBottom(0.5f).BorderColor("#f0f0f0").PaddingVertical(1.5f).PaddingRight(4).Text(v).FontSize(7.5f).ClampLines(1);
        }
    });

    /// <summary>"Maker Model", without the maker twice when the model already starts with its name ("Sonos Era 100").</summary>
    private static string MakerAndModel(string? vendor, string? model)
    {
        vendor = vendor?.Trim() ?? ""; model = model?.Trim() ?? "";
        if (model.Length == 0) return vendor;
        var first = vendor.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        return first.Length > 1 && model.StartsWith(first, StringComparison.OrdinalIgnoreCase) ? model : $"{vendor} {model}".Trim();
    }

    /// <summary>Cuts long text at a word and adds an ellipsis, so a table row stays one or two lines.</summary>
    private static string Short(string s, int max)
    {
        s = string.Join(" ", s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (s.Length <= max) return s;
        int cut = s.LastIndexOfAny([' ', ','], max);
        return s[..(cut > max / 2 ? cut : max)].TrimEnd(',', ' ') + "…";
    }

    private static void About(ColumnDescriptor c, ReportDesign d, ReportBlock b, string id)
    {
        Heading(c, d, b.Title, id: id);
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
        foreach (var v in values) t.Cell().ShowEntire().BorderBottom(0.5f).BorderColor("#f0f0f0").PaddingVertical(3).PaddingRight(4).Text(v).FontSize(8);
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
        ("Switchport", h.Location is null ? null : h.LocationText),
        ("VLAN", h.Vlan?.ToString()),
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

    internal sealed record Finding(string Title, string Why, bool Check, List<HostResult> Hosts, string Key = "");
    internal sealed record Subnet(string Label, long? Size, int Live);
    /// <summary>One chart row: a count (Max = the whole it's part of) or a level in percent.</summary>
    internal sealed record Row(string Label, double Value, double Max = 0, string? Note = null);
    internal sealed record Series(List<Row> Rows, string Unit = "devices", bool Percent = false, bool PerDevice = false, string ValueUnit = "");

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
                case DataSource.Services: return Counts(Hosts.SelectMany(h => h.OpenPorts.Select(p => h.PortName(p) is { } sv ? $"{p} {sv}" : p.ToString())));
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
                case DataSource.PingTime:
                    return PerDevice(Hosts.Where(h => h.PingMs != null).Select(h => (h, (double)h.PingMs!.Value)), "ms");
                case DataSource.OpenPortsPerDevice:
                    return PerDevice(Hosts.Where(h => h.OpenPorts.Count > 0).Select(h => (h, (double)h.OpenPorts.Count)), "");
                case DataSource.FactsPerDevice:
                    return PerDevice(Hosts.Select(h => (h, (double)h.Evidence.Count)).Where(x => x.Item2 > 0), "");
                default: return new([]);
            }
        }

        /// <summary>One row per device, largest first, named by its host name or address.</summary>
        private static Series PerDevice(IEnumerable<(HostResult Host, double Value)> rows, string unit) =>
            new(rows.OrderByDescending(x => x.Value).ThenBy(x => x.Host.IpValue)
                    .Select(x => new Row(x.Host.Name.Length > 0 ? $"{x.Host.Name.Split('.')[0]} ({x.Host.Ip})" : x.Host.Ip, x.Value)).ToList(),
                "devices", PerDevice: true, ValueUnit: unit);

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
            string key = "";
            void Add(string title, string why, bool check, IEnumerable<HostResult> who)
            {
                var l = who.ToList();
                if (l.Count > 0) list.Add(new Finding(title, why, check, l, key));
            }
            key = "conflict"; Add("Address conflict or a second router", "Two devices claimed the same address, or something else answered for the router.", true, hosts.Where(h => h.IpConflict != null));
            key = "telnet"; Add("Telnet is open", "Telnet sends passwords as plain text; SSH does the same job safely.", true, hosts.Where(h => h.OpenPorts.Contains(23)));
            key = "ftp"; Add("FTP is open", "FTP logins travel as plain text.", false, hosts.Where(h => h.OpenPorts.Contains(21)));
            key = "snmp"; Add("Answers SNMP v1/v2c", "Community strings travel as plain text; SNMPv3 encrypts them.", false, hosts.Where(h => h.SnmpAccess is { } a && !a.StartsWith("v3", StringComparison.OrdinalIgnoreCase)));
            key = "http"; Add("Admin page without HTTPS", "The device's web page answers on HTTP only, so its login isn't encrypted.", false,
                hosts.Where(h => h.DeviceType is DeviceType.Router or DeviceType.Firewall or DeviceType.NetworkEquipment or DeviceType.Printer or DeviceType.SecurityCamera or DeviceType.Nvr
                                 && h.OpenPorts.Contains(80) && !h.OpenPorts.Contains(443)));
            key = "remote"; Add("Remote desktop reachable", "RDP or VNC answers; fine when intended, worth knowing when not.", false, hosts.Where(h => !h.IsThisPc && (h.OpenPorts.Contains(3389) || h.OpenPorts.Contains(5900))));
            key = "shares"; Add("Shared folders visible", "Folders anyone on the network can list.", false, hosts.Where(h => !h.IsThisPc && h.Shares.Count > 0));
            key = "upnp"; Add("Router lets devices open ports (UPnP)", "Apps can open ports in the router on their own.", false, hosts.Where(h => h.IsGateway && h.Upnp?.DeviceType?.Contains("InternetGatewayDevice", StringComparison.OrdinalIgnoreCase) == true));
            key = "imported"; Add("Imported report disagrees", "Another tool's report says something different about these devices.", false, hosts.Where(h => h.Conflict != null));
            key = "new"; Add(NewTitle, "Never seen by this PC before this scan.", false, hosts.Where(h => h.IsNew));
            return list;
        }
    }
}
