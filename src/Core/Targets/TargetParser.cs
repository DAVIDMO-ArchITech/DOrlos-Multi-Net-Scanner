using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace MultiNetScanner.Core;

/// <summary>An inclusive range of IPv4 addresses.</summary>
public readonly record struct IpRange(uint Start, uint End)
{
    public long Count => (long)End - Start + 1;
    public bool Contains(uint ip) => ip >= Start && ip <= End;
    public override string ToString() => Start == End ? IpUtil.ToText(Start) : $"{IpUtil.ToText(Start)} – {IpUtil.ToText(End)}";
}

/// <summary>One line of the target list, as the user typed it, with the addresses it stands for.</summary>
public sealed record TargetSpec(string Text, string Label, List<IpRange> Ranges)
{
    public long Count => Ranges.Sum(r => r.Count);
}

public sealed record ParsedTargets(List<TargetSpec> Specs, List<string> Errors)
{
    /// <summary>All ranges, sorted and merged so no address is scanned twice.</summary>
    public List<IpRange> Merged => TargetParser.Merge(Specs.SelectMany(s => s.Ranges));
    public long Count => Merged.Sum(r => r.Count);
}

/// <summary>
/// Understands every way people write scan targets, any number at once, separated by new lines, commas or semicolons:
///   192.168.1.0/24 · 10.0.0.1-10.0.3.254 · 10.0.0.1-50 · 192.168.1.* · 172.16.*.* · 192.168.1.0/255.255.255.0
///   192.168.1.10 · server01 · printer.example.com · # comments
/// </summary>
public static class TargetParser
{
    public const long MaxAddresses = 1L << 24; // a /8 at most per scan

    public static async Task<ParsedTargets> ParseAsync(string text, bool skipNetworkAndBroadcast = true, CancellationToken ct = default)
    {
        var specs = new List<TargetSpec>();
        var errors = new List<string>();
        foreach (var raw in Tokens(text))
        {
            try
            {
                var spec = ParseOne(raw, skipNetworkAndBroadcast);
                if (spec != null) { specs.Add(spec); continue; }

                // Not an address: treat it as a host name.
                if (Regex.IsMatch(raw, @"^[A-Za-z0-9]([A-Za-z0-9\-\.]*[A-Za-z0-9])?$"))
                {
                    var addrs = (await Dns.GetHostAddressesAsync(raw, AddressFamily.InterNetwork, ct)).Select(IpUtil.ToUInt).Distinct().ToList();
                    if (addrs.Count == 0) errors.Add($"“{raw}”: no IPv4 address found");
                    else specs.Add(new TargetSpec(raw, raw, addrs.Select(a => new IpRange(a, a)).ToList()));
                }
                else errors.Add($"“{raw}” isn't an address, range or name");
            }
            catch (SocketException) { errors.Add($"“{raw}”: name not found"); }
            catch (FormatException ex) { errors.Add($"“{raw}”: {ex.Message}"); }
        }
        return new ParsedTargets(specs, errors);
    }

