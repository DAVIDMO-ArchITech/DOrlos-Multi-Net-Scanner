using System.Net;
using System.Text;
using DOrlos.Network;

namespace MultiNetScanner.Core;

/// <summary>
/// The HTML export: one self-contained page (no internet, no files beside it) that opens in any browser. Headline
/// numbers, device categories to filter by, a search box, the columns the user picked (sortable), a row's every detail
/// on click, and the "Worth a look" findings from the PDF report. Dark or light follows the system; it prints in light.
/// Without scripts (an email preview) it is still a readable table.
/// </summary>
internal static class HtmlReport
{
    /// <summary>Kinder names for the export columns on the page (CSV and Excel keep the plain ones).</summary>
    private static readonly Dictionary<string, string> Labels = new()
    {
        ["IP"] = "IP address", ["MAC"] = "MAC address", ["Vendor"] = "Maker", ["OS guess"] = "OS", ["Ping ms"] = "Ping",
        ["New device"] = "New", ["App Intelligence Detection"] = "App.I.D.", ["Network card maker"] = "Network card maker", ["Packet loss %"] = "Packet loss",
    };

    private static string Label(string header) => Labels.TryGetValue(header, out var l) ? l : header;
    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    public static string Build(IReadOnlyList<HostResult> hosts, string title, (string Header, Func<HostResult, string?> Value)[] cols)
    {
        var live = hosts.Where(h => h.IsAlive).ToList();
        var m = new ScanReport.Model(live);
        var networks = hosts.Select(h => h.Subnet).Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
        var sb = new StringBuilder();
        sb.Append($$"""
            <!DOCTYPE html>
            <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <meta name="generator" content="D.Orlo's Multi-Net Scanner">
            <title>{{E(title)}} · network report</title>
            <style>{{Css}}</style></head><body>
            <header>
              <div class="brand"><span class="logo"></span>D.Orlo's Multi-Net Scanner<span class="dim"> · network report</span></div>
              <h1>{{E(title)}}</h1>
              <div class="sub">{{E(string.Join(" · ", networks))}}{{(networks.Count > 0 ? " · " : "")}}{{DateTime.Now:dddd, d MMMM yyyy, HH:mm}}</div>
              <div class="cards">
            """);
        foreach (var (v, l, cls) in new[] { (live.Count, "live devices", ""), (m.Identified, "identified", ""), (m.WithModel, "exact model", ""), (m.NewCount, "new on this network", "c-new"), (m.Flagged, "worth a look", "c-warn") })
            sb.Append($"<div class=\"card {cls}\"><b>{v}</b><span>{l}</span></div>");
        sb.Append("</div></header><main>");

        // Device categories, largest first: click to show only those (more than one at a time).
        sb.Append("<div class=\"tools\"><div class=\"chips\" id=\"chips\"><button class=\"chip all on\" data-type=\"\">Every category</button>");
        foreach (var g in live.GroupBy(TypeOf).OrderByDescending(g => g.Count()).ThenBy(g => g.Key))
            sb.Append($"<button class=\"chip\" data-type=\"{E(g.Key)}\"><i style=\"--h:{Hue(g.Key)}\"></i>{E(g.Key)}<em>{g.Count()}</em></button>");
        sb.Append("</div><div class=\"find\"><input id=\"q\" type=\"search\" placeholder=\"Search devices: part of a word is enough\" aria-label=\"Search devices\">")
          .Append($"<span id=\"count\">{hosts.Count}</span><span class=\"dim\"> shown</span></div></div>");

        // The table: the columns picked, in the export's order.
        sb.Append("<div class=\"wrap\"><table id=\"t\"><thead><tr>");
        for (int i = 0; i < cols.Length; i++) sb.Append($"<th data-i=\"{i}\" title=\"{E(cols[i].Header)}: click to sort\">{E(Label(cols[i].Header))}</th>");
        sb.Append("</tr></thead><tbody>");
        foreach (var h in hosts)
        {
            var type = TypeOf(h);
            var text = string.Join(" ", Exporter.Columns.Select(c => c.Value(h)).Where(v => !string.IsNullOrEmpty(v))).ToLowerInvariant();
            sb.Append($"<tr class=\"dev{(h.IsAlive ? "" : " dead")}\" id=\"h-{E(h.Ip.Replace('.', '-'))}\" data-type=\"{E(type)}\" data-text=\"{E(text)}\">");
            foreach (var (header, value) in cols) sb.Append(Cell(h, header, value(h), type));
            sb.Append($"</tr><tr class=\"more\" hidden><td colspan=\"{cols.Length}\">{Details(h)}</td></tr>");
        }
        sb.Append("</tbody></table></div>");

        // Worth a look: the PDF report's findings, each device a link to its row.
        if (m.Findings.Count > 0)
        {
            sb.Append("<section class=\"findings\"><h2>Worth a look</h2><p class=\"dim\">Things the scan noticed on the way. This isn't a security audit: it only reports what devices showed while being identified.</p>");
            foreach (var f in m.Findings)
            {
                sb.Append($"<div class=\"f{(f.Check ? " check" : "")}\"><h3>{E(f.Title)}<em>{f.Hosts.Count}</em></h3><p>{E(f.Why)}</p><div>");
                foreach (var h in f.Hosts) sb.Append($"<a href=\"#h-{E(h.Ip.Replace('.', '-'))}\">{E(h.Ip)}<span>{E(h.Name.Length > 0 ? h.Name : TypeOf(h))}</span></a>");
                sb.Append("</div></div>");
            }
            sb.Append("</section>");
        }
        sb.Append($$"""
            </main><footer>Made with <a href="https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner">D.Orlo's Multi-Net Scanner</a>, free and open source. Click a row for every detail; click a heading to sort.</footer>
            <script>{{Script}}</script></body></html>
            """);
        return sb.ToString();
    }

