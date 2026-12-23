using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MultiNetScanner.Core;

/// <summary>Where one tagged part of the report landed: its page (0 = first), its id and its box in points from the top-left.</summary>
public sealed record PdfPart(int Page, string Id, double X, double Y, double Width, double Height)
{
    public double Area => Width * Height;
    public bool Contains(double x, double y) => x >= X && x <= X + Width && y >= Y && y <= Y + Height;
}

/// <summary>
/// Reads back the invisible links a tagged render (<see cref="ScanReport.Render"/> with tagged: true) puts around each
/// part, so the designer knows what sits where on each page. Only reads PDFs this app made: plain link annotations
/// in plain objects, which is how QuestPDF writes them.
/// </summary>
public static partial class PdfLinks
{
    public sealed record Page(double Width, double Height);

    public static (List<Page> Pages, List<PdfPart> Parts) Read(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var objects = new Dictionary<int, string>();
        foreach (Match m in ObjectStart().Matches(text))
        {
            int start = m.Index + m.Length;
            int end = text.IndexOf("endobj", start, StringComparison.Ordinal);
            if (end < 0) continue;
            int stream = text.IndexOf("stream", start, end - start, StringComparison.Ordinal);
            objects[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)] = text[start..(stream >= 0 ? stream : end)];
        }

        // Pages in reading order: walk the page tree from its root (the Pages object without a parent).
        var order = new List<int>();
        var root = objects.FirstOrDefault(o => PagesType().IsMatch(o.Value) && !o.Value.Contains("/Parent", StringComparison.Ordinal));
        void Walk(int id, int depth)
        {
            if (depth > 32 || !objects.TryGetValue(id, out var body)) return;
            if (PagesType().IsMatch(body)) { foreach (var kid in Refs(body, "Kids")) Walk(kid, depth + 1); }
            else if (PageType().IsMatch(body)) order.Add(id);
        }
        if (root.Value != null) Walk(root.Key, 0);
        else order.AddRange(objects.Where(o => PageType().IsMatch(o.Value)).Select(o => o.Key).OrderBy(x => x));

        var pages = new List<Page>();
        var parts = new List<PdfPart>();
        for (int p = 0; p < order.Count; p++)
        {
            var body = objects[order[p]];
            var box = Numbers(body, "MediaBox") is { Length: 4 } mb ? mb : [0, 0, 612, 792];
            double height = box[3] - box[1];
            pages.Add(new Page(box[2] - box[0], height));
            foreach (var a in Refs(body, "Annots"))
            {
                if (!objects.TryGetValue(a, out var annot)) continue;
                var uri = Uri().Match(annot);
                if (!uri.Success || !uri.Groups[1].Value.StartsWith(ScanReport.TagPrefix, StringComparison.Ordinal)) continue;
                if (Numbers(annot, "Rect") is not { Length: 4 } r) continue;
                double x0 = Math.Min(r[0], r[2]), x1 = Math.Max(r[0], r[2]), y0 = Math.Min(r[1], r[3]), y1 = Math.Max(r[1], r[3]);
                parts.Add(new PdfPart(p, uri.Groups[1].Value[ScanReport.TagPrefix.Length..], x0 - box[0], height - (y1 - box[1]), x1 - x0, y1 - y0));
            }
        }
        return (pages, parts);
    }

    private static IEnumerable<int> Refs(string body, string key)
    {
        var m = Regex.Match(body, $@"/{key}\s*\[([^\]]*)\]");
        if (!m.Success) yield break;
        foreach (Match r in Reference().Matches(m.Groups[1].Value)) yield return int.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    private static double[]? Numbers(string body, string key)
    {
        var m = Regex.Match(body, $@"/{key}\s*\[([^\]]*)\]");
        if (!m.Success) return null;
        return m.Groups[1].Value.Split((char[])[' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(x => double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN).ToArray();
    }

    [GeneratedRegex(@"(?:^|\n)(\d+) 0 obj\s*")] private static partial Regex ObjectStart();
    [GeneratedRegex(@"/Type\s*/Pages\b")] private static partial Regex PagesType();
    [GeneratedRegex(@"/Type\s*/Page\b(?!s)")] private static partial Regex PageType();
    [GeneratedRegex(@"(\d+)\s+0\s+R")] private static partial Regex Reference();
    [GeneratedRegex(@"/URI\s*\(([^)]*)\)")] private static partial Regex Uri();
}
