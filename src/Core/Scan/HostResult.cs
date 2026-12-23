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
    public bool RandomizedMac { get; set; }

    // Services
    public List<int> OpenPorts { get; set; } = new();
    public List<int> FilteredPorts { get; set; } = new();
    public List<string> Shares { get; set; } = new();
    public List<WebInfo> Web { get; set; } = new();
    /// <summary>Port → greeting text (software and version).</summary>
    public SortedDictionary<int, string> Banners { get; set; } = new();
    public SnmpInfo? Snmp { get; set; }
    /// <summary>What the device database says about the SNMP sysObjectID: maker, family and exact model.</summary>
    public DeviceIdentity? SnmpIdentity { get; set; }
    public UpnpInfo? Upnp { get; set; }

    // Identity
    public DeviceType DeviceType { get; set; }
    public string DeviceTypeName => DeviceTypes.Name(DeviceType);
    public string DeviceGlyph => DeviceTypes.Glyph(DeviceType);
    public string? DeviceConfidence { get; set; }
    public string? DeviceReason { get; set; }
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
    [JsonIgnore] public string Name => FirstOf(NetBiosName, ShortDns(DnsName), ShortMdns(MdnsName), Snmp?.Name, Upnp?.FriendlyName) ?? "";
    [JsonIgnore] public string FoundByText => string.Join(" + ", FoundBy);
    [JsonIgnore] public string OpenPortsText => string.Join(", ", OpenPorts);
    [JsonIgnore] public string FilteredPortsText => PortScanner.FormatPorts(FilteredPorts);
    [JsonIgnore] public string SharesText => string.Join(", ", Shares);
    [JsonIgnore] public string WebText => string.Join(" · ", Web.Select(w => w.Title ?? w.Server ?? $"HTTP {w.Status}").Distinct());
    [JsonIgnore] public string BannersText => string.Join(" · ", Banners.Select(b => $"{b.Key}: {b.Value}"));
    [JsonIgnore] public string ServicesText => string.Join(", ", OpenPorts.Select(p => PortDatabase.Shared.Short(p)).Where(s => s != null).Distinct());
    [JsonIgnore] public string Model => FirstOf(SnmpIdentity is { Match: >= SnmpMatch.Family } id ? id.DisplayName : null, UpnpModel, SnmpModel) ?? "";
    [JsonIgnore] public string PingText => PingMs is double p ? (p < 1 ? "<1 ms" : $"{p:0} ms") : "";
    [JsonIgnore] public uint SortKey => IpValue;

    private string? UpnpModel => Upnp?.Model is not { } m ? null
        : string.IsNullOrEmpty(Upnp.Manufacturer) || m.StartsWith(Upnp.Manufacturer.Split(' ')[0], StringComparison.OrdinalIgnoreCase) ? m : $"{Upnp.Manufacturer} {m}";
    private string? SnmpModel => Snmp?.Description is { } d ? (d.Length > 80 ? d[..80] + "…" : d) : null;

    private static string? FirstOf(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
    private static string? ShortDns(string? n) => n;
    private static string? ShortMdns(string? n) => n is null ? null : n.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ? n[..^6] : n;

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
