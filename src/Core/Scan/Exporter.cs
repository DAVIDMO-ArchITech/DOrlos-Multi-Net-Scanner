using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;

namespace MultiNetScanner.Core;

public enum ExportFormat { Excel, Csv, Tsv, Html, Xml, Json, Text, IpList, IpPortList, Pdf, RawText, Word }

/// <summary>Writes scan results in every format people ask for.</summary>
public static class Exporter
{
    public static readonly (ExportFormat Format, string Name, string Ext)[] Formats =
    [
        (ExportFormat.Pdf, "PDF report", "pdf"),
        (ExportFormat.Excel, "Excel workbook", "xlsx"),
        (ExportFormat.Word, "Word document", "docx"),
        (ExportFormat.Csv, "CSV (Excel and other spreadsheets)", "csv"),
        (ExportFormat.Tsv, "Tab-separated text", "tsv"),
        (ExportFormat.Html, "HTML report", "html"),
        (ExportFormat.Xml, "XML", "xml"),
        (ExportFormat.Json, "JSON", "json"),
        (ExportFormat.Text, "Plain text (every detail)", "txt"),
        (ExportFormat.RawText, "Raw text (IP, MAC, device, ports)", "txt"),
        (ExportFormat.IpList, "IP list (one per line)", "txt"),
        (ExportFormat.IpPortList, "IP:port list", "txt"),
    ];

    internal static readonly (string Header, Func<HostResult, string?> Value)[] Columns =
    [
        ("IP", h => h.Ip),
        ("Status", h => h.IsAlive ? "Alive" : "Dead"),
        ("Name", h => h.Name),
        ("Device type", h => h.DeviceTypeName),
        ("Confidence", h => h.DeviceConfidence),
        ("Why", h => h.DeviceReason),
        ("MAC", h => h.Mac),
        ("Vendor", h => h.Vendor),
        ("Vendor country", h => h.VendorCountry),
        ("Network card maker", h => h.MacVendor),
        ("Model", h => h.Model),
        ("SNMP object ID", h => h.Snmp?.ObjectId),
        ("Serial", h => h.Printer?.Serial ?? h.Discovery.Select(d => d.Serial).FirstOrDefault(x => !string.IsNullOrEmpty(x))),
        ("Page count", h => h.Printer?.PageCount?.ToString()),
        ("Supplies", h => h.Printer?.SuppliesText),
        ("Model support status", h => h.SnmpIdentity?.Status),
        ("OS guess", h => h.OsGuess),
        ("Ping ms", h => h.PingMs?.ToString("0")),
        ("TTL", h => h.Ttl?.ToString()),
        ("Packet loss %", h => h.PacketLoss?.ToString("0")),
        ("DNS name", h => h.DnsName),
        ("NetBIOS name", h => h.NetBiosName),
        ("Workgroup", h => h.Workgroup),
        ("Logged-on user", h => h.LoggedOnUser),
        ("Bonjour name", h => h.MdnsName),
        ("Open ports", h => h.OpenPortsText),
        ("Filtered ports", h => h.FilteredPortsText),
        ("Services", h => h.ServicesText),
        ("Web", h => h.WebText),
        ("Shares", h => h.SharesText),
        ("SNMP name", h => h.Snmp?.Name),
        ("SNMP description", h => h.Snmp?.Description),
        ("SNMP location", h => h.Snmp?.Location),
        ("UPnP name", h => h.Upnp?.FriendlyName),
        ("UPnP model", h => h.Upnp is { } u ? $"{u.Manufacturer} {u.Model} {u.ModelNumber}".Trim() : null),
        ("Found by", h => string.Join(" + ", h.FoundBy)),
        ("Subnet", h => h.Subnet),
        ("Switchport", h => h.Location is null ? null : h.LocationText),
        ("VLAN", h => h.VlanText),
        ("Scan", h => h.Plan),
        ("New device", h => h.IsNew ? "Yes" : ""),
        ("Comment", h => h.Comment),
        ("Scanned", h => h.ScannedAt.ToString("yyyy-MM-dd HH:mm:ss")),
    ];

    /// <summary>Every column an export can have, in order.</summary>
    public static IReadOnlyList<string> ColumnNames => Columns.Select(c => c.Header).ToList();

    /// <summary>The columns ticked until the user picks their own: what most people need, without the long tail.</summary>
    public static readonly string[] DefaultColumns =
        ["IP", "Status", "Name", "Device type", "MAC", "Vendor", "Model", "Serial", "OS guess", "Ping ms", "DNS name",
         "Open ports", "Services", "Web", "Shares", "Subnet", "Switchport", "VLAN", "New device", "Comment"];

