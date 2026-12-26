using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MultiNetScanner.Core;

/// <summary>
/// The Modern look (the Standard report): a navy band across the top of page one, big page titles, bars drawn as
/// rounded tracks, and a device list that runs nine devices to a page so a report on any size of network stays
/// readable. Same pieces and the same tagging as the Classic look, so the Report Creator edits it the same way.
/// </summary>
public static partial class ScanReport
{
    private const string Navy = "#0c1f3d", NavyCard = "#132b52", Teal = "#46f0d2", TealInk = "#0f8f80", MInk = "#0f1f3a", MInk2 = "#5b6b82",
                         Lavender = "#7c5ce0", Soft2 = "#eef3fa", Track2 = "#e3eaf4", MRule = "#dfe6ef", SkyBlue = "#9fc3ff";
    private const int InventoryRows = 9;

    private static byte[] DrawModern(ReportDesign d, string title, byte[]? logo, Model m)
    {
        var accent = d.Accent;
        var where = WhereText(m);
        // Page one (the band) takes the pieces up to the first page break; the rest flow on plain pages.
        int split = d.Cover ? d.Blocks.FindIndex(b => b.Kind == BlockKind.PageBreak) : -1;
        if (d.Cover && split < 0) split = d.Blocks.Count;
        var ctx = new Ctx(d, m, accent,
            HasPorts: d.Blocks.Any(b => b.Kind == BlockKind.PortSpread),
            HasSettings: d.Blocks.Any(b => b.Kind == BlockKind.WorthALook),
            HasInventory: d.Blocks.Any(b => b.Kind == BlockKind.Devices));

        return Document.Create(doc =>
        {
            if (d.Cover)
                doc.Page(p =>
                {
                    Paper(p, d);
                    p.Margin(0);
                    p.Footer().PaddingHorizontal(40).PaddingBottom(26).Element(x => ModernFooter(x, d, accent));
                    p.Content().Column(c =>
                    {
                        c.Item().Element(x => Band(x, d, title, logo, m, where));
                        c.Item().PaddingHorizontal(40).PaddingTop(22).Column(k =>
                        {
                            k.Spacing(18);
                            Pieces(k, ctx, 0, split);
                            if (_tagged && split < d.Blocks.Count) k.Item().Part($"b{split}").Height(1);   // the page break, for the designer
                        });
                    });
                });
            if (!d.Cover || split + 1 < d.Blocks.Count || d.Blocks.Count == 0)
                doc.Page(p =>
                {
                    Paper(p, d);
                    p.MarginHorizontal(40); p.MarginTop(30); p.MarginBottom(26);
                    p.Header().Part("header").PaddingBottom(10).Element(x => ModernHeader(x, d, logo, where));
                    p.Footer().Element(x => ModernFooter(x, d, accent));
                    p.Content().PaddingTop(16).Column(c =>
                    {
                        c.Spacing(18);
                        if (d.Blocks.Count == 0)
                            c.Item().Part("empty").Height(160).Border(1).BorderColor(MRule).CornerRadius(8).AlignCenter().AlignMiddle()
                                .Text("Drag a widget here to start the report.").FontColor(MInk2).FontSize(12);
                        Pieces(c, ctx, d.Cover ? split + 1 : 0, d.Blocks.Count);
                    });
                });
        }).WithMetadata(new DocumentMetadata { Title = title, Author = d.Company.Length > 0 ? d.Company : d.PreparedBy, Creator = "D.Orlo's Multi-Net Scanner", Producer = "D.Orlo's Multi-Net Scanner (open source)" })
          .GeneratePdf();
    }

    private sealed record Ctx(ReportDesign D, Model M, string Accent, bool HasPorts, bool HasSettings, bool HasInventory);

    private static void Paper(PageDescriptor p, ReportDesign d)
    {
        p.Size(d.A4 ? PageSizes.A4 : PageSizes.Letter);
        p.PageColor(Colors.White);
        p.DefaultTextStyle(t => t.FontSize(9.5f).FontColor(MInk).FontFamily(d.Font, "Segoe UI"));
    }

    /// <summary>The pieces from..to, two half-width pieces side by side, as in the Classic look.</summary>
    private static void Pieces(ColumnDescriptor c, Ctx x, int from, int to)
    {
        var blocks = x.D.Blocks;
        for (int i = from; i < to; i++)
        {
            var b = blocks[i];
            int at = i;
            void One(IContainer box, ReportBlock blk, int index, bool half) =>
                box.Part($"b{index}").Column(k => { k.Spacing(10); ModernBlock(k, x, blk, half, $"b{index}"); });
            if (Partner(blocks, i) == i + 1 && i + 1 < to)
            {
                var next = blocks[i + 1];
                c.Item().Row(r => { r.Spacing(28); One(r.RelativeItem(), b, at, true); One(r.RelativeItem(), next, at + 1, true); });
                i++;
            }
            else if (b.Half && Halfable(b))
                c.Item().Row(r => { r.Spacing(28); One(r.RelativeItem(), b, at, true); r.RelativeItem(); });
            else One(c.Item(), b, at, false);
        }
    }

    private static void ModernBlock(ColumnDescriptor c, Ctx x, ReportBlock b, bool half, string id)
    {
        var d = x.D; var m = x.M;
        switch (b.Kind)
        {
            case BlockKind.Heading: PageTitle(c, b.Title, b.Text.Length > 0 ? b.Text : null, id, b); break;
            case BlockKind.Text:
                if (b.Title.Length > 0) c.Item().Part(id + ".title").Text(b.Title).FontSize(15).Bold();
                c.Item().Part(id + ".text").Element(e => Aligned(e, b)).Text(t => Styled(t.Span(b.Text.Length > 0 ? b.Text : " "), b, 10).LineHeight(1.4f));
                break;
            case BlockKind.Numbers: Stats(c, x); break;
            case BlockKind.Chart: ModernChart(c, x, b, half, id); break;
            case BlockKind.Review: Review(c, x, b, id); break;
            case BlockKind.PortSpread: PortSpread(c, x, b, id); break;
            case BlockKind.TopDevices: TopDevices(c, x, b, id); break;
            case BlockKind.WorthALook: Settings(c, x, b, id); break;
            case BlockKind.Engine: ScanMethod(c, x, b, id); break;
            case BlockKind.Devices: ModernInventory(c, x, b, id); break;
            // Pieces the Modern look has no drawing of its own for keep the Classic one.
            case BlockKind.AddressMap: AddressMaps(c, d, b, m, id); break;
            case BlockKind.Connections: Connections(c, d, b, m, id); break;
            case BlockKind.About: About(c, d, b, id); break;
            case BlockKind.PageBreak:
                if (_tagged) c.Item().Height(1);
                c.Item().PageBreak();
                break;
        }
    }

