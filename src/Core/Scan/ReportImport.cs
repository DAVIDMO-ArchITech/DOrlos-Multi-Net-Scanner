using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MultiNetScanner.Core;

/// <summary>
/// Reads scan reports from other tools (Angry IP Scanner CSV/TXT/XML, Advanced IP Scanner CSV/TXT/console output,
/// and generic CSVs with an IP column) so their findings can be merged with a scan.
/// </summary>
public static partial class ReportImport
{
    public sealed record Result(string Source, List<HostResult> Hosts, int SkippedRows);

    public static Result Load(string path)
    {
        var text = File.ReadAllText(path, Encoding.UTF8);
        if (text.TrimStart().StartsWith('<')) return FromXml(text, Path.GetFileName(path));
        return FromDelimited(text, Path.GetFileName(path));
    }

    // ── Delimited (CSV / TSV / "|" / ";") ─────────────────────────────────────

    public static Result FromDelimited(string text, string fileName)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        int headerAt = lines.FindIndex(l => HeaderRegex().IsMatch(l));
        if (headerAt < 0) throw new InvalidDataException("No header row with an IP column was found.");
        var header = lines[headerAt];
        char sep = new[] { '|', '\t', ';', ',' }.OrderByDescending(c => header.Count(x => x == c)).First();
        var cols = Split(header, sep).Select(c => c.Trim().Trim('"').ToLowerInvariant()).ToList();
        int Col(params string[] names) => cols.FindIndex(c => names.Contains(c));

        int ip = Col("ip", "ip address", "ipaddress", "address"), name = Col("hostname", "name", "host name", "dns name"),
            mac = Col("mac address", "mac", "macaddress"), vendor = Col("mac vendor", "manufacturer", "vendor"),
            ports = Col("ports", "open ports"), filtered = Col("filtered ports"), ttl = Col("ttl"), ping = Col("ping"),
            nbName = Col("netbios name"), nbGroup = Col("netbios group", "workgroup"), nbInfo = Col("netbios info"),
            user = Col("user", "logged-on user"), os = Col("operating system", "os"), web = Col("web detect"),
            status = Col("status"), type = Col("type"), comments = Col("comments", "comment");

        string source = ip >= 0 && cols.Contains("netbios group") || cols.Contains("manufacturer") && cols.Contains("status") ? "Advanced IP Scanner report"
                      : cols.Contains("mac vendor") || cols.Contains("web detect") || cols.Contains("netbios info") ? "Angry IP Scanner report"
                      : $"Report {fileName}";
        var hosts = new Dictionary<uint, HostResult>();
        int skipped = 0;

