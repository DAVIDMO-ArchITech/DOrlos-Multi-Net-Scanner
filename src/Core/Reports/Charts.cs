using System.Globalization;
using System.Net;
using System.Text;

namespace MultiNetScanner.Core;

/// <summary>
/// Small SVG charts for the PDF report. Colors follow a validated categorical order (never cycled; a 7th part folds
/// into "Other"), one hue for magnitude, thin marks, 2 px surface gaps between fills, text in text inks.
/// </summary>
public static class Charts
{
    // Categorical slots in their validated order (light surface), then the fold-in gray.
    public static readonly string[] Series = ["#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17", "#6a4ce2", "#ec4647"];
    public const string Other = "#9c9c9c";
    public const string Ink = "#191919", Ink2 = "#666666", Grid = "#e6e6e6", Track = "#cce3fd", Blue = "#257de0", Surface = "#ffffff";
    public const string Warning = "#fbb315", Critical = "#dc3c3d";

    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static string E(string s) => WebUtility.HtmlEncode(s);

    /// <summary>
    /// A donut for one whole split into at most six parts (the rest folded into "Other"), with the total in the middle.
    /// The legend beside it in the report carries names and counts, so identity never rests on color alone.
    /// </summary>
    public static string Donut(IReadOnlyList<(string Label, int Value, string Color)> parts, string centerValue, string centerLabel, int size = 170)
    {
        double total = parts.Sum(p => p.Value);
        double cx = size / 2.0, cy = size / 2.0, r = size / 2.0 - 4, rIn = r * 0.62;
        var sb = new StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='{size}' height='{size}' viewBox='0 0 {size} {size}'>");
        if (total <= 0) sb.Append($"<circle cx='{F(cx)}' cy='{F(cy)}' r='{F((r + rIn) / 2)}' fill='none' stroke='{Grid}' stroke-width='{F(r - rIn)}'/>");
        double a = -Math.PI / 2;
        foreach (var p in parts)
        {
            if (p.Value <= 0) continue;
            double sweep = p.Value / total * Math.PI * 2;
            if (sweep >= Math.PI * 2 - 1e-6)
            {
                sb.Append($"<circle cx='{F(cx)}' cy='{F(cy)}' r='{F((r + rIn) / 2)}' fill='none' stroke='{p.Color}' stroke-width='{F(r - rIn)}'/>");
                break;
            }
            double a2 = a + sweep;
            int large = sweep > Math.PI ? 1 : 0;
            string P(double ang, double rad) => $"{F(cx + rad * Math.Cos(ang))},{F(cy + rad * Math.Sin(ang))}";
            sb.Append($"<path d='M{P(a, r)} A{F(r)},{F(r)} 0 {large} 1 {P(a2, r)} L{P(a2, rIn)} A{F(rIn)},{F(rIn)} 0 {large} 0 {P(a, rIn)} Z' " +
                      $"fill='{p.Color}' stroke='{Surface}' stroke-width='2' stroke-linejoin='round'/>");
            a = a2;
        }
        sb.Append($"<text x='{F(cx)}' y='{F(cy + 2)}' text-anchor='middle' font-family='Segoe UI, Arial' font-size='{F(size * 0.15)}' font-weight='600' fill='{Ink}'>{E(centerValue)}</text>");
        sb.Append($"<text x='{F(cx)}' y='{F(cy + 20)}' text-anchor='middle' font-family='Segoe UI, Arial' font-size='10' fill='{Ink2}'>{E(centerLabel)}</text>");
        return sb.Append("</svg>").ToString();
    }

    /// <summary>Folds parts past <paramref name="keep"/> into "Other" and assigns slots in order.</summary>
    public static List<(string Label, int Value, string Color)> Fold(IEnumerable<(string Label, int Value)> parts, int keep = 5)
    {
        var sorted = parts.Where(p => p.Value > 0).OrderByDescending(p => p.Value).ToList();
        var list = sorted.Take(sorted.Count > keep + 1 ? keep : keep + 1).Select((p, i) => (p.Label, p.Value, Series[i])).ToList();
        int rest = sorted.Skip(list.Count).Sum(p => p.Value);
        if (rest > 0) list.Add(("Other", rest, Other));
        return list;
    }

    /// <summary>Ranked horizontal bars, one hue, largest first, value at the end of each bar.</summary>
    public static string Bars(IReadOnlyList<(string Label, int Value)> rows, int width = 250, int labelWidth = 110, string color = Blue) =>
        Bars(rows.Select(r => (r.Label, (double)r.Value)).ToList(), width, labelWidth, color, "");

