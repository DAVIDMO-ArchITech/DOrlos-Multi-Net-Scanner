namespace MultiNetScanner.Core;

/// <summary>Everything that controls a scan. Saved with the app settings.</summary>
public sealed class ScanOptions
{
    /// <summary>Scan agents: how many addresses are worked on at the same time.</summary>
    public int Agents { get; set; } = Math.Clamp(Environment.ProcessorCount * 32, 64, 512);
    /// <summary>CPU cores the scanner may use (0 = all).</summary>
    public int CpuCores { get; set; }

    // Discovery
    public int PingCount { get; set; } = 1;
    public int PingTimeoutMs { get; set; } = 800;
    public bool UseArp { get; set; } = true;
    public bool UseTcpDiscovery { get; set; } = true;
    public string TcpDiscoveryPorts { get; set; } = "80,443,445,22,3389,135,139,62078";
    /// <summary>Scan every address fully even if nothing answers (for devices that hide from ping).</summary>
    public bool TreatAllAsAlive { get; set; }

    // Ports
    public bool ScanPorts { get; set; } = true;
    public string Ports { get; set; } = PortCatalog.DefaultPorts;
    public int PortTimeoutMs { get; set; } = 700;
    public int PortParallelPerHost { get; set; } = 8;
    public bool ReportFilteredPorts { get; set; }

    // Identification
    public bool ResolveDns { get; set; } = true;
    public int DnsTimeoutMs { get; set; } = 2500;
    public bool NetBios { get; set; } = true;
    public bool Mdns { get; set; } = true;
    public bool Snmp { get; set; } = true;
    public string SnmpCommunity { get; set; } = "public";
    public bool WebDetect { get; set; } = true;
    public bool Banners { get; set; } = true;
    public bool Shares { get; set; } = true;
    public bool HiddenShares { get; set; }
    public bool Upnp { get; set; } = true;
    public int ProbeTimeoutMs { get; set; } = 1500;

    public bool SkipNetworkAndBroadcast { get; set; } = true;

    /// <summary>
    /// Network-safety limits, separate from the agent count: how many pings and ARP requests may be in flight at once.
    /// Wi-Fi links and home routers drop replies when hundreds arrive together, so more agents never means lost results.
    /// </summary>
    public int MaxPingsInFlight { get; set; } = 96;
    public int MaxArpInFlight { get; set; } = 96;

    public ScanOptions Clone() => (ScanOptions)MemberwiseClone();

    /// <summary>Ready-made speed/depth profiles.</summary>
    public static ScanOptions Profile(string name)
    {
        var o = new ScanOptions();
        switch (name)
        {
            case "Fast":
                o.Ports = PortCatalog.Presets[0].Ports; o.PingTimeoutMs = 500; o.PortTimeoutMs = 400;
                o.Snmp = false; o.Shares = false; o.Upnp = true; o.DnsTimeoutMs = 1500; o.ProbeTimeoutMs = 900;
                o.Agents = Math.Clamp(Environment.ProcessorCount * 48, 128, 1024);
                break;
            case "Deep":
                o.Ports = PortCatalog.Presets[2].Ports; o.PingCount = 3; o.PingTimeoutMs = 1200; o.PortTimeoutMs = 1200;
                o.ReportFilteredPorts = true; o.ProbeTimeoutMs = 2500; o.DnsTimeoutMs = 4000;
                o.Agents = Math.Clamp(Environment.ProcessorCount * 16, 32, 256);
                break;
        }
        return o;
    }
}