    private static string TypeOf(HostResult h) => h.DeviceTypeName.Length > 0 ? h.DeviceTypeName : "Unidentified";

    /// <summary>A steady colour per kind of device, so the same kind always gets the same dot.</summary>
    private static int Hue(string key)
    {
        uint x = 2166136261;
        foreach (var c in key) x = (x ^ c) * 16777619;
        return (int)(x % 360);
    }

    private static string Cell(HostResult h, string header, string? value, string type)
    {
        var v = value ?? "";
        switch (header)
        {
            case "IP": return $"<td class=\"mono ip\" data-v=\"{h.IpValue}\">{E(v)}</td>";
            case "MAC": return $"<td class=\"mono\">{E(v)}</td>";
            case "Status": return $"<td><span class=\"st {(h.IsAlive ? "up" : "down")}\">{E(v)}</span></td>";
            case "Device type": return $"<td class=\"nw\"><i class=\"dot\" style=\"--h:{Hue(type)}\"></i>{E(v.Length > 0 ? v : "Unidentified")}</td>";
            case "Ping ms": return $"<td class=\"num\" data-v=\"{h.PingMs?.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) ?? ""}\">{(v.Length > 0 ? E(v) + "<small> ms</small>" : "")}</td>";
            case "Open ports" or "Filtered ports":
                return $"<td data-v=\"{v.Split(',', StringSplitOptions.RemoveEmptyEntries).Length}\">{Pills(v, "port")}</td>";
            case "Services": return $"<td>{Pills(v, "svc")}</td>";
            case "New device": return $"<td>{(h.IsNew ? "<span class=\"new\">NEW</span>" : "")}</td>";
            case "Name":
                var sb = new StringBuilder("<td class=\"name\">");
                sb.Append(E(v));
                if (h.IsNew) sb.Append(" <span class=\"new\">NEW</span>");
                return sb.Append("</td>").ToString();
            case "App Intelligence Detection":
                var tags = new StringBuilder("<td><div class=\"badges\">");
                foreach (var b in h.Badges)
                {
                    var label = b.Text.EndsWith(" OK", StringComparison.Ordinal) ? $"{E(b.Text[..^3])}<b> OK</b>" : E(b.Text);
                    tags.Append($"<span class=\"badge{(b.Warn ? " warn" : "")}\" title=\"{E(b.Tip)}\">{label}</span>");
                }
                return tags.Append("</div></td>").ToString();
            case "Model" or "Why" or "Web" or "Shares" or "Comment" or "Supplies" or "SNMP description" or "Switchport" or "UPnP model":
                return $"<td class=\"long\">{E(v)}</td>";
            default: return $"<td>{E(v)}</td>";
        }
    }

    private static string Pills(string list, string cls)
    {
        if (list.Length == 0) return "";
        var sb = new StringBuilder($"<div class=\"pills {cls}\">");
        foreach (var p in list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) sb.Append($"<span>{E(p)}</span>");
        return sb.Append("</div>").ToString();
    }

    /// <summary>Everything known about one device, for the row that opens under it.</summary>
    private static string Details(HostResult h)
    {
        var sb = new StringBuilder("<dl>");
        foreach (var (header, value) in Exporter.Columns)
        {
            if (header is "Status" or "Scanned") continue;
            var v = value(h);
            if (string.IsNullOrWhiteSpace(v)) continue;
            sb.Append($"<div><dt>{E(header == "App Intelligence Detection" ? header : Label(header))}</dt><dd>{E(v)}</dd></div>");
        }
        if (h.OpenPorts.Count > 0)
            sb.Append($"<div class=\"wide\"><dt>Ports, named for this device</dt><dd>{E(string.Join(" · ", h.OpenPorts.Select(h.PortText)))}</dd></div>");
        return sb.Append("</dl>").ToString();
    }

    private const string Css = """
        :root { color-scheme: dark; --bg:#0b1120; --panel:#111a2e; --panel2:#16213a; --line:#22304d; --ink:#e6ebf5; --ink2:#9aa7bf; --ink3:#6b7896;
                --brand:#0ea5e9; --cyan:#22d3ee; --new:#f59e0b; --warn:#ef4444; --ok:#22c55e; }
        @media (prefers-color-scheme: light) { :root { color-scheme: light; --bg:#f6f8fc; --panel:#ffffff; --panel2:#f0f4fa; --line:#dde4ef; --ink:#0f172a; --ink2:#475569; --ink3:#94a3b8; --cyan:#0284c7; } }
        * { box-sizing: border-box; }
        body { margin:0; background:var(--bg); color:var(--ink); font:14px/1.45 "Segoe UI Variable Text","Segoe UI",system-ui,-apple-system,sans-serif; }
        header { padding:28px 36px 22px; background:linear-gradient(135deg, color-mix(in srgb,var(--brand) 22%,var(--bg)), var(--bg) 60%); border-bottom:1px solid var(--line); }
        .brand { font-size:13px; font-weight:600; letter-spacing:.02em; color:var(--cyan); display:flex; align-items:center; gap:8px; }
        .logo { width:18px; height:18px; border-radius:5px; background:radial-gradient(circle at 30% 70%, #fde047 0 2px, transparent 3px), conic-gradient(from 200deg at 30% 70%, var(--brand), var(--cyan)); }
        .dim { color:var(--ink3); font-weight:400; }
        h1 { font-size:30px; margin:10px 0 2px; letter-spacing:-.01em; }
        .sub { color:var(--ink2); font-family:Consolas,"Cascadia Mono",monospace; font-size:13px; }
        .cards { display:flex; flex-wrap:wrap; gap:12px; margin-top:20px; }
        .card { background:var(--panel); border:1px solid var(--line); border-radius:12px; padding:12px 18px; min-width:150px; }
        .card b { display:block; font-size:28px; line-height:1.1; color:var(--cyan); }
        .card span { color:var(--ink2); font-size:12.5px; }
        .card.c-new b { color:var(--new); } .card.c-warn b { color:var(--warn); }
        main { padding:20px 36px 10px; }
        .tools { display:flex; flex-wrap:wrap; gap:14px; align-items:flex-start; justify-content:space-between; margin-bottom:14px; }
        .chips { display:flex; flex-wrap:wrap; gap:6px; flex:1 1 600px; }
        .chip { font:inherit; font-size:12.5px; color:var(--ink); background:var(--panel); border:1px solid var(--line); border-radius:99px; padding:4px 11px; cursor:pointer; display:inline-flex; align-items:center; gap:6px; }
        .chip:hover { border-color:var(--brand); } .chip.on { background:color-mix(in srgb,var(--brand) 22%,var(--panel)); border-color:var(--brand); }
        .chip i, .dot { width:8px; height:8px; border-radius:50%; background:hsl(var(--h) 75% 58%); display:inline-block; flex:none; }
        .dot { margin-right:8px; }
        .chip em { font-style:normal; color:var(--cyan); font-weight:600; }
        .find { display:flex; align-items:center; gap:8px; }
        .find input { font:inherit; width:300px; padding:7px 12px; border-radius:8px; border:1px solid var(--line); background:var(--panel); color:var(--ink); outline:none; }
        .find input:focus { border-color:var(--brand); }
        #count { color:var(--cyan); font-weight:600; }
        .wrap { overflow:auto; border:1px solid var(--line); border-radius:12px; background:var(--panel); max-height:calc(100vh - 120px); }
        table { border-collapse:separate; border-spacing:0; width:100%; }
        th { position:sticky; top:0; z-index:2; background:var(--panel2); text-align:left; font-weight:600; font-size:12.5px; color:var(--ink2); padding:10px 12px; border-bottom:1px solid var(--line); white-space:nowrap; cursor:pointer; user-select:none; }
        th:hover { color:var(--ink); } th.asc::after { content:" ▲"; color:var(--cyan); } th.desc::after { content:" ▼"; color:var(--cyan); }
        td { padding:9px 12px; border-bottom:1px solid var(--line); vertical-align:top; white-space:nowrap; }
        td.long { white-space:normal; min-width:200px; max-width:340px; }
        tr.dev { cursor:pointer; } tr.dev:hover td { background:color-mix(in srgb,var(--brand) 8%,transparent); }
        tr.dev.open td { background:color-mix(in srgb,var(--brand) 12%,transparent); border-bottom-color:transparent; }
        tr.dead td { opacity:.5; }
        .mono { font-family:Consolas,"Cascadia Mono",monospace; font-size:13px; white-space:nowrap; }
        .ip { color:var(--cyan); font-weight:600; }
        .nw { white-space:nowrap; } .num { white-space:nowrap; text-align:right; } small { color:var(--ink3); }
        .name { min-width:200px; }
        .st { font-size:11.5px; padding:1px 8px; border-radius:99px; } .st.up { color:var(--ok); background:color-mix(in srgb,var(--ok) 14%,transparent); } .st.down { color:var(--ink3); }
        .new { font-size:10.5px; font-weight:700; color:#111; background:var(--new); border-radius:4px; padding:0 5px; vertical-align:1px; }
        .badges { display:flex; flex-wrap:wrap; gap:4px; min-width:120px; max-width:260px; }
        td:has(.badges) { white-space:normal; }
        .badge { font-size:10px; font-weight:700; letter-spacing:.03em; color:var(--cyan); border:1px solid var(--cyan); border-radius:4px; padding:0 5px; white-space:nowrap; }
        .badge b { color:var(--ink); } .badge.warn { color:#fff; background:var(--warn); border-color:var(--warn); }
        .pills { display:flex; flex-wrap:wrap; gap:4px; min-width:150px; max-width:260px; }
        td:has(.pills) { white-space:normal; }
        .pills span { font-size:12px; border-radius:5px; padding:0 6px; background:var(--panel2); border:1px solid var(--line); white-space:nowrap; }
        .pills.port span { font-family:Consolas,"Cascadia Mono",monospace; color:var(--cyan); }
        tr.more td { background:var(--panel2); padding:14px 18px 16px; white-space:normal; }
        tr.more dl { position:sticky; left:18px; width:min(1400px, calc(100vw - 120px)); }
        dl { margin:0; display:grid; grid-template-columns:repeat(auto-fill,minmax(240px,1fr)); gap:10px 22px; }
        dl div.wide { grid-column:1/-1; } dt { font-size:11.5px; color:var(--ink3); } dd { margin:0; word-break:break-word; }
        .findings { margin-top:26px; } h2 { font-size:19px; margin:0 0 2px; } .findings > p { margin:0 0 12px; }
        .f { background:var(--panel); border:1px solid var(--line); border-left:3px solid var(--new); border-radius:10px; padding:12px 16px; margin-bottom:10px; }
        .f.check { border-left-color:var(--warn); } .f h3 { margin:0; font-size:14.5px; } .f h3 em { font-style:normal; color:var(--cyan); margin-left:8px; }
        .f p { margin:2px 0 8px; color:var(--ink2); } .f div { display:flex; flex-wrap:wrap; gap:6px; }
        .f a { text-decoration:none; font-family:Consolas,"Cascadia Mono",monospace; font-size:12.5px; color:var(--cyan); background:var(--panel2); border:1px solid var(--line); border-radius:6px; padding:2px 8px; }
        .f a span { font-family:"Segoe UI",system-ui,sans-serif; color:var(--ink2); margin-left:6px; } .f a:hover { border-color:var(--brand); }
        footer { padding:14px 36px 30px; color:var(--ink3); font-size:12px; } footer a { color:var(--cyan); }
        @media print {
          :root { color-scheme: light; --bg:#fff; --panel:#fff; --panel2:#f3f6fa; --line:#d7dee8; --ink:#0f172a; --ink2:#475569; --ink3:#64748b; --cyan:#0369a1; }
          header { background:none; } .tools { display:none; } .wrap { max-height:none; overflow:visible; border:none; }
          th { position:static; } tr.dev { break-inside:avoid; } tr.more:not([hidden]) { break-inside:avoid; }
        }
        """;

    private const string Script = """
        (() => {
          const rows = [...document.querySelectorAll('tr.dev')], tbody = document.querySelector('tbody');
          const chips = [...document.querySelectorAll('.chip')], q = document.getElementById('q'), count = document.getElementById('count');
          const types = new Set();
          const squash = s => s.toLowerCase().replace(/[^a-z0-9]/g, '');
          // Like the app's Custom Filters: every word must appear, in any order; punctuation doesn't matter.
          const match = (text, words) => words.every(w => text.includes(w) || (squash(w) && squash(text).includes(squash(w))));
          function apply() {
            const words = q.value.toLowerCase().split(/\s+/).filter(Boolean);
            let n = 0;
            for (const r of rows) {
              const ok = (types.size === 0 || types.has(r.dataset.type)) && match(r.dataset.text, words);
              r.hidden = !ok;
              if (!ok) { r.classList.remove('open'); r.nextElementSibling.hidden = true; } else n++;
            }
            count.textContent = n;
          }
          chips.forEach(c => c.addEventListener('click', () => {
            const t = c.dataset.type;
            if (!t) types.clear(); else if (types.has(t)) types.delete(t); else types.add(t);
            chips.forEach(x => x.classList.toggle('on', x.dataset.type ? types.has(x.dataset.type) : types.size === 0));
            apply();
          }));
          q.addEventListener('input', apply);
          rows.forEach(r => r.addEventListener('click', e => {
            if (e.target.closest('a') || getSelection().toString()) return;
            const more = r.nextElementSibling; more.hidden = !more.hidden; r.classList.toggle('open', !more.hidden);
          }));
          let sortBy = -1, dir = 1;
          document.querySelectorAll('th').forEach(th => th.addEventListener('click', () => {
            const i = +th.dataset.i;
            dir = sortBy === i ? -dir : 1; sortBy = i;
            document.querySelectorAll('th').forEach(x => x.classList.remove('asc', 'desc'));
            th.classList.add(dir > 0 ? 'asc' : 'desc');
            const key = r => { const c = r.children[i]; return c.dataset.v ?? c.textContent.trim().toLowerCase(); };
            rows.sort((a, b) => {
              const x = key(a), y = key(b);
              if (x === '' && y !== '') return 1; if (y === '' && x !== '') return -1;
              const nx = parseFloat(x), ny = parseFloat(y);
              const c = !isNaN(nx) && !isNaN(ny) && /^[\d.]+$/.test(x) && /^[\d.]+$/.test(y) ? nx - ny : x.localeCompare(y, undefined, { numeric: true });
              return c * dir;
            });
            for (const r of rows) { const more = r.nextElementSibling; tbody.append(r, more); }
          }));
          // A device linked from Worth a look: show it, open its details, bring it into view.
          function reveal() {
            const r = location.hash && document.getElementById(location.hash.slice(1));
            if (!r || !r.classList.contains('dev')) return;
            types.clear(); q.value = ''; chips.forEach(x => x.classList.toggle('on', !x.dataset.type)); apply();
            r.nextElementSibling.hidden = false; r.classList.add('open');
            r.scrollIntoView({ block: 'center' });
          }
          addEventListener('hashchange', reveal); reveal();
        })();
        """;
}
