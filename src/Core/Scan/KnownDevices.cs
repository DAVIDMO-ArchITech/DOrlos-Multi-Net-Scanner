using System.Text.Json;

namespace MultiNetScanner.Core;

/// <summary>
/// Remembers every device (by MAC) this PC has seen, so new arrivals on the network can be flagged
/// and devices that have gone quiet can be listed.
/// </summary>
public sealed class KnownDevices
{
    public sealed class Device
    {
        public string Mac { get; set; } = "";
        public string LastIp { get; set; } = "";
        public string? Name { get; set; }
        public string? Vendor { get; set; }
        public string? Type { get; set; }
        public DateTime FirstSeen { get; set; }
        public DateTime LastSeen { get; set; }
    }

    public Dictionary<string, Device> Devices { get; set; } = new();

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DOrlosMultiNetScanner", "known-devices.json");

    public static KnownDevices Load(string? path = null)
    {
        try
        {
            path ??= DefaultPath;
            if (File.Exists(path)) return JsonSerializer.Deserialize<KnownDevices>(File.ReadAllText(path)) ?? new();
        }
        catch { }
        return new();
    }

    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public bool IsEmpty => Devices.Count == 0;

    /// <summary>Records a live host. Returns true if this MAC has never been seen before.</summary>
    public bool Observe(HostResult h)
    {
        if (h.Mac is not { } mac || h.RandomizedMac && h.IsThisPc) return false;
        var now = DateTime.Now;
        bool isNew = !Devices.TryGetValue(mac, out var d);
        d ??= new Device { Mac = mac, FirstSeen = now };
        d.LastIp = h.Ip; d.LastSeen = now;
        if (!string.IsNullOrEmpty(h.Name)) d.Name = h.Name;
        d.Vendor = h.Vendor ?? d.Vendor;
        if (h.DeviceTypeName.Length > 0) d.Type = h.DeviceTypeName;
        Devices[mac] = d;
        return isNew;
    }

    /// <summary>Known devices last seen inside the scanned ranges that didn't answer this time.</summary>
    public List<Device> Missing(IEnumerable<IpRange> scanned, ISet<string> seenMacs) =>
        Devices.Values.Where(d => !seenMacs.Contains(d.Mac) && IpUtil.TryParse(d.LastIp, out var ip) && scanned.Any(r => r.Contains(ip)))
                      .OrderBy(d => IpUtil.TryParse(d.LastIp, out var ip) ? ip : 0).ToList();
}
