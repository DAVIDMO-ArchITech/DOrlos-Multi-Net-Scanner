using System.Text.Json;
using System.Text.RegularExpressions;

namespace MultiNetScanner.Core;

/// <summary>
/// Remembers every device this PC has seen, so new arrivals can be flagged and devices that have gone quiet listed.
/// A device is recognized by its MAC first, then by its serial number, then by a specific host name: phones and
/// laptops change their (randomized) MAC, printers get new network cards, but they keep their serial and their name.
/// Stored as JSON wherever the app keeps its settings (the registry or a file beside the app).
/// </summary>
public sealed partial class KnownDevices
{
    public sealed class Device
    {
        /// <summary>The first MAC seen: the device's key in <see cref="Devices"/>.</summary>
        public string Mac { get; set; } = "";
        /// <summary>Every other MAC this device has used.</summary>
        public List<string> OtherMacs { get; set; } = new();
        public string LastIp { get; set; } = "";
        public string? Name { get; set; }
        /// <summary>Host names it has answered to (DNS, NetBIOS, Bonjour), short and lower case.</summary>
        public List<string> Names { get; set; } = new();
        public string? Serial { get; set; }
        public string? Vendor { get; set; }
        public string? Model { get; set; }
        public string? Type { get; set; }
        public DateTime FirstSeen { get; set; }
        public DateTime LastSeen { get; set; }
    }

    public Dictionary<string, Device> Devices { get; set; } = new();

    /// <summary>Where 1.0 kept the history; read once to bring it over.</summary>
    public static string LegacyPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DOrlosMultiNetScanner", "known-devices.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static KnownDevices FromJson(string? json)
    {
        try { if (!string.IsNullOrWhiteSpace(json)) return JsonSerializer.Deserialize<KnownDevices>(json) ?? new(); }
        catch (JsonException) { }
        return new();
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public bool IsEmpty => Devices.Count == 0;

    /// <summary>How a host was matched to a device seen before.</summary>
    public enum MatchKind { None, Mac, Serial, Name }

    /// <summary>Finds the device this host is, if it has been seen before.</summary>
    public (Device? Device, MatchKind How) Find(HostResult h)
    {
        if (h.Mac is { } mac)
        {
            if (Devices.TryGetValue(mac, out var byMac)) return (byMac, MatchKind.Mac);
            if (Devices.Values.FirstOrDefault(d => d.OtherMacs.Contains(mac)) is { } byOther) return (byOther, MatchKind.Mac);
        }
        if (SerialOf(h) is { } serial && Devices.Values.FirstOrDefault(d => string.Equals(d.Serial, serial, StringComparison.OrdinalIgnoreCase)) is { } bySerial)
            return (bySerial, MatchKind.Serial);
        foreach (var name in NamesOf(h))
        {
            var hits = Devices.Values.Where(d => d.Names.Contains(name)).ToList();
            // A name counts only when one device has it and the maker doesn't contradict it (randomized MACs have no maker).
            if (hits.Count == 1 && (h.RandomizedMac || hits[0].Vendor == null || h.Vendor == null || hits[0].Vendor == h.Vendor || IsPrivate(hits[0].Vendor)))
                return (hits[0], MatchKind.Name);
        }
        return (null, MatchKind.None);
    }

    /// <summary>
    /// Records a live host. Returns true for a device never seen before. Sets <see cref="HostResult.KnownId"/> and,
    /// when it was recognized by serial or name, <see cref="HostResult.KnownNote"/>.
    /// </summary>
    public bool Observe(HostResult h)
    {
        if (h.IsThisPc && h.RandomizedMac) return false;
        var serial = SerialOf(h);
        var names = NamesOf(h).ToList();
        if (h.Mac is null && serial is null && names.Count == 0) return false;
        var now = DateTime.Now;
        var (d, how) = Find(h);
        bool isNew = d is null;
        if (d is null)
        {
            var key = h.Mac ?? (serial != null ? "serial:" + serial : "name:" + names[0]);
            d = new Device { Mac = key, FirstSeen = now };
            Devices[key] = d;
        }
        else if (how is MatchKind.Serial or MatchKind.Name)
        {
            var by = how == MatchKind.Serial ? "serial number" : "name";
            if (h.Mac is { } mac && mac != d.Mac && !d.OtherMacs.Contains(mac))
            {
                h.KnownNote = $"Recognized by its {by}: seen before as {d.Mac}, its MAC address has changed.";
                d.OtherMacs.Add(mac);
                if (d.OtherMacs.Count > 16) d.OtherMacs.RemoveAt(0);
            }
            else h.KnownNote = $"Recognized by its {by}.";
        }
        h.KnownId = d.Mac;

        d.LastIp = h.Ip; d.LastSeen = now;
        if (!string.IsNullOrEmpty(h.Name)) d.Name = h.Name;
        d.Vendor = h.Vendor ?? d.Vendor;
        if (h.Model.Length > 0) d.Model = h.Model;
        if (h.DeviceTypeName.Length > 0) d.Type = h.DeviceTypeName;
        if (serial != null) d.Serial = serial;
        foreach (var n in names) if (!d.Names.Contains(n)) d.Names.Add(n);
        if (d.Names.Count > 8) d.Names.RemoveRange(0, d.Names.Count - 8);
        return isNew;
    }

    /// <summary>Known devices last seen inside the scanned ranges that didn't answer this time.</summary>
    public List<Device> Missing(IEnumerable<IpRange> scanned, ISet<string> seenIds) =>
        Devices.Values.Where(d => !seenIds.Contains(d.Mac) && IpUtil.TryParse(d.LastIp, out var ip) && scanned.Any(r => r.Contains(ip)))
                      .OrderBy(d => IpUtil.TryParse(d.LastIp, out var ip) ? ip : 0).ToList();

    // ── What identifies a device besides its MAC ──────────────────────────────

    internal static string? SerialOf(HostResult h)
    {
        var s = (h.Printer?.Serial ?? h.Discovery.Select(x => x.Serial).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)))?.Trim();
        return s is { Length: >= 5 } && !JunkSerial().IsMatch(s) ? s : null;
    }

    /// <summary>Specific host names only: "android", "iphone", "localhost" or a bare product name could be anyone.</summary>
    internal static IEnumerable<string> NamesOf(HostResult h) =>
        new[] { h.NetBiosName, h.DnsName, h.MdnsName }
            .Select(n => n?.Split('.')[0].Trim().ToLowerInvariant())
            .Where(n => n is { Length: >= 4 } && !GenericName().IsMatch(n))
            .Select(n => n!)
            .Distinct();

    private static bool IsPrivate(string? vendor) => vendor?.StartsWith("Private", StringComparison.OrdinalIgnoreCase) == true;

    [GeneratedRegex(@"^(0+|1234\d*|x+|unknown|none|n/?a|serial|default)$", RegexOptions.IgnoreCase)]
    private static partial Regex JunkSerial();

    [GeneratedRegex(@"^(localhost|android|android-[0-9a-f]{0,6}|iphone|ipad|ipod|macbook|galaxy|smart-?tv|linuxtv|roku|chromecast|printer|camera|espressif|esp_[0-9a-f]+|host|unknown|device|desktop|laptop|router|gateway|wlan0|eth0|dhcp.*|ip-\d.*|\d+)$")]
    private static partial Regex GenericName();
}