        foreach (var line in lines.Skip(headerAt + 1))
        {
            if (line.Trim().Length == 0) continue;
            var f = Split(line, sep).Select(x => x.Trim().Trim('"').Trim()).ToList();
            string Get(int i) => i >= 0 && i < f.Count && f[i] is not ("" or "[n/a]" or "[n/s]" or "n/a") ? f[i] : "";
            var st = Get(status).ToLowerInvariant();

            if (st == "service")
            {
                // Advanced IP Scanner lists services under their host: Name = IP, Type = HTTP/HTTPS/FTP/..., OS column = banner.
                if (IpUtil.TryParse(Get(name), out var sip) && hosts.TryGetValue(sip, out var sh) && Get(os) is { Length: > 0 } banner)
                {
                    var t = Get(type).ToUpperInvariant();
                    int port = t switch { "HTTP" => 80, "HTTPS" => 443, "FTP" => 21, "RDP" => 3389, "RADMIN" => 4899, _ => 0 };
                    if (t is "HTTP" or "HTTPS")
                    {
                        if (!sh.Web.Any(w => w.Url.StartsWith(t.ToLowerInvariant() + ":")))
                            sh.Web.Add(new WebInfo($"{t.ToLowerInvariant()}://{sh.Ip}/", 200, banner.Replace("Tunnel is ssl: ", ""), null, null, null));
                    }
                    else if (port > 0) sh.Banners.TryAdd(port, banner);
                    if (port > 0 && !sh.OpenPorts.Contains(port)) { sh.OpenPorts.Add(port); sh.OpenPorts.Sort(); }
                }
                continue;
            }
            if (st is "dead" or "unknown" or "offline") { skipped++; continue; }
            if (!IpUtil.TryParse(Get(ip), out var addr)) { skipped++; continue; }

            var h = hosts.TryGetValue(addr, out var existing) ? existing : new HostResult { IpValue = addr, Status = HostStatus.Alive, ScannedAt = DateTime.Now };
            hosts[addr] = h;
            if (!h.FoundBy.Contains(source)) h.FoundBy.Add(source);

            if (Get(name) is { Length: > 0 } n && !IpUtil.TryParse(n, out _)) h.DnsName ??= n;
            if (MacAddress.TryParse(Get(mac), out var m) && MacAddress.IsUsable(m)) { h.MacValue ??= m; h.MacSource ??= source; }
            if (Get(nbName) is { Length: > 0 } nb) h.NetBiosName ??= nb;
            if (Get(nbGroup) is { Length: > 0 } wg) h.Workgroup ??= wg;
            if (Get(nbInfo) is { Length: > 0 } info) ParseAngryNetBios(h, info);
            if (Get(user) is { Length: > 0 } u) h.LoggedOnUser ??= u;
            if (Get(os) is { Length: > 0 } o) h.OsGuess ??= o;
            if (int.TryParse(Get(ttl), out var t2)) h.Ttl ??= t2;
            if (PingRegex().Match(Get(ping)) is { Success: true } pm) h.PingMs ??= double.Parse(pm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            if (Get(ports) is { Length: > 0 } ps) Union(h.OpenPorts, ps);
            if (Get(filtered) is { Length: > 0 } fp) Union(h.FilteredPorts, fp);
            if (Get(web) is { Length: > 0 } wd && h.Web.Count == 0) h.Web.Add(new WebInfo($"http://{h.Ip}/", 200, wd, null, null, null));
            if (Get(comments) is { Length: > 0 } c) h.Comment ??= c;
        }
        return new Result(source, hosts.Values.OrderBy(h => h.IpValue).ToList(), skipped);
    }

    // ── XML (Angry IP Scanner: <host address="..."><result name="Ping">…</result>) ──

