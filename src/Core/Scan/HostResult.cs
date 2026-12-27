using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace MultiNetScanner.Core;

public enum HostStatus { Dead, Alive, Scanning }

/// <summary>Everything found out about one address.</summary>
public sealed class HostResult : INotifyPropertyChanged
{
    public uint IpValue { get; init; }
    public string Ip => IpUtil.ToText(IpValue);
    public string Subnet { get; set; } = "";
    /// <summary>The scan plan that found it, and the adapter that plan scanned from (empty = automatic).</summary>
    public string Plan { get; set; } = "";
    public string Adapter { get; set; } = "";

    public HostStatus Status { get; set; }
    public bool IsAlive => Status == HostStatus.Alive;
    /// <summary>How we know it's there: ICMP, ARP, TCP, …</summary>
    public List<string> FoundBy { get; set; } = new();

    // Ping
    public double? PingMs { get; set; }
    public int? Ttl { get; set; }
    public int PingsSent { get; set; }
    public int PingsReceived { get; set; }
    public double? PacketLoss => PingsSent == 0 ? null : 100.0 * (PingsSent - PingsReceived) / PingsSent;

    // Names
    public string? DnsName { get; set; }
    public string? NetBiosName { get; set; }
    public string? Workgroup { get; set; }
    public string? LoggedOnUser { get; set; }
    public string? MdnsName { get; set; }

    // Hardware
    public ulong? MacValue { get; set; }
    public string? Mac => MacValue is ulong m ? MacAddress.Format(m) : null;
    public string? MacSource { get; set; }
    public string? Vendor { get; set; }
    public string? VendorShort { get; set; }
    public string? VendorCountry { get; set; }
    /// <summary>The maker the MAC block is registered to, when the device itself names a different maker (Brother printers use
    /// network cards whose block belongs to Foxconn's "Cloud Network Technology"). Null when the two agree.</summary>
    public string? MacVendor { get; set; }
    public bool RandomizedMac { get; set; }

    // Services
    public List<int> OpenPorts { get; set; } = new();
    public List<int> FilteredPorts { get; set; } = new();
    /// <summary>Open ports found by the smart second pass (ports this kind of device usually has, beyond the port list).</summary>
    public List<int> SecondPassPorts { get; set; } = new();
    /// <summary>Where the device is plugged in (switch, port, VLAN), from the switches' MAC tables.</summary>
    public DeviceLocation? Location { get; set; }
    /// <summary>The device's IPv6 addresses, matched by MAC from Windows' neighbor table (after an all-nodes ping).</summary>
    public List<string> Ipv6 { get; set; } = new();
    /// <summary>Where the DNS name came from when it wasn't a reverse lookup (e.g. "DNS cache").</summary>
    public string? DnsSource { get; set; }
    /// <summary>The switch and port, without the VLAN (that has its own column), and how many devices share the port.</summary>
    [JsonIgnore] public string LocationText => Location is { } l
        ? $"{l.SwitchName} port {l.Port}" + (l.DevicesOnPort > 1 ? $" ({l.DevicesOnPort} devices on this port{(l.Neighbor != null ? ", behind " + l.Neighbor : "")})" : "")
        : "";
    /// <summary>The VLAN the switch learned the device on, from its MAC table.</summary>
    [JsonIgnore] public int? Vlan => Location?.Vlan;
    [JsonIgnore] public string VlanText => Location?.Vlan?.ToString() ?? "";
    public List<string> Shares { get; set; } = new();
    public List<WebInfo> Web { get; set; } = new();
    /// <summary>Port → greeting text (software and version).</summary>
    public SortedDictionary<int, string> Banners { get; set; } = new();
    public SnmpInfo? Snmp { get; set; }
    /// <summary>Which kind of SNMP access worked ("v2c community", "v3 user “x” (SHA + AES128)"): never a secret.</summary>
    public string? SnmpAccess { get; set; }
    /// <summary>The credential that worked, kept in memory for follow-up reads (switch tables). Never saved.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public SnmpCredential? SnmpCredential { get; set; }
    /// <summary>What the device database says about the SNMP sysObjectID: maker, family and exact model.</summary>
    public DeviceIdentity? SnmpIdentity { get; set; }
    /// <summary>Printer or copier details from the standard Printer MIB: model, serial, page count, supplies.</summary>
    public PrinterInfo? Printer { get; set; }
    public UpnpInfo? Upnp { get; set; }
    /// <summary>What the device said about itself through discovery protocols and device probes (ONVIF, AirPlay, Roku, IPP, ...).</summary>
    public List<DiscoveryInfo> Discovery { get; set; } = new();

    // Identity
    public DeviceType DeviceType { get; set; }
    public string DeviceTypeName => DeviceTypes.Name(DeviceType);
    public string DeviceGlyph => DeviceTypes.Glyph(DeviceType);
    public string? DeviceConfidence { get; set; }
    public string? DeviceReason { get; set; }
    /// <summary>Every vote the classifier counted, strongest first: the "why we think so".</summary>
    public List<TypeVote> TypeVotes { get; set; } = new();
    /// <summary>Every fact with its source and confidence (filled when a scan is saved; see <see cref="HostClassifier.Evidence"/>).</summary>
    public List<Evidence> Evidence { get; set; } = new();
    public string? OsGuess { get; set; }
    public bool IsGateway { get; set; }
    /// <summary>Set when an imported report disagrees with the scan (e.g. a different MAC at this IP).</summary>
    public string? Conflict { get; set; }
    public bool IsThisPc { get; set; }

    public DateTime ScannedAt { get; set; }
    public int ScanMs { get; set; }

    // ── Things the user can change, so the UI updates live ──
    private string? _comment;
    public string? Comment { get => _comment; set => Set(ref _comment, value); }