    /// <summary>The formats laid out in columns, where the user can choose which columns go in.</summary>
    public static bool UsesColumns(ExportFormat f) => f is ExportFormat.Excel or ExportFormat.Word or ExportFormat.Csv or ExportFormat.Tsv
        or ExportFormat.Html or ExportFormat.Xml or ExportFormat.Text;

    private static (string Header, Func<HostResult, string?> Value)[] Pick(IReadOnlyCollection<string>? columns) =>
        columns is null ? Columns : Columns.Where(c => columns.Contains(c.Header)).ToArray() is { Length: > 0 } picked ? picked : Columns;

    /// <summary>How an Excel workbook spreads the devices: one sheet, a sheet per subnet, or a sheet per scan plan.</summary>
    public static Func<HostResult, string>? SheetsBy(string? choice) => choice switch
    {
        "Subnet" => h => h.Subnet,
        "Plan" => h => h.Plan,
        _ => null,
    };

    /// <param name="columns">Which columns to include (by header), or null for all of them.</param>
    /// <param name="excelSheets">Excel only: "One", "Subnet" or "Plan" (see <see cref="SheetsBy"/>).</param>
    public static void Export(string path, IReadOnlyList<HostResult> hosts, ExportFormat format, string title, IReadOnlyCollection<string>? columns = null, string? excelSheets = null)
    {
        if (format == ExportFormat.Excel) { XlsxExport.Write(path, hosts, Pick(columns), title, SheetsBy(excelSheets)); return; }
        if (format == ExportFormat.Pdf) { ScanReport.Write(path, hosts, title); return; }
        if (format == ExportFormat.Word) { DocxExport.Write(path, hosts, Pick(columns ?? DefaultColumns), title); return; }
        File.WriteAllText(path, Render(hosts, format, title, columns), new UTF8Encoding(format is ExportFormat.Csv or ExportFormat.Tsv));
    }

    public static string Render(IReadOnlyList<HostResult> hosts, ExportFormat format, string title, IReadOnlyCollection<string>? columns = null) => format switch
    {
        ExportFormat.Excel => throw new NotSupportedException("Excel workbooks are binary: use Export()."),
        ExportFormat.Pdf => throw new NotSupportedException("PDF reports are binary: use Export()."),
        ExportFormat.Word => throw new NotSupportedException("Word documents are binary: use Export()."),
        ExportFormat.RawText => RawText(hosts, title),
        ExportFormat.Csv => Delimited(hosts, ',', Pick(columns)),
        ExportFormat.Tsv => Delimited(hosts, '\t', Pick(columns)),
        ExportFormat.Html => columns is null ? Html(hosts, title) : HtmlTable(hosts, title, Pick(columns)),
        ExportFormat.Xml => Xml(hosts, title, Pick(columns)),
        ExportFormat.Json => Json(hosts),
        ExportFormat.Text => Text(hosts, title, Pick(columns)),
        ExportFormat.IpList => string.Join(Environment.NewLine, hosts.Select(h => h.Ip)) + Environment.NewLine,
        ExportFormat.IpPortList => string.Join(Environment.NewLine, hosts.SelectMany(h => h.OpenPorts.Select(p => $"{h.Ip}:{p}"))) + Environment.NewLine,
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    private static string Delimited(IReadOnlyList<HostResult> hosts, char sep, (string Header, Func<HostResult, string?> Value)[] Columns)
    {
        string Esc(string? s)
        {
            s ??= "";
            if (sep == '\t') return s.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
            // Leading = + - @ would make Excel run the cell as a formula
            if (s.Length > 0 && "=+-@".Contains(s[0])) s = "'" + s;
            return s.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
        }
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(sep, Columns.Select(c => Esc(c.Header))));
        foreach (var h in hosts) sb.AppendLine(string.Join(sep, Columns.Select(c => Esc(c.Value(h)))));
        return sb.ToString();
    }

    private static string Text(IReadOnlyList<HostResult> hosts, string title, (string Header, Func<HostResult, string?> Value)[] Columns)
    {
        var sb = new StringBuilder();
        sb.AppendLine(title);
        sb.AppendLine(new string('=', title.Length));
        foreach (var h in hosts)
        {
            sb.AppendLine();
            sb.AppendLine($"{h.Ip}  {h.Name}  [{(h.IsAlive ? "alive" : "dead")}]");
            foreach (var (header, value) in Columns.Where(c => c.Header is not ("IP" or "Status" or "Name")))
            {
                var v = value(h);
                if (!string.IsNullOrWhiteSpace(v)) sb.AppendLine($"  {header,-18} {v}");
            }
        }
        return sb.ToString();
    }