    public static IEnumerable<string> Tokens(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            var l = line;
            int hash = l.IndexOf('#');
            if (hash >= 0) l = l[..hash];
            foreach (var t in l.Split([',', ';', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                // "10.0.0.1 - 10.0.0.9" → one token; other spaces separate tokens
                foreach (var part in Regex.Replace(t, @"\s*-\s*", "-").Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    yield return part;
            }
        }
    }

    /// <summary>Parses one address-style token, or returns null if it isn't one (it may be a host name).</summary>
    public static TargetSpec? ParseOne(string t, bool skipNetworkAndBroadcast = true)
    {
        Match m;
        // CIDR or address/netmask
        if ((m = Regex.Match(t, @"^(\d+\.\d+\.\d+\.\d+)/(\d+(?:\.\d+\.\d+\.\d+)?)$")).Success)
        {
            if (!IpUtil.TryParse(m.Groups[1].Value, out uint ip)) throw new FormatException("bad address");
            int prefix;
            if (m.Groups[2].Value.Contains('.'))
            {
                if (!IpUtil.TryParse(m.Groups[2].Value, out uint mask) || (prefix = IpUtil.PrefixFromMask(mask)) < 0) throw new FormatException("bad netmask");
            }
            else if (!int.TryParse(m.Groups[2].Value, out prefix) || prefix is < 0 or > 32) throw new FormatException("prefix must be 0–32");
            if (prefix < 8) throw new FormatException("ranges larger than /8 aren't supported");
            uint mask2 = IpUtil.MaskFromPrefix(prefix);
            uint start = ip & mask2, end = start | ~mask2;
            if (skipNetworkAndBroadcast && prefix <= 30) { start++; end--; }
            return new TargetSpec(t, $"{IpUtil.ToText(ip & mask2)}/{prefix}", [new IpRange(start, end)]);
        }
        // Full range a.b.c.d-e.f.g.h
        if ((m = Regex.Match(t, @"^(\d+\.\d+\.\d+\.\d+)-(\d+\.\d+\.\d+\.\d+)$")).Success)
        {
            if (!IpUtil.TryParse(m.Groups[1].Value, out uint a) || !IpUtil.TryParse(m.Groups[2].Value, out uint b)) throw new FormatException("bad address");
            if (b < a) (a, b) = (b, a);
            if ((long)b - a + 1 > MaxAddresses) throw new FormatException("range is larger than a /8");
            return new TargetSpec(t, t, [new IpRange(a, b)]);
        }
        // Short range a.b.c.d-n (last octet)
        if ((m = Regex.Match(t, @"^(\d+\.\d+\.\d+)\.(\d+)-(\d+)$")).Success)
        {
            if (!IpUtil.TryParse($"{m.Groups[1].Value}.{m.Groups[2].Value}", out uint a) || !int.TryParse(m.Groups[3].Value, out int last) || last > 255)
                throw new FormatException("bad range");
            uint b = (a & 0xFFFFFF00) | (uint)last;
            if (b < a) (a, b) = (b, a);
            return new TargetSpec(t, t, [new IpRange(a, b)]);
        }
        // Wildcards: 192.168.1.* · 10.*.*.* · 192.168.1-3.*
        if (t.Contains('*') && (m = Regex.Match(t, @"^([\d\*\-]+)\.([\d\*\-]+)\.([\d\*\-]+)\.([\d\*\-]+)$")).Success)
        {
            var octets = Enumerable.Range(1, 4).Select(i => OctetRange(m.Groups[i].Value)).ToArray();
            long total = octets.Aggregate(1L, (acc, o) => acc * (o.Hi - o.Lo + 1));
            if (total > MaxAddresses) throw new FormatException("wildcard covers more than a /8");
            var ranges = new List<IpRange>();
            for (int a = octets[0].Lo; a <= octets[0].Hi; a++)
            for (int b = octets[1].Lo; b <= octets[1].Hi; b++)
            for (int c = octets[2].Lo; c <= octets[2].Hi; c++)
            {
                uint baseIp = (uint)(a << 24 | b << 16 | c << 8);
                int lo = octets[3].Lo, hi = octets[3].Hi;
                if (skipNetworkAndBroadcast && m.Groups[4].Value == "*") { lo = 1; hi = 254; }
                ranges.Add(new IpRange(baseIp | (uint)lo, baseIp | (uint)hi));
            }
            return new TargetSpec(t, t, Merge(ranges));
        }
        // Single address
        if (IpUtil.TryParse(t, out uint single)) return new TargetSpec(t, t, [new IpRange(single, single)]);
        if (Regex.IsMatch(t, @"^[\d\.\-/\*]+$")) throw new FormatException("isn't a valid address or range");
        return null;
    }

    private static (int Lo, int Hi) OctetRange(string s)
    {
        if (s == "*") return (0, 255);
        var parts = s.Split('-');
        int lo = int.Parse(parts[0]), hi = parts.Length > 1 ? int.Parse(parts[1]) : lo;
        if (lo > 255 || hi > 255) throw new FormatException("octet over 255");
        return lo <= hi ? (lo, hi) : (hi, lo);
    }

    public static List<IpRange> Merge(IEnumerable<IpRange> ranges)
    {
        var sorted = ranges.OrderBy(r => r.Start).ToList();
        var result = new List<IpRange>();
        foreach (var r in sorted)
        {
            if (result.Count > 0 && (long)r.Start <= (long)result[^1].End + 1)
                result[^1] = new IpRange(result[^1].Start, Math.Max(result[^1].End, r.End));
            else result.Add(r);
        }
        return result;
    }

    public static IEnumerable<uint> Enumerate(IEnumerable<IpRange> ranges)
    {
        foreach (var r in ranges)
            for (long ip = r.Start; ip <= r.End; ip++) yield return (uint)ip;
    }
}