    /// <summary>Bars for any number (milliseconds, counts…): each bar's length is its share of the largest value.</summary>
    public static string Bars(IReadOnlyList<(string Label, double Value)> rows, int width, int labelWidth, string color, string unit)
    {
        const int row = 18, bar = 10;
        int h = Math.Max(row, rows.Count * row) + 4;
        double max = rows.Count == 0 ? 1 : Math.Max(rows.Max(r => r.Value), 1e-9);
        bool whole = rows.All(r => Math.Abs(r.Value - Math.Round(r.Value)) < 1e-9);
        double plot = width - labelWidth - (unit.Length > 0 ? 50 : 34);
        var sb = new StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{h}' viewBox='0 0 {width} {h}'>");
        for (int i = 0; i < rows.Count; i++)
        {
            var (label, value) = rows[i];
            double y = i * row + 2, w = Math.Max(3, value / max * plot);
            string text = (whole ? value.ToString("N0", CultureInfo.InvariantCulture) : value.ToString(value < 10 ? "0.#" : "N0", CultureInfo.InvariantCulture)) + (unit.Length > 0 ? " " + unit : "");
            sb.Append($"<text x='{labelWidth - 6}' y='{F(y + bar)}' text-anchor='end' font-family='Segoe UI, Arial' font-size='9' fill='{Ink}'>{E(Trim(label, Math.Max(12, (labelWidth - 8) / 5)))}</text>");
            // 4 px rounded data end, square at the baseline.
            sb.Append($"<path d='M{labelWidth},{F(y)} h{F(w - 4)} a4,4 0 0 1 4,4 v{bar - 8} a4,4 0 0 1 -4,4 h{F(-(w - 4))} Z' fill='{color}'/>");
            sb.Append($"<text x='{F(labelWidth + w + 4)}' y='{F(y + bar)}' font-family='Segoe UI, Arial' font-size='9' fill='{Ink2}'>{E(text)}</text>");
        }
        return sb.Append("</svg>").ToString();
    }

    /// <summary>The size of every gauge: they are all the same for now, so a row of them lines up.</summary>
    public const int GaugeWidth = 112, GaugeHeight = 74;

    /// <summary>
    /// A half-circle gauge: the arc fills to <paramref name="fraction"/> on a same-hue track, the value in the middle
    /// and the label under it, so the reading never rests on the colour.
    /// </summary>
    public static string Gauge(double fraction, string value, string label, string color = Blue)
    {
        const int w = GaugeWidth, h = GaugeHeight;
        double cx = w / 2.0, cy = 52, r = 40, stroke = 10;
        fraction = Math.Clamp(double.IsFinite(fraction) ? fraction : 0, 0, 1);
        string P(double f) => $"{F(cx - r * Math.Cos(f * Math.PI))},{F(cy - r * Math.Sin(f * Math.PI))}";
        var sb = new StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='{w}' height='{h}' viewBox='0 0 {w} {h}'>");
        sb.Append($"<path d='M{P(0)} A{F(r)},{F(r)} 0 0 1 {P(1)}' fill='none' stroke='{Track}' stroke-width='{F(stroke)}' stroke-linecap='round'/>");
        if (fraction > 0.005)
            sb.Append($"<path d='M{P(0)} A{F(r)},{F(r)} 0 0 1 {P(fraction)}' fill='none' stroke='{color}' stroke-width='{F(stroke)}' stroke-linecap='round'/>");
        sb.Append($"<text x='{F(cx)}' y='{F(cy - 2)}' text-anchor='middle' font-family='Segoe UI, Arial' font-size='15' font-weight='600' fill='{Ink}'>{E(value)}</text>");
        sb.Append($"<text x='{F(cx)}' y='{F(h - 4)}' text-anchor='middle' font-family='Segoe UI, Arial' font-size='8.5' fill='{Ink2}'>{E(Trim(label, 22))}</text>");
        return sb.Append("</svg>").ToString();
    }

