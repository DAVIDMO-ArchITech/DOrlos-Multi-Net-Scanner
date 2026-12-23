using System.Text.Json;
using System.Text.Json.Serialization;

namespace MultiNetScanner.Core;

/// <summary>The pieces a report is made of, top to bottom.</summary>
public enum BlockKind
{
    Heading, Text, Numbers, Chart, AddressMap, Connections, WorthALook, Devices, About, PageBreak,
}

/// <summary>The prebuilt chart types.</summary>
public enum ChartKind { Donut, Bars, Meters, Table }

/// <summary>What a chart shows.</summary>
public enum DataSource
{
    DeviceTypes, Makers, Services, OperatingSystems, FoundBy, ChecksAnswered, IdentificationDepth, SubnetUsage, NewVsKnown, Confidence, PrinterSupplies,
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

    public ReportBlock Clone() => (ReportBlock)MemberwiseClone();

    [JsonIgnore] public string Summary => Kind switch
    {
        BlockKind.Chart => $"{Names.Chart(Chart)} · {Names.Source(Source)}" + (Half ? " · half width" : ""),
        BlockKind.Heading or BlockKind.Text => (Title.Length > 0 ? Title : Text.Length > 40 ? Text[..40] + "…" : Text) + (Half ? " · half width" : ""),
        BlockKind.Devices => Evidence ? "with evidence" : "facts only",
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
    public string Company { get; set; } = "";
    public string PreparedBy { get; set; } = "";
    /// <summary>The logo, PNG or JPEG, kept inside the design so a shared file brings it along.</summary>
    public string? LogoBase64 { get; set; }
    public string Accent { get; set; } = Charts.Blue;
    public bool A4 { get; set; }
    public bool Cover { get; set; } = true;
    public List<ReportBlock> Blocks { get; set; } = new();
    /// <summary>Built-in designs can't be deleted; editing one saves a copy.</summary>
    public bool BuiltIn { get; set; }

    [JsonIgnore] public byte[]? Logo => LogoBase64 is { Length: > 0 } b ? Convert.FromBase64String(b) : null;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static ReportDesign? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<ReportDesign>(json, Json); } catch (JsonException) { return null; }
    }
    public ReportDesign Clone() { var c = FromJson(ToJson())!; c.BuiltIn = false; return c; }

    // ── The designs that come with the app ────────────────────────────────────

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
        Blocks = [new() { Kind = BlockKind.Numbers }, new() { Kind = BlockKind.Devices, Title = "Devices", Evidence = false }],
    };

    public static List<ReportDesign> BuiltIns() => [Full(), Summary(), DeviceList()];
}

/// <summary>Plain names for the designer's lists.</summary>
public static class Names
{
    public static string Kind(BlockKind k) => k switch
    {
        BlockKind.Heading => "Heading", BlockKind.Text => "Text", BlockKind.Numbers => "Headline numbers", BlockKind.Chart => "Chart",
        BlockKind.AddressMap => "Address map", BlockKind.Connections => "How it's connected", BlockKind.WorthALook => "Worth a look",
        BlockKind.Devices => "Device list", BlockKind.About => "About this report", BlockKind.PageBreak => "Page break", _ => k.ToString(),
    };

    public static string Chart(ChartKind c) => c switch
    {
        ChartKind.Donut => "Donut", ChartKind.Bars => "Bars", ChartKind.Meters => "Meters", ChartKind.Table => "Table", _ => c.ToString(),
    };

    public static string Source(DataSource s) => s switch
    {
        DataSource.DeviceTypes => "Device types", DataSource.Makers => "Makers", DataSource.Services => "Services (ports in use)",
        DataSource.OperatingSystems => "Operating systems", DataSource.FoundBy => "How devices were found", DataSource.ChecksAnswered => "Checks each device answered",
        DataSource.IdentificationDepth => "How well each device is known", DataSource.SubnetUsage => "Addresses used per network",
        DataSource.NewVsKnown => "New vs. seen before", DataSource.Confidence => "Identification confidence", DataSource.PrinterSupplies => "Printer and copier supplies",
        _ => s.ToString(),
    };
}