    // ── The page frame ────────────────────────────────────────────────────────

    /// <summary>"WI-FI / 192.168.1.0/24": the scan plan tab (named after its adapter) and the networks scanned.</summary>
    private static string WhereText(Model m)
    {
        var plans = m.Hosts.Select(h => h.Plan).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().ToList();
        var nets = m.Subnets.Select(s => s.Label).Where(l => l != "Scanned addresses").ToList();
        string plan = plans.Count == 1 ? plans[0].ToUpperInvariant() : plans.Count > 1 ? $"{plans.Count} SCAN TABS" : "";
        string net = nets.Count == 0 ? "" : nets.Count <= 2 ? string.Join("  ", nets) : $"{nets[0]} +{nets.Count - 1}";
        return string.Join("   /   ", new[] { plan, net }.Where(s => s.Length > 0));
    }

    private static void ModernHeader(IContainer x, ReportDesign d, byte[]? logo, string where) =>
        x.BorderBottom(1).BorderColor(MRule).PaddingBottom(10).Row(r =>
        {
            if (logo != null) r.ConstantItem(22).Height(22).AlignMiddle().Image(logo).FitArea();
            r.RelativeItem().PaddingLeft(logo != null ? 10 : 0).AlignMiddle().Text(d.Brand.Length > 0 ? d.Brand : d.Company).Bold().FontSize(10.5f);
            r.AutoItem().AlignMiddle().Text(where).FontFamily(Mono).FontSize(8.5f).FontColor(TealInk);
        });

