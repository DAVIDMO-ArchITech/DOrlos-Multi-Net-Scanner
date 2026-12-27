using System.IO.Compression;
using System.Security;
using System.Text;

namespace MultiNetScanner.Core;

/// <summary>
/// Writes a native Excel workbook (.xlsx, Office Open XML) with no external library:
/// a Devices sheet (bold frozen header, filters, sized columns, real numbers), a Summary sheet and an Open ports sheet.
/// The devices can be split over several sheets instead: one per subnet, or one per scan plan.
/// </summary>
public static class XlsxExport
{
    private abstract record Cell;
    private sealed record Text(string Value, int Style = 0) : Cell;
    private sealed record Num(double Value, int Style = 0) : Cell;

    // Styles (cellXfs index): 0 normal, 1 bold header, 2 title, 3 bold, 4 date/time, 5 highlighted "NEW"
    private const int Header = 1, TitleStyle = 2, Bold = 3, Date = 4, Highlight = 5;

    private static readonly string[] NumericColumns = ["Ping ms", "TTL", "Packet loss %"];

    /// <param name="sheetBy">Null for one Devices sheet; otherwise the sheet each device goes on (its subnet, its scan plan).</param>
    public static void Write(string path, IReadOnlyList<HostResult> hosts, IReadOnlyList<(string Header, Func<HostResult, string?> Value)> columns, string title,
        Func<HostResult, string>? sheetBy = null)
    {
        var groups = sheetBy == null ? [("Devices", hosts)]
            : hosts.GroupBy(h => sheetBy(h) is { Length: > 0 } k ? k : "Other").OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                   .Select(g => (g.Key, (IReadOnlyList<HostResult>)g.ToList())).ToList();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Summary", "Open ports" };
        var sheets = new List<(string Name, string Xml)>();
        var filters = new List<(int Sheet, string Name, int Rows)>();
        foreach (var (key, rows) in groups)
        {
            var name = SheetName(key, used);
            filters.Add((sheets.Count, name, Math.Max(rows.Count + 1, 1)));
            sheets.Add((name, DevicesSheet(rows, columns)));
        }
        sheets.Add(("Summary", SummarySheet(hosts, title)));
        sheets.Add(("Open ports", PortsSheet(hosts)));

        using var fs = File.Create(path);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);
        Add(zip, "[Content_Types].xml", ContentTypes(sheets.Count));
        Add(zip, "_rels/.rels",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties" Target="docProps/core.xml"/></Relationships>""");
        Add(zip, "docProps/core.xml",
            $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><cp:coreProperties xmlns:cp="http://schemas.openxmlformats.org/package/2006/metadata/core-properties" xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:dcterms="http://purl.org/dc/terms/" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><dc:title>{Esc(title)}</dc:title><dc:creator>D.Orlo's Multi-Net Scanner</dc:creator><dcterms:created xsi:type="dcterms:W3CDTF">{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture)}</dcterms:created></cp:coreProperties>""");
        var wb = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>""");
        var rels = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">""");
        for (int i = 0; i < sheets.Count; i++)
        {
            wb.Append($"""<sheet name="{Esc(sheets[i].Name)}" sheetId="{i + 1}" r:id="rId{i + 1}"/>""");
            rels.Append($"""<Relationship Id="rId{i + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet{i + 1}.xml"/>""");
            Add(zip, $"xl/worksheets/sheet{i + 1}.xml", sheets[i].Xml);
        }
        wb.Append("</sheets>");
        // Each devices sheet's filter range has to be named for Excel to show the filter buttons.
        wb.Append("<definedNames>");
        foreach (var (i, name, lastRow) in filters)
            wb.Append($"""<definedName name="_xlnm._FilterDatabase" localSheetId="{i}" hidden="1">'{Esc(name.Replace("'", "''"))}'!$A$1:${ColName(columns.Count - 1)}${lastRow}</definedName>""");
        wb.Append("</definedNames>");
        wb.Append("</workbook>");
        rels.Append($"""<Relationship Id="rId{sheets.Count + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>""");
        Add(zip, "xl/workbook.xml", wb.ToString());
        Add(zip, "xl/_rels/workbook.xml.rels", rels.ToString());
        Add(zip, "xl/styles.xml", Styles);
    }

    // ── Sheets ────────────────────────────────────────────────────────────────

    /// <summary>A sheet name Excel accepts: at most 31 characters, none of : \ / ? * [ ], and not used twice.</summary>
    private static string SheetName(string key, HashSet<string> used)
    {
        var clean = new string(key.Select(c => ":\\/?*[]".Contains(c) ? '-' : c).ToArray()).Trim('\'', ' ');
        if (clean.Length == 0) clean = "Devices";
        if (clean.Length > 31) clean = clean[..31];
        var name = clean;
        for (int n = 2; !used.Add(name); n++) name = clean[..Math.Min(clean.Length, 31 - $" ({n})".Length)] + $" ({n})";
        return name;
    }

    private static string DevicesSheet(IReadOnlyList<HostResult> hosts, IReadOnlyList<(string Header, Func<HostResult, string?> Value)> columns)
    {
        var rows = new List<List<Cell>> { columns.Select(c => (Cell)new Text(c.Header, Header)).ToList() };
        foreach (var h in hosts)
        {
            var row = new List<Cell>();
            foreach (var (header, value) in columns)
            {
                var v = value(h) ?? "";
                if (NumericColumns.Contains(header) && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d))
                    row.Add(new Num(d));
                else if (header == "Scanned") row.Add(new Num(h.ScannedAt.ToOADate(), Date));
                else row.Add(new Text(v, header == "New device" && v.Length > 0 ? Highlight : 0));
            }
            rows.Add(row);
        }
        var widths = columns.Select((c, i) => Math.Clamp(rows.Max(r => r[i] is Text t ? t.Value.Length : 10) + 2, 8, 60)).ToList();
        var refRange = $"A1:{ColName(columns.Count - 1)}{rows.Count}";
        return Sheet(rows, widths, freezeTopRow: true, autoFilter: refRange);
    }

    private static string SummarySheet(IReadOnlyList<HostResult> hosts, string title)
    {
        var live = hosts.Where(h => h.IsAlive).ToList();
        var rows = new List<List<Cell>>
        {
            new() { new Text(title, TitleStyle) },
            new() { new Text("Created by D.Orlo's Multi-Net Scanner") },
            new() { new Text("Exported"), new Num(DateTime.Now.ToOADate(), Date) },
            new() { new Text("Live devices"), new Num(live.Count) },
            new() { new Text("New devices"), new Num(live.Count(h => h.IsNew)) },
            new() { new Text("Devices with open ports"), new Num(live.Count(h => h.OpenPorts.Count > 0)) },
            new() { new Text("Devices with web pages"), new Num(live.Count(h => h.Web.Count > 0)) },
            new() { new Text("Devices with shared folders"), new Num(live.Count(h => h.Shares.Count > 0)) },
            new(),
            new() { new Text("Device type", Header), new Text("Devices", Header) },
        };
        foreach (var g in live.GroupBy(h => h.DeviceType == DeviceType.Unknown ? "Unidentified" : h.DeviceTypeName).OrderByDescending(g => g.Count()).ThenBy(g => g.Key))
            rows.Add([new Text(g.Key), new Num(g.Count())]);
        rows.Add([]);
        rows.Add([new Text("Maker", Header), new Text("Devices", Header)]);
        foreach (var g in live.GroupBy(h => h.VendorShort ?? h.Vendor ?? "Unknown").OrderByDescending(g => g.Count()).ThenBy(g => g.Key))
            rows.Add([new Text(g.Key), new Num(g.Count())]);
        rows.Add([]);
        rows.Add([new Text("Subnet", Header), new Text("Devices", Header)]);
        foreach (var g in live.GroupBy(h => h.Subnet).OrderBy(g => g.Key))
            rows.Add([new Text(g.Key), new Num(g.Count())]);
        return Sheet(rows, [40, 14], freezeTopRow: false, autoFilter: null);
    }

    private static string PortsSheet(IReadOnlyList<HostResult> hosts)
    {
        var rows = new List<List<Cell>> { new() { new Text("IP", Header), new Text("Name", Header), new Text("Device type", Header), new Text("Port", Header), new Text("Service", Header) } };
        foreach (var h in hosts.Where(h => h.IsAlive))
            foreach (var p in h.OpenPorts)
                rows.Add([new Text(h.Ip), new Text(h.Name), new Text(h.DeviceTypeName), new Num(p), new Text(h.PortName(p) ?? "")]);
        return Sheet(rows, [16, 30, 26, 8, 22], freezeTopRow: true, autoFilter: $"A1:E{rows.Count}");
    }

    // ── XML helpers ───────────────────────────────────────────────────────────

    private static string Sheet(List<List<Cell>> rows, IReadOnlyList<int> widths, bool freezeTopRow, string? autoFilter)
    {
        var sb = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">""");
        sb.Append("<sheetViews><sheetView workbookViewId=\"0\">");
        if (freezeTopRow) sb.Append("""<pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/>""");
        sb.Append("</sheetView></sheetViews><cols>");
        for (int i = 0; i < widths.Count; i++) sb.Append($"""<col min="{i + 1}" max="{i + 1}" width="{widths[i]}" customWidth="1"/>""");
        sb.Append("</cols><sheetData>");
        for (int r = 0; r < rows.Count; r++)
        {
            sb.Append($"<row r=\"{r + 1}\">");
            for (int c = 0; c < rows[r].Count; c++)
            {
                var at = $"{ColName(c)}{r + 1}";
                switch (rows[r][c])
                {
                    case Num n:
                        sb.Append($"<c r=\"{at}\"{StyleAttr(n.Style)}><v>{n.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}</v></c>");
                        break;
                    case Text t when t.Value.Length > 0:
                        sb.Append($"<c r=\"{at}\" t=\"inlineStr\"{StyleAttr(t.Style)}><is><t xml:space=\"preserve\">{Esc(Limit(t.Value))}</t></is></c>");
                        break;
                }
            }
            sb.Append("</row>");
        }
        sb.Append("</sheetData>");
        if (autoFilter != null) sb.Append($"<autoFilter ref=\"{autoFilter}\"/>");
        sb.Append("</worksheet>");
        return sb.ToString();
    }

    private static string StyleAttr(int s) => s == 0 ? "" : $" s=\"{s}\"";

    private const string Styles = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
        <numFmts count="1"><numFmt numFmtId="164" formatCode="yyyy-mm-dd hh:mm:ss"/></numFmts>
        <fonts count="4">
          <font><sz val="11"/><name val="Calibri"/></font>
          <font><b/><sz val="11"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font>
          <font><b/><sz val="16"/><color rgb="FF0E7490"/><name val="Calibri"/></font>
          <font><b/><sz val="11"/><name val="Calibri"/></font>
        </fonts>
        <fills count="4">
          <fill><patternFill patternType="none"/></fill>
          <fill><patternFill patternType="gray125"/></fill>
          <fill><patternFill patternType="solid"><fgColor rgb="FF0E7490"/><bgColor indexed="64"/></patternFill></fill>
          <fill><patternFill patternType="solid"><fgColor rgb="FFFDE68A"/><bgColor indexed="64"/></patternFill></fill>
        </fills>
        <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
        <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
        <cellXfs count="6">
          <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
          <xf numFmtId="0" fontId="1" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1"/>
          <xf numFmtId="0" fontId="2" fillId="0" borderId="0" xfId="0" applyFont="1"/>
          <xf numFmtId="0" fontId="3" fillId="0" borderId="0" xfId="0" applyFont="1"/>
          <xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
          <xf numFmtId="0" fontId="3" fillId="3" borderId="0" xfId="0" applyFont="1" applyFill="1"/>
        </cellXfs>
        <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
        </styleSheet>
        """;

    private static string ContentTypes(int sheets)
    {
        var sb = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/><Override PartName="/docProps/core.xml" ContentType="application/vnd.openxmlformats-package.core-properties+xml"/>""");
        for (int i = 1; i <= sheets; i++)
            sb.Append($"""<Override PartName="/xl/worksheets/sheet{i}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>""");
        return sb.Append("</Types>").ToString();
    }

    private static void Add(ZipArchive zip, string name, string content)
    {
        using var s = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
        var bytes = new UTF8Encoding(false).GetBytes(content.TrimStart());
        s.Write(bytes);
    }

    public static string ColName(int index)
    {
        var name = "";
        for (index++; index > 0; index = (index - 1) / 26) name = (char)('A' + (index - 1) % 26) + name;
        return name;
    }

    // Excel's limit is 32,767 characters per cell; control characters other than tab/newline aren't allowed in XML.
    private static string Limit(string s)
    {
        var clean = new string(s.Where(c => c is '\t' or '\n' or '\r' || c >= 0x20 && c != 0xFFFE && c != 0xFFFF).ToArray());
        return clean.Length > 32000 ? clean[..32000] + "…" : clean;
    }

    private static string Esc(string s) => SecurityElement.Escape(s) ?? "";
}