    /// <summary>
    /// The Modern report's ring on the navy band: a fine tick circle, then 24 segments, lit for the share given (the
    /// devices identified), with the count and its label in the middle.
    /// </summary>
    public static string Ring(int value, double lit, string label, int size = 200, string on = "#46f0d2", string off = "#1d3a66", string tick = "#2c4a78")
    {
        double c = size / 2.0, rOut = size / 2.0 - 2, rTick = rOut - 8, rSeg = size * 0.33, thick = size * 0.075;
        var sb = new StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='{size}' height='{size}' viewBox='0 0 {size} {size}'>");
        sb.Append($"<circle cx='{F(c)}' cy='{F(c)}' r='{F(rOut)}' fill='none' stroke='{tick}' stroke-width='1'/>");
        for (int i = 0; i < 72; i++)
        {
            double a = i * Math.PI * 2 / 72, len = i % 6 == 0 ? 10 : 6;
            sb.Append($"<line x1='{F(c + (rTick - len) * Math.Cos(a))}' y1='{F(c + (rTick - len) * Math.Sin(a))}' x2='{F(c + rTick * Math.Cos(a))}' y2='{F(c + rTick * Math.Sin(a))}' stroke='{tick}' stroke-width='1.2'/>");
        }
        int segs = 24, litSegs = (int)Math.Round(Math.Clamp(double.IsFinite(lit) ? lit : 0, 0, 1) * segs);
        double step = Math.PI * 2 / segs, gap = step * 0.18;
        string P(double ang, double rad) => $"{F(c + rad * Math.Cos(ang))},{F(c + rad * Math.Sin(ang))}";
        double r1 = rSeg + thick / 2, r0 = rSeg - thick / 2;
        for (int i = 0; i < segs; i++)
        {
            double a0 = -Math.PI / 2 + i * step + gap / 2, a1 = a0 + step - gap;
            sb.Append($"<path d='M{P(a0, r1)} A{F(r1)},{F(r1)} 0 0 1 {P(a1, r1)} L{P(a1, r0)} A{F(r0)},{F(r0)} 0 0 0 {P(a0, r0)} Z' fill='{(i < litSegs ? on : off)}'/>");
        }
        sb.Append($"<text x='{F(c)}' y='{F(c + size * 0.08)}' text-anchor='middle' font-family='Segoe UI, Arial' font-size='{F(size * 0.24)}' font-weight='700' fill='#ffffff'>{value}</text>");
        sb.Append($"<text x='{F(c)}' y='{F(c + size * 0.2)}' text-anchor='middle' font-family='Segoe UI, Arial' font-size='{F(size * 0.055)}' font-weight='700' letter-spacing='0.5' fill='{on}'>{E(label)}</text>");
        return sb.Append("</svg>").ToString();
    }

    /// <summary>A meter: one ratio against its limit, same-ramp track.</summary>
    public static string Meter(double fraction, int width = 220, int height = 8)
    {
        double w = Math.Clamp(fraction, 0, 1) * width;
        var sb = new StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{height}' viewBox='0 0 {width} {height}'>");
        sb.Append($"<rect x='0' y='0' width='{width}' height='{height}' rx='4' fill='{Track}'/>");
        if (w > 0) sb.Append($"<rect x='0' y='0' width='{F(Math.Max(w, height))}' height='{height}' rx='4' fill='{Blue}'/>");
        return sb.Append("</svg>").ToString();
    }

    /// <summary>
    /// The address map of one /24: 16 x 16 cells, the last octet printed in each. Used cells carry a short type tag as
    /// text, so the map reads without color; new devices and devices that need a look get their own fills.
    /// </summary>
    public static string AddressMap(uint network, IReadOnlyDictionary<uint, (string Tag, bool New, bool Flag)> used, int cell = 30)
    {
        int size = 16 * cell;
        var sb = new StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='{size}' height='{size}' viewBox='0 0 {size} {size}'>");
        for (int i = 0; i < 256; i++)
        {
            uint ip = network + (uint)i;
            int x = i % 16 * cell, y = i / 16 * cell;
            bool hit = used.TryGetValue(ip, out var u);
            string fill = !hit ? "#f2f4f7" : u.Flag ? Critical : u.New ? Series[1] : Blue;
            string text = hit ? "#ffffff" : "#b4b9c2";
            sb.Append($"<rect x='{x + 1}' y='{y + 1}' width='{cell - 2}' height='{cell - 2}' rx='3' fill='{fill}'/>");
            sb.Append($"<text x='{x + cell / 2}' y='{y + (hit ? 12 : 18)}' text-anchor='middle' font-family='Segoe UI, Arial' font-size='{(hit ? 9 : 8)}' fill='{text}'>{i}</text>");
            if (hit) sb.Append($"<text x='{x + cell / 2}' y='{y + 23}' text-anchor='middle' font-family='Segoe UI, Arial' font-size='7' font-weight='600' fill='#ffffff'>{E(u.Tag)}</text>");
        }
        return sb.Append("</svg>").ToString();
    }