    private bool _isNew;
    /// <summary>A device (by MAC) this PC has never seen before.</summary>
    public bool IsNew { get => _isNew; set => Set(ref _isNew, value); }

    // ── Derived, for display ──
    // Some devices (Rokus) use their serial number as their Bonjour name: their own name is more use then.
    [JsonIgnore] public string Name => FirstOf(NetBiosName, ShortDns(DnsName), ShortMdns(MdnsName) is { } bonjour && !IsSerial(bonjour) ? bonjour : null, Snmp?.Name, Upnp?.FriendlyName, Discovery.Select(d => d.Name).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))) ?? "";
    [JsonIgnore] public string FoundByText => string.Join(" + ", FoundBy);
    [JsonIgnore] public string OpenPortsText => string.Join(", ", OpenPorts);
    [JsonIgnore] public string FilteredPortsText => PortScanner.FormatPorts(FilteredPorts);
    [JsonIgnore] public string SharesText => string.Join(", ", Shares);
    [JsonIgnore] public string WebText => string.Join(" · ", Web.Select(w => w.Title ?? w.Server ?? $"HTTP {w.Status}").Distinct());
    [JsonIgnore] public string BannersText => string.Join(" · ", Banners.Select(b => $"{b.Key}: {b.Value}"));
    [JsonIgnore] public string ServicesText => string.Join(", ", OpenPorts.Select(PortName).Where(s => s != null).Distinct());
    /// <summary>Who made this device, as it told us: the SNMP brand first, else the MAC maker.</summary>
    [JsonIgnore] public string? Maker => SnmpIdentity?.Brand is { Length: > 0 } b ? b : VendorShort;
    /// <summary>A port's short name for this device ("Hikvision" for a Hikvision camera's 8000), or null when nothing uses it.</summary>
    public string? PortName(int port) => PortDatabase.Shared.Short(port, DeviceType, Maker);
    /// <summary>"8000 (Hikvision)": the port with its name for this device.</summary>
    public string PortText(int port) => PortDatabase.Shared.Describe(port, DeviceType, Maker);
    [JsonIgnore] public string Model => FirstOf(SnmpIdentity is { Match: SnmpMatch.Model } exact ? exact.DisplayName : null, Printer?.Model,
        SnmpIdentity is { Match: >= SnmpMatch.Family } id ? id.DisplayName : null, Discovery.Where(d => !string.IsNullOrWhiteSpace(d.Model)).Select(d => d.MakerModel).FirstOrDefault(), UpnpModel, SnmpModel) ?? "";
    /// <summary>Small status tags for the results list (the App Intelligence Detection column, App.I.D. when narrow). Warn badges flag something worth a look;
    /// the others confirm something the scan checked, so they read "… OK".</summary>
    [JsonIgnore] public IReadOnlyList<HostBadge> Badges
    {
        get
        {
            var b = new List<HostBadge>();
            if (IpConflict is { } ipc) b.Add(new("CONFLICT", ipc, true));
            if (Conflict is { } c) b.Add(new("CHECK", "Imported report disagrees: " + c, true));
            if (IsGateway) b.Add(new("GATEWAY OK", "The router for this network", false));
            if (SnmpAccess is { } s) b.Add(new("SNMP OK", $"Answers SNMP ({s})", false));
            if (Location != null) b.Add(new("SWITCHPORT OK", "Found in the switch's MAC table: " + Location, false));
            foreach (var d in Discovery.Where(d => d.Source is "LLDP" or "CDP")) b.Add(new(d.Source + " OK", $"Announces itself over {d.Source}", false));
            if (SecondPassPorts.Count > 0) b.Add(new("+PORTS OK", $"{SecondPassPorts.Count} more port(s) found by the smart second pass", false));
            return b;
        }
    }
    /// <summary>This device's key in the device history (its first MAC), once matched or added.</summary>
    [JsonIgnore] public string? KnownId { get; set; }
    /// <summary>Set when the device was recognized by serial or name instead of its MAC (for example a new randomized MAC).</summary>
    public string? KnownNote { get; set; }
    /// <summary>Set when another MAC answered for this address during the scan (an IP conflict, or something posing as it).</summary>
    public string? IpConflict { get; set; }
    [JsonIgnore] public string PingText => PingMs is double p ? (p < 1 ? "<1 ms" : $"{p:0} ms") : "";
    [JsonIgnore] public uint SortKey => IpValue;

    private string? UpnpModel => Upnp?.Model is not { } m ? null
        : string.IsNullOrEmpty(Upnp.Manufacturer) || m.StartsWith(Upnp.Manufacturer.Split(' ')[0], StringComparison.OrdinalIgnoreCase) ? m : $"{Upnp.Manufacturer} {m}";
    private string? SnmpModel => Snmp?.Description is { } d ? (d.Length > 80 ? d[..80] + "…" : d) : null;

    private static string? FirstOf(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
    private static string? ShortDns(string? n) => n;
    private bool IsSerial(string name) => string.Equals(name, Printer?.Serial, StringComparison.OrdinalIgnoreCase)
        || Discovery.Any(d => string.Equals(name, d.Serial, StringComparison.OrdinalIgnoreCase));
    private static string? ShortMdns(string? n) => n is null ? null : n.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ? n[..^6] : n;

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

/// <summary>A small tag shown next to a device: <paramref name="Warn"/> ones are drawn in the warning color.</summary>
public sealed record HostBadge(string Text, string Tip, bool Warn)
{
    /// <summary>The tag without its trailing " OK", which the list draws in its own color.</summary>
    public string Label => Text.EndsWith(" OK", StringComparison.Ordinal) ? Text[..^3] : Text;
    public string Ok => Text.EndsWith(" OK", StringComparison.Ordinal) ? " OK" : "";
}