    /// <summary>One line per device: IP, MAC, maker, type, name, model, open ports. Nothing else.</summary>
    private static string RawText(IReadOnlyList<HostResult> hosts, string title)
    {
        static string Cut(string? s, int n) => (s ?? "").Length <= n ? (s ?? "").PadRight(n) : s![..(n - 1)] + "…";
        var sb = new StringBuilder();
        sb.AppendLine($"# {title} · {DateTime.Now:yyyy-MM-dd HH:mm} · {hosts.Count} device(s)");
        sb.AppendLine($"# {"IP",-15} {"MAC",-17} {Cut("Maker", 22)} {Cut("Type", 20)} {Cut("Name", 28)} {Cut("Model", 30)} Ports");
        foreach (var h in hosts)
            sb.AppendLine($"{h.Ip,-17} {h.Mac ?? "-",-17} {Cut(h.RandomizedMac ? "(private MAC)" : h.VendorShort ?? h.Vendor, 22)} {Cut(h.DeviceTypeName, 20)} {Cut(h.Name, 28)} {Cut(h.Model, 30)} " +
                          string.Join(",", h.OpenPorts.Select(p => h.PortName(p) is { } sv ? $"{p}/{sv}" : p.ToString())));
        return sb.ToString();
    }

    private static string Xml(IReadOnlyList<HostResult> hosts, string title, (string Header, Func<HostResult, string?> Value)[] Columns)
    {
        static string Tag(string header) => new string(header.Where(char.IsLetterOrDigit).ToArray());
        var doc = new XDocument(new XElement("scan",
            new XAttribute("title", title), new XAttribute("generator", "D.Orlo's Multi-Net Scanner"), new XAttribute("date", DateTime.Now.ToString("s")),
            hosts.Select(h => new XElement("host",
                Columns.Select(c => (c.Header, V: c.Value(h))).Where(c => !string.IsNullOrEmpty(c.V)).Select(c => new XElement(Tag(c.Header), Clean(c.V!)))))));
        return doc.Declaration + doc.ToString();
    }

    private static string Clean(string s) => new(s.Where(XmlConvertIsValid).ToArray());
    private static bool XmlConvertIsValid(char c) => c == '\t' || c == '\n' || c == '\r' || c >= 0x20 && c != 0xFFFE && c != 0xFFFF;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    private static string Json(IReadOnlyList<HostResult> hosts) => JsonSerializer.Serialize(hosts, JsonOptions);

    /// <summary>An HTML table with exactly the columns picked.</summary>
    private static string HtmlTable(IReadOnlyList<HostResult> hosts, string title, (string Header, Func<HostResult, string?> Value)[] cols)
    {
        static string E(string? s) => WebUtility.HtmlEncode(s ?? "");
        var sb = new StringBuilder();
        sb.Append($$"""
            <!DOCTYPE html>
            <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>{{E(title)}}</title>
            <style>
              :root { color-scheme: light dark; --brand:#0EA5E9; --line:color-mix(in srgb, currentColor 14%, transparent); }
              body { font: 14px/1.45 "Segoe UI", system-ui, sans-serif; margin: 28px; }
              h1 { font-size: 22px; margin: 0 0 4px; } .sub { opacity:.7; margin-bottom: 18px; }
              table { border-collapse: collapse; width: 100%; } th, td { text-align:left; padding:7px 9px; border-bottom:1px solid var(--line); vertical-align: top; }
              th { position: sticky; top: 0; background: Canvas; font-weight: 600; } tr:hover td { background: color-mix(in srgb, var(--brand) 7%, transparent); }
              .dead { opacity:.5 } footer { margin-top: 18px; opacity: .6; font-size: 12px; }
            </style></head><body>
            <h1>{{E(title)}}</h1>
            <div class="sub">{{hosts.Count(h => h.IsAlive)}} live devices · {{hosts.Count}} addresses listed · {{DateTime.Now:f}}</div>
            <table><thead><tr>
            """);
        foreach (var c in cols) sb.Append($"<th>{E(c.Header)}</th>");
        sb.Append("</tr></thead><tbody>");
        foreach (var h in hosts)
        {
            sb.Append($"<tr class=\"{(h.IsAlive ? "" : "dead")}\">");
            foreach (var c in cols) sb.Append($"<td>{E(c.Value(h))}</td>");
            sb.Append("</tr>");
        }
        sb.Append("</tbody></table><footer>Made with D.Orlo's Multi-Net Scanner</footer></body></html>");
        return sb.ToString();
    }

