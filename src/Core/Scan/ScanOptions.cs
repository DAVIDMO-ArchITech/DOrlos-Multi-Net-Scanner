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
    public string Ports { get; set; } = PortLists.Standard.Ports;
    public int PortTimeoutMs { get; set; } = 700;
    public int PortParallelPerHost { get; set; } = 8;
    public bool ReportFilteredPorts { get; set; }
    /// <summary>After working out what a device is, check the extra ports that kind of device usually has (from the device database).</summary>
    public bool SmartSecondPass { get; set; } = true;
    /// <summary>After the scan, read switches' MAC tables over SNMP to find which switch port every device is on.</summary>
    public bool SwitchPorts { get; set; } = true;

    // Identification
    public bool ResolveDns { get; set; } = true;
    public int DnsTimeoutMs { get; set; } = 2500;
    public bool NetBios { get; set; } = true;
    public bool Mdns { get; set; } = true;
    public bool Snmp { get; set; } = true;
    /// <summary>One or more communities, separated by commas (tried at the same time; the first that answers wins).</summary>
    public string SnmpCommunity { get; set; } = "public";
    /// <summary>
    /// Runtime only, never saved: SNMPv3 users the app adds from its protected settings. Scan files and plans can be
    /// shared, so secrets never travel with them.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore] public List<SnmpCredential> SnmpV3 { get; set; } = new();

    /// <summary>Everything to try over SNMP: each community (v2c), then each v3 user.</summary>
    public List<SnmpCredential> SnmpCredentials() =>
        SnmpCommunity.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct().Select(SnmpCredential.V2c).Concat(SnmpV3).ToList();
    public bool WebDetect { get; set; } = true;
    public bool Banners { get; set; } = true;
    public bool Shares { get; set; } = true;
    public bool HiddenShares { get; set; }
    public bool Upnp { get; set; } = true;
    /// <summary>WS-Discovery/ONVIF, MikroTik and Ubiquiti discovery, LLMNR, and the Cast, AirPlay, Roku and IPP model probes.</summary>
    public bool DeviceDiscovery { get; set; } = true;
    /// <summary>Listen on the adapter with Packet Monitor during the scan (ARP, LLDP, CDP). Needs one admin prompt, so it's off by default.</summary>
    public bool ListenDuringScan { get; set; }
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
                o.Ports = PortLists.Quick.Ports; o.PingTimeoutMs = 500; o.PortTimeoutMs = 400;
                o.Snmp = false; o.Shares = false; o.Upnp = true; o.DnsTimeoutMs = 1500; o.ProbeTimeoutMs = 900;
                o.Agents = Math.Clamp(Environment.ProcessorCount * 48, 128, 1024);
                break;
            case "Deep":
                o.Ports = PortLists.Deep.Ports; o.PingCount = 3; o.PingTimeoutMs = 1200; o.PortTimeoutMs = 1200;
                o.ReportFilteredPorts = true; o.ProbeTimeoutMs = 2500; o.DnsTimeoutMs = 4000;
                o.Agents = Math.Clamp(Environment.ProcessorCount * 16, 32, 256);
                break;
        }
        return o;
    }
}
