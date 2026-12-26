namespace MultiNetScanner.Core;

/// <summary>
/// One scan plan: what to scan, from which network adapter, and with which options. Every enabled plan runs at the
/// same time when Scan is pressed, each with its own profile, agents and settings.
/// </summary>
public sealed class ScanPlan
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    /// <summary>Included when Scan is pressed.</summary>
    public bool Enabled { get; set; } = true;
    public string Targets { get; set; } = "";
    public string Profile { get; set; } = "Standard";
    public ScanOptions Options { get; set; } = new();
    /// <summary>The Windows adapter name to scan from (e.g. "Ethernet 2"). Empty = automatic: Windows picks by route.</summary>
    public string Adapter { get; set; } = "";
    /// <summary>The name follows the adapter (set by the app, not typed by the user).</summary>
    public bool AutoName { get; set; }
    /// <summary>Timed scan: after a full scan finishes, scan again every <see cref="RepeatMinutes"/> minutes while the app is open.</summary>
    public bool RepeatScan { get; set; }
    /// <summary>Minutes between timed scans, 5 to 90 (15 by default).</summary>
    public int RepeatMinutes { get; set; } = 15;
    public const int MinRepeatMinutes = 5, MaxRepeatMinutes = 90;
    /// <summary>Whether the plan's card is open on the Scan page.</summary>
    public bool Expanded { get; set; } = true;

    /// <summary>A copy safe to save in a scan file someone else may open: the SNMP communities are blanked.</summary>
    public ScanPlan ForSharing()
    {
        var p = Clone();
        p.Options.SnmpCommunity = "";
        return p;
    }

    public ScanPlan Clone()
    {
        var p = (ScanPlan)MemberwiseClone();
        p.Options = Options.Clone();
        return p;
    }
}

/// <summary>The local addresses a plan scans from, resolved from its adapter name when the scan starts.</summary>
public sealed class ScanSource
{
    public static readonly ScanSource Automatic = new("", []);

    public string AdapterName { get; }
    /// <summary>This adapter's IPv4 networks. Empty for automatic.</summary>
    public IReadOnlyList<LocalNetwork> Networks { get; }
    public bool IsAutomatic => Networks.Count == 0;

    public ScanSource(string adapterName, IReadOnlyList<LocalNetwork> networks)
    {
        AdapterName = adapterName;
        Networks = networks;
    }

    /// <summary>The adapter's address to send from for this target: one on the same subnet if there is one, else its first.</summary>
    public uint AddressFor(uint ip)
    {
        if (Networks.Count == 0) return 0;
        foreach (var n in Networks) if (n.Contains(ip)) return n.Address;
        return Networks[0].Address;
    }

    /// <summary>Finds the adapter by name among the connected ones. Null if it isn't connected (or has no IPv4 address).</summary>
    public static ScanSource? Resolve(string adapterName, IReadOnlyList<LocalNetwork> locals)
    {
        if (string.IsNullOrWhiteSpace(adapterName)) return Automatic;
        var nets = locals.Where(n => n.AdapterName.Equals(adapterName, StringComparison.OrdinalIgnoreCase)).ToList();
        return nets.Count == 0 ? null : new ScanSource(adapterName, nets);
    }
}

