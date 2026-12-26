using System.Text.Json;
using System.Text.Json.Serialization;

namespace MultiNetScanner.Core;

/// <summary>The pieces a report is made of, top to bottom.</summary>
public enum BlockKind
{
    Heading, Text, Numbers, Chart, AddressMap, Connections, WorthALook, Devices, About, PageBreak,
    /// <summary>How the scan works: the ways devices are asked and the size of the databases behind it.</summary>
    Engine,
    /// <summary>The settings worth checking, said in a sentence or two, pointing to their page.</summary>
    Review,
    /// <summary>How many devices have no open ports, one, a few or many, as one bar across the network.</summary>
    PortSpread,
    /// <summary>The devices with the most open ports, each linked to its row in the device list.</summary>
    TopDevices,
}

/// <summary>How the whole report looks. Classic: a cover page and cards. Modern: a navy band on page one, big page
/// titles and a paged device list.</summary>
public enum ReportStyle { Classic, Modern }

/// <summary>The prebuilt chart types.</summary>
public enum ChartKind { Donut, Bars, Meters, Table, Gauge }

/// <summary>How a piece of text lines up.</summary>
public enum TextAlign { Left, Center, Right }

/// <summary>What a chart shows.</summary>
public enum DataSource
{
    DeviceTypes, Makers, Services, OperatingSystems, FoundBy, ChecksAnswered, IdentificationDepth, SubnetUsage, NewVsKnown, Confidence, PrinterSupplies,
    // One bar per device, from a number every device has.
    PingTime, OpenPortsPerDevice, FactsPerDevice,
}

/// <summary>One piece of a report. Two half-width pieces in a row sit side by side.</summary>
public sealed class ReportBlock
{
    public BlockKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public ChartKind Chart { get; set; } = ChartKind.Bars;
    public DataSource Source { get; set; } = DataSource.DeviceTypes;
    /// <summary>Half the page width, so two can sit side by side.</summary>
    public bool Half { get; set; }
    /// <summary>The most rows a chart shows (the rest fold into "Other" where that makes sense).</summary>
    public int Top { get; set; } = 10;
    /// <summary>Device list: show each device's evidence table.</summary>
    public bool Evidence { get; set; } = true;
    /// <summary>Device list: one table row per device instead of a card each.</summary>
    public bool Compact { get; set; }
    /// <summary>Text size in points; 0 uses the piece's usual size.</summary>
    public double Size { get; set; }
    /// <summary>Text colour (#rrggbb); empty uses the usual ink.</summary>
    public string Color { get; set; } = "";
    public bool Bold { get; set; }
    public TextAlign Align { get; set; }

    public ReportBlock Clone() => (ReportBlock)MemberwiseClone();

    [JsonIgnore] public string Summary => Kind switch
    {
        BlockKind.Chart => $"{Names.Chart(Chart)} · {Names.Source(Source)}" + (Half ? " · half width" : ""),
        BlockKind.Heading or BlockKind.Text => (Title.Length > 0 ? Title : Text.Length > 40 ? Text[..40] + "…" : Text) + (Half ? " · half width" : ""),
        BlockKind.Devices => Compact ? "table, one row each" : Evidence ? "cards with evidence" : "cards, facts only",
        _ => Title,
    };

    [JsonIgnore] public string KindName => Names.Kind(Kind);

    public static ReportBlock Chart_(DataSource source, ChartKind chart, string title, bool half = true, int top = 10) =>
        new() { Kind = BlockKind.Chart, Source = source, Chart = chart, Title = title, Half = half, Top = top };
}

/// <summary>
/// A saved report layout: title, logo, colors and the pieces in order. Saved with the app's settings (registry or the
/// app's folder) and shareable as a .mnreport file, logo included.
/// </summary>
public sealed class ReportDesign
{
    public string Name { get; set; } = "My report";
    /// <summary>Blank uses the scan's own title.</summary>
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "Network discovery report";
    /// <summary>The big name on the cover, under the logo.</summary>
    public string Brand { get; set; } = DefaultBrand;
    /// <summary>The paragraph on the cover; empty leaves it out.</summary>
    public string CoverText { get; set; } = DefaultCoverText;
    /// <summary>The font for the whole report.</summary>
    public string Font { get; set; } = "Segoe UI";
    /// <summary>No logo at all (otherwise the chosen logo, or D.Orlo's when none is chosen).</summary>
    public bool NoLogo { get; set; }
    public string Company { get; set; } = "";
    public string PreparedBy { get; set; } = "";
    /// <summary>The logo, PNG or JPEG, kept inside the design so a shared file brings it along.</summary>
    public string? LogoBase64 { get; set; }
    public string Accent { get; set; } = Charts.Blue;
    public bool A4 { get; set; }
    public bool Cover { get; set; } = true;
    public ReportStyle Style { get; set; }
    public List<ReportBlock> Blocks { get; set; } = new();
    /// <summary>Built-in designs can't be deleted; editing one saves a copy.</summary>
    public bool BuiltIn { get; set; }