    public static Result FromXml(string text, string fileName)
    {
        var doc = XDocument.Parse(text);
        var hosts = new List<HostResult>();
        int skipped = 0;
        const string source = "Angry IP Scanner report";
        foreach (var hx in doc.Descendants("host"))
        {
            if (!IpUtil.TryParse((string?)hx.Attribute("address") ?? "", out var addr)) { skipped++; continue; }
            var r = hx.Elements("result").ToDictionary(e => ((string?)e.Attribute("name") ?? "").ToLowerInvariant(), e => e.Value.Trim());
            string Get(string k) => r.TryGetValue(k, out var v) && v is not ("" or "[n/a]" or "[n/s]") ? v : "";
            var h = new HostResult { IpValue = addr, Status = HostStatus.Alive, ScannedAt = DateTime.Now };
            h.FoundBy.Add(source);
            if (Get("hostname") is { Length: > 0 } n) h.DnsName = n;
            if (MacAddress.TryParse(Get("mac address"), out var m) && MacAddress.IsUsable(m)) { h.MacValue = m; h.MacSource = source; }
            if (int.TryParse(Get("ttl"), out var ttl)) h.Ttl = ttl;
            if (PingRegex().Match(Get("ping")) is { Success: true } pm) h.PingMs = double.Parse(pm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            if (Get("ports") is { Length: > 0 } ps) Union(h.OpenPorts, ps);
            if (Get("filtered ports") is { Length: > 0 } fp) Union(h.FilteredPorts, fp);
            if (Get("netbios info") is { Length: > 0 } info) ParseAngryNetBios(h, info);
            if (Get("web detect") is { Length: > 0 } wd) h.Web.Add(new WebInfo($"http://{h.Ip}/", 200, wd, null, null, null));
            if (Get("comments") is { Length: > 0 } c) h.Comment = c;
            hosts.Add(h);
        }
        if (hosts.Count == 0 && skipped == 0) throw new InvalidDataException("No <host> entries were found.");
        return new Result(source, hosts, skipped);
    }

    /// <summary>Copies what <paramref name="from"/> knows into <paramref name="into"/> without overwriting anything already known.</summary>
    public static void MergeInto(HostResult into, HostResult from)
    {
        into.Status = HostStatus.Alive;
        foreach (var f in from.FoundBy) if (!into.FoundBy.Contains(f)) into.FoundBy.Add(f);
        into.DnsName ??= from.DnsName; into.NetBiosName ??= from.NetBiosName; into.Workgroup ??= from.Workgroup;
        into.LoggedOnUser ??= from.LoggedOnUser; into.MdnsName ??= from.MdnsName;
        if (into.MacValue == null && from.MacValue != null) { into.MacValue = from.MacValue; into.MacSource = from.MacSource; }
        if (into.MacValue is ulong macA && from.MacValue is ulong macB && macA != macB)
            into.Conflict = $"{string.Join(", ", from.FoundBy)} saw MAC {MacAddress.Format(macB)} at this IP (this scan saw {MacAddress.Format(macA)}). The address may have moved to another device, or two devices share it.";
        into.PingMs ??= from.PingMs; into.Ttl ??= from.Ttl; into.OsGuess ??= from.OsGuess;
        into.OpenPorts = into.OpenPorts.Union(from.OpenPorts).Order().ToList();
        into.FilteredPorts = into.FilteredPorts.Union(from.FilteredPorts).Except(into.OpenPorts).Order().ToList();
        foreach (var w in from.Web) if (!into.Web.Any(x => x.Url == w.Url)) into.Web.Add(w);
        foreach (var b in from.Banners) into.Banners.TryAdd(b.Key, b.Value);
        foreach (var s in from.Shares) if (!into.Shares.Contains(s)) into.Shares.Add(s);
        into.Snmp ??= from.Snmp; into.SnmpIdentity ??= from.SnmpIdentity; into.Upnp ??= from.Upnp;
        if (string.IsNullOrEmpty(into.Comment)) into.Comment = from.Comment;
    }

    // Angry's NetBIOS column: "WORKGROUP\NAME [00:11:22:33:44:55]" or "WORKGROUP\USER@NAME [mac]".
    private static void ParseAngryNetBios(HostResult h, string info)
    {
        var m = AngryNetBiosRegex().Match(info);
        if (!m.Success) return;
        if (m.Groups["wg"].Success && m.Groups["wg"].Value.Length > 0) h.Workgroup ??= m.Groups["wg"].Value;
        if (m.Groups["user"].Success && m.Groups["user"].Value.Length > 0) h.LoggedOnUser ??= m.Groups["user"].Value;
        h.NetBiosName ??= m.Groups["name"].Value;
        if (h.MacValue == null && MacAddress.TryParse(m.Groups["mac"].Value, out var mac) && MacAddress.IsUsable(mac)) { h.MacValue = mac; h.MacSource = "NetBIOS (report)"; }
    }

    private static void Union(List<int> into, string spec)
    {
        var ports = PortScanner.ParsePorts(spec.Replace(' ', ','), out var error);
        if (error != null) return;
        foreach (var p in ports) if (!into.Contains(p)) into.Add(p);
        into.Sort();
    }

    private static List<string> Split(string line, char sep)
    {
        if (sep != ',' && sep != ';') return line.Split(sep).ToList();
        var result = new List<string>();
        var sb = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"') { if (quoted && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; } else quoted = !quoted; }
            else if (c == sep && !quoted) { result.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        result.Add(sb.ToString());
        return result;
    }

    [GeneratedRegex(@"(^|[|,;\t""\s])IP( ?Address)?\s*(""|[|,;\t]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"(\d+(?:\.\d+)?)\s*ms")]
    private static partial Regex PingRegex();

    [GeneratedRegex(@"^(?:(?<wg>[^\\]*)\\)?(?:(?<user>[^@\s]+)@)?(?<name>[^\s\[]+)\s*(?:\[(?<mac>[0-9A-Fa-f:\-]+)\])?")]
    private static partial Regex AngryNetBiosRegex();
}