    /// <summary>
    /// How the network hangs together: internet, router(s), switches (when their MAC tables were read), and the kinds
    /// of devices behind each, with counts.
    /// </summary>
    public static string Topology(IReadOnlyList<string> routers, IReadOnlyList<(string Name, IReadOnlyList<(string Kind, int Count)> Groups)> branches, int width = 520)
    {
        const int nodeH = 34, gap = 40, chipH = 16;
        int maxChips = branches.Count == 0 ? 0 : branches.Max(b => b.Groups.Count);
        int height = 20 + nodeH * 3 + gap * 2 + 12 + maxChips * (chipH + 4) + 10;
        var sb = new StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{height}' viewBox='0 0 {width} {height}'>");
        string Node(double cx, double y, string text, string fill, string ink, double w = 130)
        {
            var lines = text.Split('\n');
            var s = $"<rect x='{F(cx - w / 2)}' y='{F(y)}' width='{F(w)}' height='{nodeH}' rx='6' fill='{fill}'/>";
            if (lines.Length == 1) return s + $"<text x='{F(cx)}' y='{F(y + 21)}' text-anchor='middle' font-family='Segoe UI, Arial' font-size='10' font-weight='600' fill='{ink}'>{E(Trim(text, 22))}</text>";
            return s + $"<text x='{F(cx)}' y='{F(y + 15)}' text-anchor='middle' font-family='Segoe UI, Arial' font-size='10' font-weight='600' fill='{ink}'>{E(Trim(lines[0], 22))}</text>" +
                       $"<text x='{F(cx)}' y='{F(y + 28)}' text-anchor='middle' font-family='Segoe UI, Arial' font-size='9' fill='{ink}' opacity='0.8'>{E(Trim(lines[1], 22))}</text>";
        }
        string Line(double x1, double y1, double x2, double y2) => $"<line x1='{F(x1)}' y1='{F(y1)}' x2='{F(x2)}' y2='{F(y2)}' stroke='#b4b9c2' stroke-width='1.5'/>";

        double cx = width / 2.0, y0 = 10, y1 = y0 + nodeH + gap, y2 = y1 + nodeH + gap;
        sb.Append(Node(cx, y0, "Internet", "#eef1f5", Ink, 110));
        var rs = routers.Count == 0 ? new List<string> { "Router" } : routers.Take(3).ToList();
        double rStep = width / (rs.Count + 1.0);
        for (int i = 0; i < rs.Count; i++)
        {
            double rx = rStep * (i + 1);
            sb.Append(Line(cx, y0 + nodeH, rx, y1));
            sb.Append(Node(rx, y1, rs[i], "#1f2a3c", "#ffffff"));
        }
        double bStep = width / (branches.Count + 1.0);
        for (int i = 0; i < branches.Count; i++)
        {
            double bx = bStep * (i + 1), w = Math.Min(150, bStep - 10);
            sb.Append(Line(rStep, y1 + nodeH, bx, y2));
            sb.Append(Node(bx, y2, branches[i].Name, Blue, "#ffffff", w));
            double cy = y2 + nodeH + 12;
            if (branches[i].Groups.Count > 0) sb.Append(Line(bx, y2 + nodeH, bx, cy + (branches[i].Groups.Count - 1) * (chipH + 4) + chipH / 2.0));
            foreach (var (kind, count) in branches[i].Groups)
            {
                sb.Append($"<rect x='{F(bx - w / 2)}' y='{F(cy)}' width='{F(w)}' height='{chipH}' rx='8' fill='#ffffff' stroke='#b4b9c2'/>");
                sb.Append($"<text x='{F(bx - w / 2 + 8)}' y='{F(cy + 11)}' font-family='Segoe UI, Arial' font-size='9' fill='{Ink}'>{E(Trim(kind, 20))}</text>");
                sb.Append($"<text x='{F(bx + w / 2 - 8)}' y='{F(cy + 11)}' text-anchor='end' font-family='Segoe UI, Arial' font-size='9' font-weight='600' fill='{Ink}'>{count}</text>");
                cy += chipH + 4;
            }
        }
        return sb.Append("</svg>").ToString();
    }

    private static string Trim(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";
}