    private static void ModernFooter(IContainer x, ReportDesign d, string accent) =>
        x.BorderTop(1).BorderColor(MRule).PaddingTop(10).Row(r =>
        {
            var left = d.PreparedBy.Length > 0 ? $"Prepared by {d.PreparedBy}" : d.Company.Length > 0 ? d.Company : "D.Orlo's Network Engine   /   Open source";
            r.RelativeItem().Part("footer").AlignMiddle().Text(left).FontSize(8).SemiBold().FontColor(MInk2);
            r.RelativeItem().AlignMiddle().AlignCenter().Text($"{DateTime.Now:dd MMM yyyy}   {DateTime.Now:h:mm tt}".ToUpperInvariant()).FontFamily(Mono).FontSize(7.5f).FontColor(MInk2);
            r.RelativeItem().AlignMiddle().AlignRight().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(9).Bold().FontColor(accent));
                t.CurrentPageNumber().Format(n => (n ?? 0).ToString("00"));
                t.Span("  /  ");
                t.TotalPages().Format(n => (n ?? 0).ToString("00"));
            });
        });

    /// <summary>Page one's navy band: brand, what was scanned, the title and two sentences, and the ring of devices.</summary>
    private static void Band(IContainer x, ReportDesign d, string title, byte[]? logo, Model m, string where)
    {
        var depth = m.Data(DataSource.IdentificationDepth).Rows;
        int n = m.Hosts.Count, exact = depth.Count > 0 ? (int)depth[0].Value : 0;
        string first = n == 0 ? "No devices answered." : m.Identified == n ? (n == 1 ? "The one device was identified." : $"All {n} devices were identified.") : $"{m.Identified} of {n} devices were identified.";
        string second = n == 0 ? "" : exact == 0 ? "None were matched to an exact model yet." : $"The scanner matched {exact} to an exact model.";
        var by = string.Join("  ·  ", new[] { d.Company, d.PreparedBy.Length > 0 ? "Prepared by " + d.PreparedBy : "" }.Where(s => s.Length > 0));
        x.Part("cover").Background(Navy).PaddingHorizontal(40).PaddingTop(30).PaddingBottom(34).Column(c =>
        {
            c.Item().Row(r =>
            {
                if (logo != null) r.ConstantItem(28).Height(28).Part("cover.logo").AlignMiddle().Image(logo).FitArea();
                r.RelativeItem().PaddingLeft(logo != null ? 10 : 0).AlignMiddle().Part("cover.brand").Text(d.Brand.Length > 0 ? d.Brand : " ").Bold().FontSize(12).FontColor("#ffffff");
                r.AutoItem().AlignMiddle().Text(where).FontFamily(Mono).FontSize(9).FontColor(Teal);
            });
            c.Item().PaddingTop(14).Row(r =>
            {
                r.RelativeItem().PaddingTop(26).Column(t =>
                {
                    t.Spacing(6);
                    t.Item().Part("cover.subtitle").Text(t2 =>
                    {
                        t2.DefaultTextStyle(s => s.FontSize(8.5f).Bold().FontColor(Teal).LetterSpacing(0.04f));
                        if (d.Subtitle.Length > 0) t2.Span(d.Subtitle.ToUpperInvariant() + "   /   ");
                        t2.Span($"{DateTime.Now:dd MMM yyyy}".ToUpperInvariant());
                    });
                    t.Item().PaddingTop(4).Part("cover.title").Text(title).FontSize(34).Bold().FontColor("#ffffff").LineHeight(1.05f);
                    t.Item().PaddingTop(6).Text(first).FontSize(13.5f).SemiBold().FontColor("#ffffff");
                    if (second.Length > 0) t.Item().Text(second).FontSize(10.5f).FontColor("#c9d6e8");
                    t.Item().PaddingTop(16).Part("cover.by").Text($"{DateTime.Now:dddd, MMMM d, yyyy  ·  h:mm tt}" + (by.Length > 0 ? "  ·  " + by : "")).FontSize(9.5f).SemiBold().FontColor("#5fb4ff");
                });
                r.ConstantItem(190).Svg(Charts.Ring(n, n > 0 ? m.Identified / (double)n : 0, "LIVE DEVICES", 190));
            });
        });
    }

    /// <summary>A page title: big and bold, with a grey line under it.</summary>
    private static void PageTitle(ColumnDescriptor c, string title, string? lead, string id, ReportBlock? style = null, Action<RowDescriptor>? right = null)
    {
        style ??= new ReportBlock();
        c.Item().EnsureSpace(140).Column(h =>
        {
            h.Spacing(4);
            if (title.Length > 0)
                h.Item().Row(r =>
                {
                    r.RelativeItem().Part(id + ".title").Element(e => Aligned(e, style)).Text(t => Styled(t.Span(title), style, 26, bold: true).Bold());
                    right?.Invoke(r);
                });
            if (lead != null) h.Item().Part(id + ".text").Text(lead).FontSize(10).FontColor(MInk2).LineHeight(1.35f);
        });
    }

    /// <summary>A section title inside a page, with an optional caption on the right.</summary>
    private static void SectionTitle(ColumnDescriptor c, string title, string id, string caption = "", ReportBlock? style = null)
    {
        style ??= new ReportBlock();
        c.Item().Row(r =>
        {
            r.RelativeItem().Part(id + ".title").Element(e => Aligned(e, style)).Text(t => Styled(t.Span(title), style, 16, bold: true).Bold());
            if (caption.Length > 0) r.AutoItem().AlignBottom().PaddingBottom(2).Text(caption).FontSize(8.5f).SemiBold().FontColor(MInk2);
        });
    }

    private static string Words(int n) => n switch
    {
        0 => "no", 1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six", 7 => "seven", 8 => "eight", 9 => "nine", _ => n.ToString("N0"),
    };

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>"TV / Media Player" → "TV / media player": capitalised words after the first go lower case; IP, TV, IoT stay.</summary>
    private static string SentenceCase(string s)
    {
        var words = s.Split(' ');
        for (int i = 1; i < words.Length; i++)
            if (words[i].Length > 1 && char.IsUpper(words[i][0]) && words[i][1..].All(char.IsLower)) words[i] = words[i].ToLowerInvariant();
        return string.Join(' ', words);
    }

    // ── Pieces ────────────────────────────────────────────────────────────────

    private static List<Finding> Settings(Model m) => m.Findings.Where(f => f.Key != "new").ToList();

    /// <summary>Four big numbers between thin rules: how full the networks are, new devices, open ports, review notes.</summary>
    private static void Stats(ColumnDescriptor c, Ctx x)
    {
        var m = x.M;
        var sized = m.Subnets.Where(s => s.Size is > 0).ToList();
        double use = sized.Count > 0 ? sized.Sum(s => s.Live) * 100.0 / sized.Sum(s => (double)s.Size!.Value) : -1;
        string used = use < 0 ? "—" : use > 0 && use < 1 ? "<1%" : $"{use:0}%";
        var items = new[] { (used, "Subnet in use", x.Accent), (m.NewCount.ToString("N0"), "New devices", x.Accent), (m.PortsInUse.ToString("N0"), "Open ports", x.Accent), (Settings(m).Count.ToString("N0"), "Review notes", TealInk) };
        c.Item().BorderBottom(1).BorderColor(MRule).PaddingBottom(18).Row(r =>
        {
            for (int i = 0; i < items.Length; i++)
            {
                var (v, l, col) = items[i];
                r.RelativeItem().Element(e => i > 0 ? e.BorderLeft(1).BorderColor(MRule).PaddingLeft(14) : e).Column(k =>
                {
                    k.Item().Text(v).FontSize(26).Bold().FontColor(col);
                    k.Item().Text(l).FontSize(10).FontColor(MInk2);
                });
            }
        });
    }

    /// <summary>One label, a rounded bar and its count.</summary>
    private static void BarRow(ColumnDescriptor c, string? code, string label, double value, double max, string color, float labelWidth)
    {
        c.Item().Height(18).Row(r =>
        {
            if (code != null) r.ConstantItem(36).AlignMiddle().Text(code).FontFamily(Mono).FontSize(8.5f).FontColor(TealInk);
            r.ConstantItem(labelWidth).AlignMiddle().Text(label).FontSize(9.5f).SemiBold().ClampLines(1);
            r.RelativeItem().AlignMiddle().PaddingHorizontal(8).Height(7).Row(bar =>
            {
                float f = max > 0 ? (float)Math.Clamp(value / max, 0.02, 1) : 0.02f;
                bar.RelativeItem(f).Background(color).CornerRadius(3.5f);
                if (f < 1) bar.RelativeItem(1 - f).Background(Soft2).CornerRadius(3.5f);
            });
            r.ConstantItem(26).AlignMiddle().AlignRight().Text(value.ToString("0.#")).FontSize(9.5f).Bold();
        });
    }

    private static void ModernChart(ColumnDescriptor c, Ctx x, ReportBlock b, bool half, string id)
    {
        var data = x.M.Data(b.Source);
        var title = b.Title.Length > 0 ? b.Title : Names.Source(b.Source);
        if (b.Source == DataSource.PrinterSupplies) { Supplies(c, x, b, id, title); return; }
        if (b.Chart is ChartKind.Meters or ChartKind.Table) { Chart(c, b, x.M, half, id); return; }
        string caption = b.Source switch
        {
            DataSource.Services => "Devices with each port open", DataSource.ChecksAnswered => "Devices per check", DataSource.Makers => "Devices per maker",
            DataSource.PingTime => "Milliseconds", _ => "",
        };
        int rows = Math.Min(b.Top, Math.Max(1, data.Rows.Count));
        c.Item().EnsureSpace(b.Chart == ChartKind.Donut ? 180 : Math.Min(60 + (half ? rows : (rows + 1) / 2) * 20, 560)).Column(k =>
        {
            k.Spacing(10);
            SectionTitle(k, title, id, half ? "" : caption, b);
            if (data.Rows.Count == 0) { k.Item().Text("Nothing to show for this scan.").FontColor(MInk2); return; }
            switch (b.Chart)
            {
                case ChartKind.Donut: ModernDonut(k, b, data); break;
                case ChartKind.Gauge:
                    double top = data.Rows.Max(r => r.Value);
                    k.Item().Inlined(g =>
                    {
                        g.Spacing(10);
                        foreach (var (r, i) in data.Rows.Take(b.Top).Select((r, i) => (r, i)))
                        {
                            double max = r.Max > 0 ? r.Max : top;
                            string value = data.Percent ? (r.Max > 0 ? $"{r.Value:0}%" : "?") : r.Max > 0 && !data.PerDevice ? $"{r.Value * 100 / r.Max:0}%" : $"{r.Value:0.#}";
                            g.Item().Width(Charts.GaugeWidth).Height(Charts.GaugeHeight).Svg(Charts.Gauge(max > 0 ? r.Value / max : 0, value, r.Label, i % 2 == 0 ? TealInk : x.Accent));
                        }
                    });
                    break;
                default:
                    var list = data.Rows.Take(b.Top).ToList();
                    // groups past the top fold into one "Other" bar, so the bars still add up to every device
                    if (b.Source is DataSource.DeviceTypes or DataSource.Makers && data.Rows.Count > b.Top && b.Top > 1)
                    {
                        list = data.Rows.Take(b.Top - 1).ToList();
                        list.Add(new ScanReport.Row(b.Source == DataSource.DeviceTypes ? "Other types" : "Other makers", data.Rows.Skip(b.Top - 1).Sum(r => r.Value)));
                    }
                    double most = list.Where(r => r.Label is not ("Other types" or "Other makers")).Select(r => r.Value).DefaultIfEmpty(1).Max();
                    string color = b.Source == DataSource.ChecksAnswered ? TealInk : x.Accent;
                    bool ports = b.Source == DataSource.Services;
                    (string? Code, string Label) Split(string label)
                    {
                        if (!ports) return (null, b.Source == DataSource.DeviceTypes ? SentenceCase(label) : label);
                        int sp = label.IndexOf(' ');
                        return sp > 0 && label[..sp].All(char.IsDigit) ? (label[..sp], label[(sp + 1)..]) : (null, label);
                    }
                    void Column(ColumnDescriptor col, IEnumerable<ScanReport.Row> part, float lw)
                    {
                        foreach (var r in part)
                        {
                            if (r.Label is "Other types" or "Other makers")
                            {
                                col.Item().Height(20).Row(o =>
                                {
                                    o.RelativeItem().AlignMiddle().Text($"{r.Label} ({data.Rows.Count - b.Top + 1} more)").FontSize(9.5f).FontColor(MInk2);
                                    o.ConstantItem(26).AlignMiddle().AlignRight().Text(r.Value.ToString("0")).FontSize(9.5f).Bold().FontColor(MInk2);
                                });
                                continue;
                            }
                            var (code, label) = Split(r.Label); BarRow(col, code, label, r.Value, most, color, lw);
                        }
                    }
                    if (!half && list.Count > 5)
                    {
                        int left = (list.Count + 1) / 2;
                        k.Item().Row(r =>
                        {
                            r.Spacing(28);
                            r.RelativeItem().Column(col => { col.Spacing(4); Column(col, list.Take(left), ports ? 90 : 100); });
                            r.RelativeItem().Column(col => { col.Spacing(4); Column(col, list.Skip(left), ports ? 90 : 100); });
                        });
                    }
                    else k.Item().Column(col => { col.Spacing(4); Column(col, list, half ? 108 : 160); });
                    if (ports)
                        k.Item().Text(data.Rows.Count > list.Count ? $"Showing {list.Count} of {data.Rows.Count} distinct ports. Each device counts once per port." : "Each device counts once per port.")
                            .FontSize(8.5f).FontColor(MInk2);
                    break;
            }
        });
    }

    private static void ModernDonut(ColumnDescriptor k, ReportBlock b, Series data)
    {
        bool depth = b.Source == DataSource.IdentificationDepth;
        string[] colors = [TealInk, "#1a5fe0", Lavender, "#9aa8bb", .. Charts.Series];
        string Name(string l) => !depth ? (b.Source == DataSource.DeviceTypes ? SentenceCase(l) : l) : l switch
        {
            "Kind of device, sure" => "Type confirmed", "Kind of device, likely" => "Type likely", _ => l,
        };
        var parts = Charts.Fold(data.Rows.Select(r => (r.Label, (int)r.Value)), Math.Clamp(b.Top, 2, 6) - 1)
            .Select((p, i) => (Name(p.Label), p.Value, p.Label == "Other" ? Charts.Other : colors[i % colors.Length])).ToList();
        if (depth) parts = data.Rows.Where(r => r.Value > 0).Select((r, i) => (Name(r.Label), (int)r.Value, colors[Array.IndexOf(new[] { "Exact model", "Kind of device, sure", "Kind of device, likely", "Unidentified" }, r.Label) is int j and >= 0 ? j : i])).ToList();
        int total = parts.Sum(p => p.Item2);
        string center = depth ? $"{(total > 0 ? parts.Where(p => p.Item1 == "Exact model").Sum(p => p.Item2) * 100.0 / total : 0):0}%" : total.ToString();
        k.Item().Row(r =>
        {
            r.ConstantItem(118).Svg(Charts.Donut(parts, center, depth ? "exact" : data.Unit, 118));
            r.RelativeItem().PaddingLeft(14).AlignMiddle().Column(l =>
            {
                l.Spacing(9);
                foreach (var (label, value, color) in parts)
                    l.Item().Row(x =>
                    {
                        x.ConstantItem(9).AlignMiddle().Height(9).Background(color).CornerRadius(4.5f);
                        x.RelativeItem().PaddingLeft(8).AlignMiddle().Text(label).FontSize(9.5f).SemiBold().ClampLines(1);
                        x.ConstantItem(30).AlignMiddle().AlignRight().Text(value.ToString("N0")).FontSize(9.5f).Bold();
                    });
            });
        });
        if (depth)
        {
            int byType = parts.Where(p => p.Item1 is "Type confirmed" or "Type likely").Sum(p => p.Item2);
            if (byType > 0) k.Item().PaddingTop(4).Text($"{byType} device{(byType == 1 ? " was" : "s were")} identified by type only.").FontSize(9).FontColor(MInk2);
        }
    }

    /// <summary>A short label for a device in a sentence: "the router", "the Brother printer", "the camera at 10.20.0.40".</summary>
    private static string Who(HostResult h)
    {
        if (h.IsGateway) return "the router";
        string role = Role(h);
        string maker = ShortMaker(h);
        return maker.Length > 1 ? $"the {maker} {role}" : $"the {role} at {h.Ip}";
    }

    /// <summary>The maker in a word or two: the brand the device database matched ("APC"), else the vendor's first word.</summary>
    private static string ShortMaker(HostResult h)
    {
        if (h.RandomizedMac) return "";
        var m = h.SnmpIdentity?.Brand is { Length: > 0 } b ? b : h.VendorShort ?? h.Vendor ?? "";
        m = System.Text.RegularExpressions.Regex.Replace(m, @"[,.]?\s*\b(Corp(oration)?|Inc|Ltd|LTD|Co|LLC|GmbH|S\.?A)\b\.?", "").Trim(' ', ',', '.');
        return m.Length <= 26 ? m : m.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
    }

    private static string Role(HostResult h) => h.DeviceType switch
    {
        DeviceType.Router => "router", DeviceType.Firewall => "firewall", DeviceType.NetworkEquipment => "network device", DeviceType.Printer => "printer",
        DeviceType.SecurityCamera => "camera", DeviceType.Nvr => "recorder", DeviceType.PC => "PC", DeviceType.ThisComputer => "PC", DeviceType.Server => "server",
        DeviceType.Nas => "NAS", DeviceType.IpPhone => "phone", DeviceType.PhoneTablet => "phone", DeviceType.TvMedia => "TV", DeviceType.SmartHome => "smart device",
        DeviceType.SmartSpeaker => "speaker",
        _ => h.DeviceTypeName.Length > 0 ? h.DeviceTypeName.Split(" /")[0].ToLowerInvariant() : "device",
    };

    /// <summary>One clause per setting worth checking, for the review notes.</summary>
    private static string Clause(Finding f)
    {
        bool one = f.Hosts.Count == 1;
        string who = one ? Who(f.Hosts[0]) : $"{f.Hosts.Count} devices";
        string V(string single, string plural) => one ? single : plural;
        return f.Key switch
        {
            "conflict" => one ? $"an address conflict showed up at {f.Hosts[0].Ip}" : $"address conflicts showed up at {f.Hosts.Count} addresses",
            "telnet" => $"{who} {V("has", "have")} Telnet open",
            "ftp" => $"{who} {V("has", "have")} FTP open",
            "snmp" => $"{who} {V("responds", "respond")} to SNMP v1/v2c",
            "http" => $"{who} {V("serves its admin page", "serve their admin pages")} without HTTPS",
            "remote" => $"{who} {V("accepts", "accept")} remote desktop connections",
            "shares" => $"{who} {V("shares folders", "share folders")} anyone can list",
            "upnp" => $"{who} {V("allows", "allow")} UPnP port mapping",
            "imported" => $"an imported report disagrees about {(one ? Who(f.Hosts[0]) : $"{f.Hosts.Count} devices")}",
            _ => f.Title.ToLowerInvariant(),
        };
    }

    private static string ReviewSentence(List<Finding> s)
    {
        var c = s.Select(Clause).ToList();
        return c.Count switch
        {
            0 => "Nothing stood out during discovery. The scan did not test for vulnerabilities.",
            1 => $"{Cap(c[0])}. It's worth checking.",
            2 => $"{Cap(c[0])}, and {c[1]}. Both settings are worth checking.",
            3 => $"{Cap(c[0])}, {c[1]} and {c[2]}. All three are worth checking.",
            _ => $"{Cap(c[0])}, {c[1]}, and {c.Count - 2} more settings came up. All are worth checking.",
        };
    }

    /// <summary>The review notes: the settings worth checking in a sentence or two, with the page they're on.</summary>
    private static void Review(ColumnDescriptor c, Ctx x, ReportBlock b, string id)
    {
        var text = ReviewSentence(Settings(x.M));
        c.Item().ShowEntire().Background(Soft2).CornerRadius(10).PaddingHorizontal(20).PaddingVertical(16).Column(k =>
        {
            k.Spacing(8);
            k.Item().Part(id + ".title").Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(8.5f).Bold().FontColor(TealInk).LetterSpacing(0.04f));
                t.Span((b.Title.Length > 0 ? b.Title : "Review notes").ToUpperInvariant());
                if (x.HasSettings) { t.Span("   /   PAGE "); t.BeginPageNumberOfSection("settings").Format(n => (n ?? 0).ToString("00")); }
            });
            k.Item().Element(e => x.HasSettings ? e.SectionLink("settings") : e).Text(text).FontSize(11).SemiBold().LineHeight(1.4f);
        });
    }

    private static readonly (string Label, int Min, int Max, string Color)[] Buckets =
        [("None", 0, 0, "#6b82a8"), ("1 port", 1, 1, "#5ccaf5"), ("2–3 ports", 2, 3, Teal), ("4–7 ports", 4, 7, "#b9a3ff"), ("8+ ports", 8, int.MaxValue, "#ffb35c")];

    /// <summary>Open ports across the network: a page title, a sentence, and one bar splitting the devices by how many ports they have open.</summary>
    private static void PortSpread(ColumnDescriptor c, Ctx x, ReportBlock b, string id)
    {
        var m = x.M;
        int n = m.Hosts.Count, with = m.Hosts.Count(h => h.OpenPorts.Count > 0);
        int distinct = m.Hosts.SelectMany(h => h.OpenPorts).Distinct().Count();
        c.Item().Section("ports").Column(k =>
        {
            k.Spacing(14);
            PageTitle(k, b.Title.Length > 0 ? b.Title : "Open ports across the network",
                $"{with} of {n} devices reported open ports. The scan found {m.PortsInUse:N0} open port{(m.PortsInUse == 1 ? "" : "s")} across {distinct} port number{(distinct == 1 ? "" : "s")}.", id, b);
            var counts = Buckets.Select(bk => (bk.Label, Count: m.Hosts.Count(h => h.OpenPorts.Count >= bk.Min && h.OpenPorts.Count <= bk.Max), bk.Color)).ToList();
            k.Item().ShowEntire().Background(Navy).CornerRadius(12).Padding(22).Column(card =>
            {
                card.Spacing(16);
                card.Item().Row(r =>
                {
                    r.RelativeItem().Text("DEVICES BY NUMBER OF OPEN PORTS").FontSize(8.5f).Bold().FontColor(Teal).LetterSpacing(0.04f);
                    r.AutoItem().Text("Share of all devices").FontSize(8.5f).SemiBold().FontColor("#ffffff");
                });
                card.Item().Height(22).Row(bar =>
                {
                    bar.Spacing(2);
                    foreach (var (_, count, color) in counts.Where(z => z.Count > 0)) bar.RelativeItem(count).Background(color);
                    if (n == 0) bar.RelativeItem().Background(NavyCard);
                });
                card.Item().Row(r =>
                {
                    r.Spacing(14);
                    foreach (var (label, count, color) in counts)
                        r.RelativeItem().Column(col =>
                        {
                            col.Item().Row(l => { l.ConstantItem(7).AlignMiddle().Height(7).Background(color).CornerRadius(1.5f); l.RelativeItem().PaddingLeft(6).Text(label).FontSize(8.5f).SemiBold().FontColor("#ffffff"); });
                            col.Item().PaddingTop(6).Row(v =>
                            {
                                v.RelativeItem().Text(count.ToString("N0")).FontSize(22).Bold().FontColor("#ffffff");
                                v.AutoItem().AlignBottom().PaddingBottom(4).Text($"{(n > 0 ? count * 100.0 / n : 0):0}%").FontSize(8.5f).FontColor("#c9d6e8");
                            });
                        });
                });
            });
        });
    }

    /// <summary>The devices with the most open ports; each address links to the device's row in the list.</summary>
    private static void TopDevices(ColumnDescriptor c, Ctx x, ReportBlock b, string id)
    {
        int top = Math.Clamp(b.Top, 1, 20);
        var list = x.M.Hosts.Where(h => h.OpenPorts.Count > 0).OrderByDescending(h => h.OpenPorts.Count).ThenBy(h => h.IpValue).Take(top).ToList();
        c.Item().EnsureSpace(80 + list.Count * 22).Column(k =>
        {
            k.Spacing(8);
            k.Item().BorderTop(1).BorderColor(MRule).PaddingTop(10);
            SectionTitle(k, b.Title.Length > 0 ? b.Title : "Devices with the most open ports", id, $"Top {list.Count} by count", b);
            if (list.Count == 0) { k.Item().Text("No device reported open ports.").FontColor(MInk2); return; }
            int most = list[0].OpenPorts.Count;
            foreach (var (h, i) in list.Select((h, i) => (h, i)))
                k.Item().Background(i % 2 == 0 ? Soft2 : Colors.White).CornerRadius(6).PaddingHorizontal(12).Height(22).Row(r =>
                {
                    r.ConstantItem(112).AlignMiddle().Element(e => x.HasInventory ? e.SectionLink(Anchor(h)) : e).Text(h.Ip).FontFamily(Mono).FontSize(9).FontColor("#1a5fe0");
                    r.RelativeItem(3).AlignMiddle().Text(h.Name.Length > 0 ? h.Name : "Unnamed").SemiBold().ClampLines(1);
                    r.RelativeItem(2).AlignMiddle().Text(h.DeviceTypeName.Length > 0 ? h.DeviceTypeName : "Unidentified").FontColor(MInk2).ClampLines(1);
                    r.ConstantItem(120).AlignMiddle().PaddingHorizontal(8).Height(7).Row(bar =>
                    {
                        float f = (float)Math.Clamp(h.OpenPorts.Count / (double)most, 0.04, 1);
                        bar.RelativeItem(f).Background(TealInk).CornerRadius(3.5f);
                        if (f < 1) bar.RelativeItem(1 - f).Background(Track2).CornerRadius(3.5f);
                    });
                    r.ConstantItem(22).AlignMiddle().AlignRight().Text(h.OpenPorts.Count.ToString()).Bold();
                });
            if (x.HasInventory)
                k.Item().PaddingTop(4).Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8.5f).SemiBold().FontColor(MInk2));
                    t.Span("Select a blue IP to jump to its row. The device list starts on page ");
                    t.BeginPageNumberOfSection("inventory");
                    t.Span(". Ties are ordered by IP.");
                });
        });
    }

    private static string Anchor(HostResult h) => "dev-" + h.Ip;

    /// <summary>"CALIX / GATEWAY", "BROTHER / PRINTER", or "3 DEVICES".</summary>
    private static string CardLabel(Finding f)
    {
        if (f.Hosts.Count > 1) return $"{f.Hosts.Count} DEVICES";
        var h = f.Hosts[0];
        string maker = h.RandomizedMac ? "PRIVATE MAC" : ShortMaker(h);
        string role = h.IsGateway ? "GATEWAY" : Role(h).ToUpperInvariant();
        return maker.Length > 0 ? $"{maker.ToUpperInvariant()}   /   {role}" : role;
    }

    private static (string Title, string Body) SettingText(Finding f) => f.Key switch
    {
        "conflict" => ("Address conflict or a second router", "Two devices claimed the same address, or something else answered for the router. Check for a duplicate static address or a second DHCP server."),
        "telnet" => ("Telnet is open", "Telnet sends passwords as plain text. Check whether SSH can do the same job."),
        "ftp" => ("FTP is open", "FTP logins travel as plain text. Check whether SFTP or FTPS is available."),
        "snmp" => ("SNMP v1/v2c response", "These versions send community strings in plain text. Check whether the device and its monitoring software support SNMPv3 with encryption."),
        "http" => ("Admin page without HTTPS", "The device's web page answers on HTTP only, so its login isn't encrypted. Check whether HTTPS can be turned on."),
        "remote" => ("Remote desktop reachable", "RDP or VNC answers on the network. Fine when intended; check who is meant to reach it."),
        "shares" => ("Shared folders visible", "Anyone on the network can list these folders. Check that each share is meant to be open."),
        "upnp" => ("UPnP port mapping", "Apps on the network can ask the router to open ports. Check which apps need this feature and review the router's active mappings."),
        "imported" => ("Imported report disagrees", "Another tool's report says something different about these devices. Check which one is current."),
        _ => (f.Title, f.Why),
    };

    /// <summary>Settings to review: one card per kind of setting, with the devices it was seen on.</summary>
    private static void Settings(ColumnDescriptor c, Ctx x, ReportBlock b, string id)
    {
        var list = Settings(x.M);
        c.Item().Section("settings").Column(k =>
        {
            k.Spacing(12);
            PageTitle(k, b.Title.Length > 0 ? b.Title : "Settings to review",
                list.Count == 0 ? "The scan flagged nothing during discovery. It did not test for vulnerabilities."
                                : $"The scan flagged {Words(list.Count)} setting{(list.Count == 1 ? "" : "s")} during discovery. It did not test for vulnerabilities.", id, b);
            foreach (var f in list)
            {
                var (t, body) = SettingText(f);
                var ips = string.Join("   ", f.Hosts.Take(6).Select(h => h.Ip)) + (f.Hosts.Count > 6 ? $"   +{f.Hosts.Count - 6} more" : "");
                k.Item().ShowEntire().Background(Soft2).CornerRadius(10).PaddingHorizontal(20).PaddingVertical(11).Column(card =>
                {
                    card.Spacing(3);
                    card.Item().Row(r =>
                    {
                        r.RelativeItem().Text(CardLabel(f)).FontSize(8).Bold().FontColor(f.Check ? Charts.Critical : TealInk).LetterSpacing(0.04f);
                        r.AutoItem().Text(ips).FontFamily(Mono).FontSize(8.5f).FontColor(TealInk);
                    });
                    card.Item().Text(t).FontSize(13).Bold();
                    card.Item().PaddingRight(60).Text(body).FontSize(9.5f).LineHeight(1.35f);
                });
            }
        });
    }

    /// <summary>"Black Toner Cartridge HP 58A" → "Black toner": the words before the part number, without "cartridge" or "unit".</summary>
    private static string SupplyName(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).TakeWhile(w => !w.Any(char.IsDigit))
            .Where(w => !w.Equals("cartridge", StringComparison.OrdinalIgnoreCase) && !w.Equals("unit", StringComparison.OrdinalIgnoreCase)).Take(3).ToList();
        return words.Count == 0 ? name : SentenceCase(Cap(string.Join(' ', words)));
    }

    /// <summary>Printer supplies: a gauge per level each printer reported, and a note for the levels it didn't.</summary>
    private static void Supplies(ColumnDescriptor c, Ctx x, ReportBlock b, string id, string title)
    {
        var printers = x.M.Hosts.Where(h => h.Printer is { Supplies.Count: > 0 }).ToList();
        c.Item().EnsureSpace(150).Column(k =>
        {
            k.Spacing(10);
            SectionTitle(k, title, id, style: b);
            if (printers.Count == 0) { k.Item().Text("No printer reported its supplies.").FontColor(MInk2); return; }
            foreach (var h in printers)
            {
                var pr = h.Printer!;
                var known = pr.Supplies.Where(s => s.Percent != null).ToList();
                var unknown = pr.Supplies.Where(s => s.Percent == null).Select(s => SupplyName(s.Name).ToLowerInvariant()).Distinct().ToList();
                k.Item().ShowEntire().Column(p =>
                {
                    p.Spacing(8);
                    p.Item().Text($"{(h.Model.Length > 0 ? h.Model : h.Vendor ?? "Printer")}   /   {(h.Name.Length > 0 ? h.Name : h.Ip)}").FontSize(9).SemiBold().FontColor(MInk2);
                    p.Item().Row(r =>
                    {
                        r.RelativeItem(3).Inlined(g =>
                        {
                            g.Spacing(10);
                            foreach (var (s, i) in known.Select((s, i) => (s, i)))
                                g.Item().Width(Charts.GaugeWidth).Height(Charts.GaugeHeight).Svg(Charts.Gauge(s.Percent!.Value / 100.0, $"{s.Percent}%", SupplyName(s.Name), s.Percent <= 10 ? Charts.Critical : i % 2 == 0 ? TealInk : x.Accent));
                            if (known.Count == 0) g.Item().Text("No levels reported.").FontColor(MInk2);
                        });
                        if (unknown.Count > 0)
                            r.RelativeItem(2).PaddingLeft(12).Column(n =>
                            {
                                n.Spacing(4);
                                n.Item().Text("LEVELS UNAVAILABLE").FontSize(8).Bold().FontColor(TealInk).LetterSpacing(0.04f);
                                var names = unknown.Take(5).ToList();
                                var listed = names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " or " + names[^1];
                                n.Item().Text($"The printer did not report levels for {listed}{(unknown.Count > 5 ? " and more" : "")}.").FontSize(9.5f).LineHeight(1.35f);
                                n.Item().Text("An unknown level does not mean empty.").FontSize(9).SemiBold().FontColor(MInk2);
                            });
                    });
                });
            }
        });
    }

    /// <summary>The scan method: what was gathered and the offline databases it was matched against.</summary>
    private static void ScanMethod(ColumnDescriptor c, Ctx x, ReportBlock b, string id)
    {
        var m = x.M;
        var oui = OuiDatabase.Shared; var models = DeviceDatabase.Shared; var ports = PortDatabase.Shared;
        int types = m.Data(DataSource.ChecksAnswered).Rows.Count;
        c.Item().ShowEntire().Background(Navy).CornerRadius(12).PaddingHorizontal(22).PaddingVertical(20).Column(k =>
        {
            k.Spacing(8);
            k.Item().Part(id + ".title").Text($"{(b.Title.Length > 0 ? b.Title : "Scan method").ToUpperInvariant()}   /   OFFLINE IDENTIFICATION").FontSize(8.5f).Bold().FontColor(Teal).LetterSpacing(0.04f);
            k.Item().Text($"{m.Evidence:N0} observations from {types} response type{(types == 1 ? "" : "s")}").FontSize(15).Bold().FontColor("#ffffff");
            k.Item().PaddingRight(110).Text(
                $"The scanner used ping, ARP, TCP and passive listening to find devices. It matched responses against local records for {oui.Count:N0} MAC address blocks, " +
                $"{models.ModelCount:N0} device models and {ports.ServiceCount:N0} port and service names. The engine supports {Methods.Length} checks.")
                .FontSize(9.5f).FontColor("#d5deec").LineHeight(1.45f);
        });
    }

    /// <summary>The device list: nine devices a page, each with its open ports, the address range in each page's title line.</summary>
    private static void ModernInventory(ColumnDescriptor c, Ctx x, ReportBlock b, string id)
    {
        var hosts = x.M.Hosts;
        var pages = hosts.Chunk(InventoryRows).ToList();
        if (pages.Count == 0) pages.Add([]);
        c.Item().Section("inventory").Column(all =>
        {
            for (int pg = 0; pg < pages.Count; pg++)
            {
                var chunk = pages[pg];
                if (pg > 0) all.Item().PageBreak();
                all.Item().Column(k =>
                {
                    k.Spacing(12);
                    var lead = chunk.Length == 0 ? "No devices answered." : $"{chunk[0].Ip}   to   {chunk[^1].Ip}    /    Ping in milliseconds. A dash means no time was recorded.";
                    PageTitle(k, b.Title.Length > 0 ? b.Title : "Device inventory", lead, pg == 0 ? id : id + $".p{pg}", b,
                        right: x.HasPorts ? r => r.AutoItem().AlignBottom().PaddingBottom(6).SectionLink("ports").Text("Back to port overview").FontSize(9.5f).SemiBold().FontColor("#1a5fe0") : null);
                    k.Item().Background(Navy).CornerRadius(8).PaddingHorizontal(12).PaddingVertical(9).Row(r => InventoryColumns(r,
                        e => e.Text("ADDRESS   /   MAC").FontSize(8).Bold().FontColor(Teal),
                        e => e.Text("NAME   /   TYPE").FontSize(8).Bold().FontColor(Teal),
                        e => e.Text("VENDOR   /   MODEL").FontSize(8).Bold().FontColor(Teal),
                        e => e.AlignRight().Text("PING").FontSize(8).Bold().FontColor(Teal)));
                    k.Item().Column(rows =>
                    {
                        rows.Spacing(2);
                        foreach (var (h, i) in chunk.Select((h, i) => (h, i)))
                            rows.Item().Section(Anchor(h)).Background(i % 2 == 0 ? Soft2 : Colors.White).CornerRadius(6).PaddingHorizontal(12).PaddingVertical(7).Column(row =>
                            {
                                row.Spacing(1);
                                row.Item().Row(r => InventoryColumns(r,
                                    e => e.Column(z => { z.Item().Text(h.Ip).Bold().FontSize(9.5f); z.Item().Text(h.Mac ?? "—").FontFamily(Mono).FontSize(7.5f).FontColor(MInk2); }),
                                    e => e.Column(z =>
                                    {
                                        z.Item().Text(t =>
                                        {
                                            t.ClampLines(1);
                                            t.Span(h.Name.Length > 0 ? h.Name : "Unnamed").SemiBold();
                                            foreach (var badge in h.Badges.Where(bd => bd.Warn).Take(2)) t.Span("  " + badge.Text).FontSize(7).Bold().FontColor(Charts.Critical);
                                        });
                                        z.Item().Text(h.DeviceTypeName.Length > 0 ? h.DeviceTypeName : "Unidentified").FontSize(8.5f).FontColor(MInk2).ClampLines(1);
                                    }),
                                    e => e.Column(z =>
                                    {
                                        z.Item().Text(h.RandomizedMac ? "Private MAC (randomized)" : h.Vendor ?? "—").SemiBold().ClampLines(1);
                                        if (h.Model.Length > 0) z.Item().Text(h.Model).FontSize(8.5f).FontColor(MInk2).ClampLines(1);
                                    }),
                                    e => e.AlignRight().Text(h.PingMs is double p ? (p < 1 ? "<1" : $"{p:0}") : "—").FontFamily(Mono).FontSize(9)));
                                var ports = h.OpenPorts.Select(p => h.PortName(p) is { } s ? $"{s} {p}" : p.ToString()).ToList();
                                row.Item().Text(ports.Count > 0 ? string.Join("   /   ", ports) : "No open ports reported")
                                    .FontSize(8.5f).SemiBold().FontColor(ports.Count > 0 ? TealInk : MInk2).ClampLines(1);
                            });
                    });
                });
            }
        });
    }

    private static void InventoryColumns(RowDescriptor r, Action<IContainer> a, Action<IContainer> b, Action<IContainer> c, Action<IContainer> d)
    {
        r.ConstantItem(118).Element(a);
        r.RelativeItem(2.3f).PaddingRight(8).Element(b);
        r.RelativeItem(2.6f).PaddingRight(8).Element(c);
        r.ConstantItem(34).Element(d);
    }
}