    private static string Html(IReadOnlyList<HostResult> hosts, string title)
    {
        static string E(string? s) => WebUtility.HtmlEncode(s ?? "");
        var alive = hosts.Count(h => h.IsAlive);
        var sb = new StringBuilder();
        sb.Append($$"""
            <!DOCTYPE html>
            <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>{{E(title)}}</title>
            <style>
              :root { color-scheme: light dark; --brand:#0EA5E9; --line:color-mix(in srgb, currentColor 14%, transparent); }
              body { font: 14px/1.45 "Segoe UI", system-ui, sans-serif; margin: 28px; }
              h1 { font-size: 22px; margin: 0 0 4px; } .sub { opacity:.7; margin-bottom: 18px; }
              .chips span { display:inline-block; padding:4px 10px; margin:0 6px 8px 0; border-radius:99px; background:color-mix(in srgb, var(--brand) 16%, transparent); }
              table { border-collapse: collapse; width: 100%; } th, td { text-align:left; padding:7px 9px; border-bottom:1px solid var(--line); vertical-align: top; }
              th { position: sticky; top: 0; background: Canvas; font-weight: 600; } tr:hover td { background: color-mix(in srgb, var(--brand) 7%, transparent); }
              .dead { opacity:.5 } .mono { font-family: Consolas, monospace; white-space: nowrap; } .new { color: var(--brand); font-weight: 600; }
              footer { margin-top: 18px; opacity: .6; font-size: 12px; }
            </style></head><body>
            <h1>{{E(title)}}</h1>
            <div class="sub">{{alive}} live devices · {{hosts.Count}} addresses listed · {{DateTime.Now:f}}</div>
            <div class="chips">
            """);
        foreach (var g in hosts.Where(h => h.IsAlive).GroupBy(h => h.DeviceTypeName.Length == 0 ? "Unknown" : h.DeviceTypeName).OrderByDescending(g => g.Count()))
            sb.Append($"<span>{E(g.Key)}: {g.Count()}</span>");
        sb.Append("</div><table><thead><tr><th>IP</th><th>Name</th><th>Type</th><th>MAC</th><th>Vendor</th><th>Ping</th><th>Open ports</th><th>Web / shares</th><th>Comment</th></tr></thead><tbody>");
        foreach (var h in hosts)
        {
            sb.Append($"<tr class=\"{(h.IsAlive ? "" : "dead")}\"><td class=\"mono\">{E(h.Ip)}</td><td>{E(h.Name)}{(h.IsNew ? " <span class=\"new\">NEW</span>" : "")}</td>");
            sb.Append($"<td>{E(h.DeviceTypeName)}</td><td class=\"mono\">{E(h.Mac)}</td><td>{E(h.Vendor)}</td><td>{E(h.PingText)}</td>");
            sb.Append($"<td>{E(string.Join(", ", h.OpenPorts.Select(h.PortText)))}</td><td>{E(string.Join(" · ", new[] { h.WebText, h.SharesText }.Where(s => s.Length > 0)))}</td><td>{E(h.Comment)}</td></tr>");
        }
        sb.Append("</tbody></table><footer>Made with D.Orlo's Multi-Net Scanner</footer></body></html>");
        return sb.ToString();
    }
}

/// <summary>A saved scan (.mnscan): reopen it later or compare against it.</summary>
public sealed class ScanFile
{
    public string App { get; set; } = "D.Orlo's Multi-Net Scanner";
    /// <summary>2 adds evidence (every fact with its source, confidence and time) and the classifier's votes. Version 1 files still open.</summary>
    public int Version { get; set; } = 2;
    public DateTime Saved { get; set; } = DateTime.Now;
    /// <summary>Every plan's targets, one per line (what older versions read).</summary>
    public string Targets { get; set; } = "";
    /// <summary>The scan plans used, with their adapters and options. Empty in scans saved before scan plans.</summary>
    public List<ScanPlan> Plans { get; set; } = new();
    public List<HostResult> Hosts { get; set; } = new();

    public void Save(string path)
    {
        // Scan files get shared: never write SNMP communities into them.
        var plans = Plans;
        Plans = plans.Select(p => p.ForSharing()).ToList();
        Version = 2;
        foreach (var h in Hosts) h.Evidence = EvidenceBuilder.Build(h);
        try { File.WriteAllText(path, JsonSerializer.Serialize(this, Exporter.JsonOptions)); }
        finally { Plans = plans; }
    }

    public static ScanFile Load(string path)
    {
        var f = JsonSerializer.Deserialize<ScanFile>(File.ReadAllText(path), Exporter.JsonOptions) ?? throw new InvalidDataException("Not a scan file.");
        // Version 1 has no votes or evidence: work them out again from the facts it does have.
        foreach (var h in f.Hosts.Where(h => h.IsAlive && h.TypeVotes.Count == 0)) Scanner.Identify(h);
        foreach (var h in f.Hosts.Where(h => h.Evidence.Count == 0)) h.Evidence = EvidenceBuilder.Build(h);
        return f;
    }
}
