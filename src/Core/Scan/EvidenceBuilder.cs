namespace MultiNetScanner.Core;

/// <summary>Lists every fact known about a host with its source and confidence (saved in .mnscan v2).</summary>
public static class EvidenceBuilder
{
    public static List<Evidence> Build(HostResult h)
    {
        var e = new List<Evidence>();
        var t = h.ScannedAt == default ? DateTime.Now : h.ScannedAt;
        void Add(string fact, string? value, string source, int confidence)
        {
            if (!string.IsNullOrWhiteSpace(value) && !e.Any(x => x.Fact == fact && x.Source == source && x.Value == value))
                e.Add(new Evidence(fact, value.Trim(), source, Math.Clamp(confidence, 1, 100), t));
        }

        foreach (var v in h.TypeVotes) Add(Facts.Type, DeviceTypes.Name(v.Type), v.Reason, v.Weight);
        if (h.Mac != null) Add(Facts.Mac, h.Mac, h.MacSource ?? "scan", h.MacSource == "ARP" || h.MacSource == "This PC" ? 100 : 80);
        Add(Facts.Name, h.NetBiosName, "NetBIOS", 95);
        Add(Facts.Name, h.DnsName, h.DnsSource ?? "Reverse DNS", h.DnsSource == null ? 85 : 70);
        Add(Facts.Name, h.MdnsName, "Bonjour (mDNS)", 90);
        Add(Facts.Name, h.Snmp?.Name, "SNMP", 90);
        Add(Facts.Name, h.Upnp?.FriendlyName, "UPnP", 85);
        if (h.SnmpIdentity is { } id)
        {
            int c = id.Match switch { SnmpMatch.Model => 100, SnmpMatch.Family => 85, _ => 60 };
            Add(Facts.Maker, id.Brand, "SNMP ID (device database)", c);
            if (id.Match >= SnmpMatch.Family) Add(Facts.Model, id.DisplayName, "SNMP ID (device database)", c);
        }
        Add(Facts.Model, h.Snmp?.Description, "SNMP description", 60);
        if (h.Upnp is { } u) { Add(Facts.Model, u.Model, "UPnP", 85); Add(Facts.Maker, u.Manufacturer, "UPnP", 85); }
        foreach (var d in h.Discovery)
        {
            Add(Facts.Name, d.Name, d.Source, 85);
            Add(Facts.Model, d.MakerModel, d.Source, 90);
            Add(Facts.Maker, d.Maker, d.Source, 85);
            Add(Facts.Serial, d.Serial, d.Source, 90);
            Add(Facts.Firmware, d.Firmware, d.Source, 85);
        }
        if (h.Printer is { } pr)
        {
            Add(Facts.Model, pr.Model, "Printer MIB (SNMP)", 95);
            Add(Facts.Serial, pr.Serial, "Printer MIB (SNMP)", 95);
        }
        Add(Facts.Maker, h.Vendor, "MAC address maker (IEEE)", h.RandomizedMac ? 10 : 70);
        Add(Facts.Os, h.OsGuess, "guess from ports, TTL and names", 40);
        if (h.Location is { } loc) Add(Facts.Location, loc.ToString(), $"MAC table of {loc.SwitchName}", loc.DevicesOnPort <= 1 ? 95 : 75);
        foreach (var a in h.Ipv6) Add(Facts.Ipv6, a, "Windows neighbor table", 90);
        foreach (var f in h.FoundBy) Add(Facts.FoundBy, f, f, 100);
        return e;
    }
}