    /// <summary>The picture chosen for this design, if any.</summary>
    [JsonIgnore] public byte[]? Logo => LogoBase64 is { Length: > 0 } b ? Convert.FromBase64String(b) : null;
    /// <summary>What the report shows: the chosen picture, D.Orlo's logo when none is chosen, or nothing.</summary>
    [JsonIgnore] public byte[]? ShownLogo => NoLogo ? null : Logo ?? DefaultLogo;

    public const string DefaultBrand = "D.Orlo's Multi-Net Scanner";
    public const string DefaultCoverText =
        "Found by ping, ARP, TCP and listening; identified by asking every device the ways it answers: SNMP, the Printer MIB, " +
        "UPnP, Bonjour, NetBIOS, IPP, AirPlay, Cast, Roku, WS-Discovery, MikroTik and Ubiquiti discovery, LLDP and CDP, " +
        "then matched against a device database of tens of thousands of models.";
    public static readonly string[] Fonts = ["Segoe UI", "Calibri", "Arial", "Georgia", "Cambria", "Verdana", "Bahnschrift"];

    private static byte[]? _defaultLogo;
    /// <summary>D.Orlo's logo, built into the app.</summary>
    public static byte[]? DefaultLogo => _defaultLogo ??= ReadLogo();
    private static byte[]? ReadLogo()
    {
        using var s = typeof(ReportDesign).Assembly.GetManifestResourceStream("MultiNetScanner.Core.logo.png");
        if (s == null) return null;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>Puts another design's contents into this one (undo and redo), keeping its name.</summary>
    public void CopyFrom(ReportDesign other)
    {
        var name = Name; var builtIn = BuiltIn;
        foreach (var p in typeof(ReportDesign).GetProperties().Where(p => p.CanWrite)) p.SetValue(this, p.GetValue(other));
        Blocks = other.Blocks.Select(b => b.Clone()).ToList();
        Name = name; BuiltIn = builtIn;
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static ReportDesign? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<ReportDesign>(json, Json); } catch (JsonException) { return null; }
    }
    public ReportDesign Clone() { var c = FromJson(ToJson())!; c.BuiltIn = false; return c; }

    // ── The designs that come with the app ────────────────────────────────────

    /// <summary>
    /// The default, in the Modern look: page one has the navy band with the counts, the device mix and the review notes;
    /// page two the open ports across the network; page three the settings to review, printer supplies and how the scan
    /// works; then the device list, nine devices a page, so it grows with the network and every page stays readable.
    /// </summary>
    public static ReportDesign Standard() => new()
    {
        Name = "Standard report", BuiltIn = true, Style = ReportStyle.Modern,
        Blocks =
        [
            new() { Kind = BlockKind.Numbers },
            ReportBlock.Chart_(DataSource.DeviceTypes, ChartKind.Bars, "Device mix", top: 7),
            ReportBlock.Chart_(DataSource.IdentificationDepth, ChartKind.Donut, "Identification detail"),
            new() { Kind = BlockKind.Review, Title = "Review notes" },
            new() { Kind = BlockKind.PageBreak },
            new() { Kind = BlockKind.PortSpread, Title = "Open ports across the network" },
            ReportBlock.Chart_(DataSource.Services, ChartKind.Bars, "Most common ports", half: false, top: 10),
            new() { Kind = BlockKind.TopDevices, Title = "Devices with the most open ports", Top = 5 },
            new() { Kind = BlockKind.PageBreak },
            new() { Kind = BlockKind.WorthALook, Title = "Settings to review" },
            ReportBlock.Chart_(DataSource.PrinterSupplies, ChartKind.Gauge, "Printer supplies", half: false),
            new() { Kind = BlockKind.Engine, Title = "Scan method" },
            new() { Kind = BlockKind.PageBreak },
            new() { Kind = BlockKind.Devices, Title = "Device inventory", Evidence = false, Compact = true },
            ReportBlock.Chart_(DataSource.ChecksAnswered, ChartKind.Bars, "Discovery responses", half: false, top: 8),
        ],
    };

