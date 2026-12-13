namespace MultiNetScanner.Core;

/// <summary>Names for well-known ports, and the port presets offered in the app.</summary>
public static class PortCatalog
{
    private static readonly Dictionary<int, string> Names = new()
    {
        [20] = "FTP-data", [21] = "FTP", [22] = "SSH", [23] = "Telnet", [25] = "SMTP", [53] = "DNS", [67] = "DHCP", [69] = "TFTP",
        [80] = "HTTP", [81] = "HTTP", [88] = "Kerberos", [102] = "Siemens S7", [110] = "POP3", [111] = "RPC", [119] = "NNTP", [123] = "NTP",
        [135] = "MS-RPC", [137] = "NetBIOS", [139] = "NetBIOS", [143] = "IMAP", [161] = "SNMP", [179] = "BGP", [389] = "LDAP",
        [443] = "HTTPS", [445] = "SMB", [465] = "SMTPS", [502] = "Modbus", [514] = "Syslog", [515] = "LPD", [548] = "AFP", [554] = "RTSP",
        [587] = "SMTP", [631] = "IPP", [636] = "LDAPS", [873] = "rsync", [902] = "VMware", [990] = "FTPS", [993] = "IMAPS", [995] = "POP3S",
        [1080] = "SOCKS", [1194] = "OpenVPN", [1433] = "SQL Server", [1521] = "Oracle", [1723] = "PPTP", [1883] = "MQTT", [1900] = "UPnP",
        [2000] = "Cisco SCCP", [2049] = "NFS", [2375] = "Docker", [2376] = "Docker", [3000] = "HTTP-alt", [3074] = "Xbox", [3268] = "LDAP-GC",
        [3306] = "MySQL", [3389] = "RDP", [3478] = "STUN", [4433] = "HTTPS-alt", [4899] = "Radmin", [5000] = "UPnP/HTTP", [5001] = "HTTPS-alt",
        [5060] = "SIP", [5061] = "SIPS", [5353] = "mDNS", [5432] = "PostgreSQL", [5500] = "VNC", [5555] = "ADB", [5800] = "VNC-HTTP",
        [5900] = "VNC", [5985] = "WinRM", [5986] = "WinRM-S", [6379] = "Redis", [6443] = "Kubernetes", [6466] = "Android TV", [6467] = "Android TV",
        [7000] = "AirPlay", [7547] = "TR-069", [8000] = "HTTP-alt", [8008] = "Chromecast", [8009] = "Chromecast", [8080] = "HTTP-proxy",
        [8081] = "HTTP-alt", [8086] = "InfluxDB", [8123] = "Home Assistant", [8291] = "MikroTik Winbox", [8443] = "HTTPS-alt", [8728] = "MikroTik API",
        [8883] = "MQTT-TLS", [8888] = "HTTP-alt", [9000] = "HTTP-alt", [9090] = "HTTP-alt", [9100] = "Printing (JetDirect)", [9200] = "Elasticsearch",
        [9295] = "PlayStation", [10000] = "Webmin", [10001] = "Ubiquiti", [11211] = "Memcached", [17500] = "Dropbox LAN", [20000] = "DNP3",
        [27017] = "MongoDB", [32400] = "Plex", [34567] = "DVR (XMeye)", [37777] = "Dahua", [44818] = "EtherNet/IP", [47808] = "BACnet",
        [49152] = "UPnP", [62078] = "iPhone sync",
    };

    public static string? Short(int port) => Names.GetValueOrDefault(port);
    public static string Describe(int port) => Names.TryGetValue(port, out var n) ? $"{port} ({n})" : port.ToString();

    public static readonly (string Name, string Ports, string Hint)[] Presets =
    [
        ("Quick", "22,80,443,445,3389", "The ports that tell you the most, fastest"),
        ("Standard", "21,22,23,25,53,80,81,110,135,139,143,161,443,445,515,548,554,631,1883,3389,4899,5000,5001,5060,5900,8000,8008,8080,8443,9100,37777,62078",
            "Remote access, web, file sharing, printers, cameras, phones"),
        ("Deep", "20-25,53,67,69,80-90,102,110,111,119,123,135,137-139,143,161,179,389,443,445,465,502,514,515,548,554,587,631,636,873,902,990,993,995,1080,1194,1433,1521,1723,1883,1900,2000,2049,2375,2376,3000,3074,3268,3306,3389,3478,4433,4899,5000,5001,5060,5061,5432,5500,5555,5800,5900-5910,5985,5986,6379,6443,6466,6467,7000,7547,8000-8010,8080-8090,8123,8291,8443,8728,8883,8888,9000,9090,9100,9200,9295,10000,10001,11211,17500,20000,27017,32400,34567,37777,44818,47808,49152,62078",
            "Everything above plus databases, industrial, smart-home and admin ports"),
        ("Every port", "1-65535", "All 65,535 ports. Slow: use on a few hosts only"),
    ];

    public const string DefaultPorts = "21,22,23,25,53,80,81,110,135,139,143,161,443,445,515,548,554,631,1883,3389,4899,5000,5001,5060,5900,8000,8008,8080,8443,9100,37777,62078";
}
