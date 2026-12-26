using System.Net;
using System.Reflection;
using System.Text.Json;

namespace MultiNetScanner.Core;

/// <summary>
/// The HTML export: one self-contained page (no internet, no files beside it) that opens in any browser. Gauges for
/// alive, ping replies, confidence and open ports; device mix, ping response and top results charts that follow the
/// filters; a searchable, sortable device inventory with subnet, type, status and findings filters; every field of a
/// device on click; and a field guide. A scanner CSV or TSV dropped on the page loads in its place.
/// The design lives in report-template.html; this fills in the title, the rows (keyed by the export column names)
/// and the picked columns, in order, for the inventory table.
/// </summary>
internal static class HtmlReport
{
    private const string DataTag = "<script type=\"application/json\" id=\"scan-data\">";
    private const string ColumnsTag = "<script type=\"application/json\" id=\"scan-columns\">";

    // What the gauges and charts are drawn from. These always go in the data, so a report shows them whichever
    // columns were picked; the table shows only the picked ones. None of them is personal (no names, users or MACs).
    private static readonly HashSet<string> ChartFields =
        ["Status", "Confidence", "Device type", "Model", "Ping ms", "Packet loss %", "Open ports", "Services", "Subnet", "Scan", "Scanned"];
    private const string DefaultTitle = "Network scan report";
    private static readonly Lazy<string> Template = new(() =>
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("MultiNetScanner.Core.report-template.html")
            ?? throw new InvalidOperationException("The HTML report template is missing from the build.");
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    });

    public static string Build(IReadOnlyList<HostResult> hosts, string title, (string Header, Func<HostResult, string?> Value)[] cols)
    {
        var picked = cols.Select(c => c.Header).ToHashSet();
        var data = Exporter.Columns.Where(c => picked.Contains(c.Header) || ChartFields.Contains(c.Header)).ToArray();
        var rows = hosts.Select(h => data.ToDictionary(c => c.Header, c => c.Value(h) ?? "")).ToList();
        // The default encoder writes < > & as \u escapes, so nothing in the data can close the script tag.
        string json = JsonSerializer.Serialize(rows);
        string name = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(title) ? DefaultTitle : title.Trim());

        string page = Template.Value;
        page = Replace(page, $"<title>{DefaultTitle} · ", $"<title>{name} · ");
        page = Replace(page, $"<h1>{DefaultTitle}</h1>", $"<h1>{name}</h1>");
        page = Replace(page, DataTag + "[]</script>", DataTag + json + "</script>");
        page = Replace(page, ColumnsTag + "[]</script>", ColumnsTag + JsonSerializer.Serialize(cols.Select(c => c.Header)) + "</script>");
        return page;
    }

    private static string Replace(string page, string find, string with)
    {
        int at = page.IndexOf(find, StringComparison.Ordinal);
        if (at < 0) throw new InvalidOperationException($"The HTML report template has changed: \"{find}\" not found.");
        return string.Concat(page.AsSpan(0, at), with, page.AsSpan(at + find.Length));
    }
}