    public static ReportDesign Full() => new()
    {
        Name = "Full report", BuiltIn = true,
        Blocks =
        [
            new() { Kind = BlockKind.Heading, Title = "At a glance" },
            new() { Kind = BlockKind.Numbers },
            ReportBlock.Chart_(DataSource.DeviceTypes, ChartKind.Donut, "What's on the network"),
            ReportBlock.Chart_(DataSource.SubnetUsage, ChartKind.Meters, "How full each network is"),
            ReportBlock.Chart_(DataSource.Services, ChartKind.Bars, "Services in use (devices per port)"),
            ReportBlock.Chart_(DataSource.Makers, ChartKind.Bars, "Makers"),
            ReportBlock.Chart_(DataSource.OperatingSystems, ChartKind.Bars, "Operating systems"),
            ReportBlock.Chart_(DataSource.FoundBy, ChartKind.Bars, "How devices were found"),
            new() { Kind = BlockKind.AddressMap, Title = "Address map" },
            new() { Kind = BlockKind.Connections, Title = "How it's connected" },
            new() { Kind = BlockKind.PageBreak },
            new() { Kind = BlockKind.Heading, Title = "How devices were identified", Text = "Every way a device answered, and what each answer was worth. Each fact keeps its source and a confidence, so the device type is a vote, not a guess." },
            ReportBlock.Chart_(DataSource.IdentificationDepth, ChartKind.Donut, "How well we know each device"),
            ReportBlock.Chart_(DataSource.ChecksAnswered, ChartKind.Bars, "Devices that answered each check"),
            ReportBlock.Chart_(DataSource.PrinterSupplies, ChartKind.Meters, "Printer and copier supplies", half: false),
            new() { Kind = BlockKind.WorthALook, Title = "Worth a look" },
            new() { Kind = BlockKind.PageBreak },
            new() { Kind = BlockKind.Devices, Title = "Device inventory" },
            new() { Kind = BlockKind.About, Title = "About this report" },
        ],
    };

    public static ReportDesign Summary() => new()
    {
        Name = "One-page summary", BuiltIn = true, Cover = false,
        Blocks =
        [
            new() { Kind = BlockKind.Numbers },
            ReportBlock.Chart_(DataSource.DeviceTypes, ChartKind.Donut, "What's on the network"),
            ReportBlock.Chart_(DataSource.SubnetUsage, ChartKind.Meters, "How full each network is"),
            ReportBlock.Chart_(DataSource.Services, ChartKind.Bars, "Services in use", top: 8),
            ReportBlock.Chart_(DataSource.Makers, ChartKind.Bars, "Makers", top: 8),
            new() { Kind = BlockKind.WorthALook, Title = "Worth a look" },
        ],
    };

    public static ReportDesign DeviceList() => new()
    {
        Name = "Device list", BuiltIn = true, Cover = false,
        Blocks = [new() { Kind = BlockKind.Numbers }, new() { Kind = BlockKind.Devices, Title = "Devices", Evidence = false, Compact = true }],
    };

    public static List<ReportDesign> BuiltIns() => [Standard(), Full(), Summary(), DeviceList()];
}

/// <summary>Plain names for the designer's lists.</summary>
public static class Names
{
    public static string Kind(BlockKind k) => k switch
    {
        BlockKind.Heading => "Heading", BlockKind.Text => "Text", BlockKind.Numbers => "Headline numbers", BlockKind.Chart => "Chart",
        BlockKind.AddressMap => "Address map", BlockKind.Connections => "How it's connected", BlockKind.WorthALook => "Worth a look",
        BlockKind.Devices => "Device list", BlockKind.About => "About this report", BlockKind.PageBreak => "Page break",
        BlockKind.Engine => "How this scan works", BlockKind.Review => "Review notes", BlockKind.PortSpread => "Open ports spread",
        BlockKind.TopDevices => "Most open ports", _ => k.ToString(),
    };

    public static string Chart(ChartKind c) => c switch
    {
        ChartKind.Donut => "Pie (donut)", ChartKind.Bars => "Bars", ChartKind.Meters => "Level bars", ChartKind.Table => "Table", ChartKind.Gauge => "Gauges", _ => c.ToString(),
    };

    public static string Source(DataSource s) => s switch
    {
        DataSource.DeviceTypes => "Device types", DataSource.Makers => "Makers", DataSource.Services => "Services (ports in use)",
        DataSource.OperatingSystems => "Operating systems", DataSource.FoundBy => "How devices were found", DataSource.ChecksAnswered => "Checks each device answered",
        DataSource.IdentificationDepth => "How well each device is known", DataSource.SubnetUsage => "Addresses used per network",
        DataSource.NewVsKnown => "New vs. seen before", DataSource.Confidence => "Identification confidence", DataSource.PrinterSupplies => "Printer and copier supplies",
        DataSource.PingTime => "Time each device took to answer (ms)", DataSource.OpenPortsPerDevice => "Open ports on each device",
        DataSource.FactsPerDevice => "Facts found about each device",
        _ => s.ToString(),
    };
}
