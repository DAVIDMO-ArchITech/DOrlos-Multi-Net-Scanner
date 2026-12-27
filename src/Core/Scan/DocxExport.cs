using System.IO.Compression;
using System.Security;
using System.Text;

namespace MultiNetScanner.Core;

/// <summary>
/// Writes a Word document (.docx, Office Open XML) with no external library: a title, a one-line summary, counts by
/// device type, and a table of the chosen columns on landscape pages, with the header row repeated on every page.
/// </summary>
public static class DocxExport
{
    public static void Write(string path, IReadOnlyList<HostResult> hosts, IReadOnlyList<(string Header, Func<HostResult, string?> Value)> columns, string title)
    {
        var body = new StringBuilder();
        body.Append(Para(title, size: 36, bold: true, color: "0E7490", after: 60));
        body.Append(Para($"{hosts.Count(h => h.IsAlive)} live devices · {hosts.Count} listed · {DateTime.Now:f} · D.Orlo's Multi-Net Scanner", size: 18, color: "6A717B", after: 200));
        var types = hosts.Where(h => h.IsAlive).GroupBy(h => h.DeviceTypeName.Length == 0 ? "Unknown" : h.DeviceTypeName)
            .OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}");
        body.Append(Para(string.Join("  ·  ", types), size: 18, after: 240));

        body.Append("<w:tbl><w:tblPr><w:tblW w:w=\"5000\" w:type=\"pct\"/><w:tblBorders>")
            .Append("<w:top w:val=\"single\" w:sz=\"4\" w:color=\"BFC5CC\"/><w:bottom w:val=\"single\" w:sz=\"4\" w:color=\"BFC5CC\"/>")
            .Append("<w:insideH w:val=\"single\" w:sz=\"4\" w:color=\"DDE1E5\"/></w:tblBorders>")
            .Append("<w:tblCellMar><w:left w:w=\"70\" w:type=\"dxa\"/><w:right w:w=\"70\" w:type=\"dxa\"/></w:tblCellMar></w:tblPr>");
        // The column grid is required: the landscape text width (14,400 twips) shared out evenly.
        body.Append("<w:tblGrid>");
        for (int i = 0; i < columns.Count; i++) body.Append($"<w:gridCol w:w=\"{14400 / Math.Max(1, columns.Count)}\"/>");
        body.Append("</w:tblGrid>");
        body.Append("<w:tr><w:trPr><w:tblHeader/></w:trPr>");
        foreach (var c in columns) body.Append(Cell(c.Header, header: true));
        body.Append("</w:tr>");
        foreach (var h in hosts)
        {
            body.Append("<w:tr><w:trPr><w:cantSplit/></w:trPr>");
            foreach (var c in columns) body.Append(Cell(c.Value(h) ?? "", header: false, dim: !h.IsAlive));
            body.Append("</w:tr>");
        }
        body.Append("</w:tbl>");
        // Landscape Letter with half-inch margins; Word fits the table to the page width.
        body.Append("<w:sectPr><w:pgSz w:w=\"15840\" w:h=\"12240\" w:orient=\"landscape\"/>")
            .Append("<w:pgMar w:top=\"720\" w:right=\"720\" w:bottom=\"720\" w:left=\"720\" w:header=\"360\" w:footer=\"360\" w:gutter=\"0\"/></w:sectPr>");

        using var fs = File.Create(path);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);
        Add(zip, "[Content_Types].xml",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/><Override PartName="/docProps/core.xml" ContentType="application/vnd.openxmlformats-package.core-properties+xml"/></Types>""");
        Add(zip, "_rels/.rels",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties" Target="docProps/core.xml"/></Relationships>""");
        Add(zip, "docProps/core.xml",
            $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><cp:coreProperties xmlns:cp="http://schemas.openxmlformats.org/package/2006/metadata/core-properties" xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:dcterms="http://purl.org/dc/terms/" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><dc:title>{Esc(title)}</dc:title><dc:creator>D.Orlo's Multi-Net Scanner</dc:creator><dcterms:created xsi:type="dcterms:W3CDTF">{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture)}</dcterms:created></cp:coreProperties>""");
        Add(zip, "word/document.xml",
            $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>{body}</w:body></w:document>""");
    }

    private const string Font = "<w:rFonts w:ascii=\"Segoe UI\" w:hAnsi=\"Segoe UI\" w:cs=\"Segoe UI\"/>";

    private static string Para(string text, int size, bool bold = false, string? color = null, int after = 0) =>
        $"<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"{after}\"/></w:pPr><w:r><w:rPr>{Font}{(bold ? "<w:b/>" : "")}" +
        $"{(color != null ? $"<w:color w:val=\"{color}\"/>" : "")}<w:sz w:val=\"{size}\"/></w:rPr>{Runs(text)}</w:r></w:p>";

    private static string Cell(string text, bool header, bool dim = false) =>
        "<w:tc><w:tcPr>" + (header ? "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"E6F4F7\"/>" : "") + "</w:tcPr>" +
        $"<w:p><w:pPr><w:spacing w:before=\"20\" w:after=\"20\"/></w:pPr><w:r><w:rPr>{Font}{(header ? "<w:b/>" : "")}" +
        $"{(dim ? "<w:color w:val=\"8A9099\"/>" : "")}<w:sz w:val=\"16\"/></w:rPr>{Runs(text)}</w:r></w:p></w:tc>";

    /// <summary>Text with line breaks kept; characters XML can't hold are dropped.</summary>
    private static string Runs(string text)
    {
        var clean = new string(text.Where(c => c == '\n' || c == '\t' || c >= 0x20 && c != 0xFFFE && c != 0xFFFF).ToArray());
        return string.Join("<w:br/>", clean.Replace("\r", "").Split('\n').Select(l => $"<w:t xml:space=\"preserve\">{Esc(l)}</w:t>"));
    }

    private static string Esc(string s) => SecurityElement.Escape(s) ?? "";

    private static void Add(ZipArchive zip, string name, string content)
    {
        using var w = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
        w.Write(content);
    }
}
