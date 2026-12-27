namespace MultiNetScanner.Core;

/// <summary>
/// Hands a host's clues to D.Orlo's Network Engine and keeps its answer. The rules (which clue votes for which type,
/// and how strongly) and the evidence list live in the engine (<see cref="DeviceClassifier"/>, <see cref="EvidenceBuilder"/>),
/// so every app on the engine identifies devices the same way.
/// </summary>
public static class HostClassifier
{
    /// <summary>Everything the scan learned about <paramref name="h"/>, in the engine's form.</summary>
    public static DeviceClues Clues(HostResult h, OuiInfo? oui = null) => new()
    {
        IsThisPc = h.IsThisPc, IsGateway = h.IsGateway, Ttl = h.Ttl, OpenPorts = h.OpenPorts,
        NetBiosName = h.NetBiosName, DnsName = h.DnsName, DnsSource = h.DnsSource, MdnsName = h.MdnsName,
        Mac = h.Mac, MacSource = h.MacSource, Oui = oui, Vendor = h.Vendor, RandomizedMac = h.RandomizedMac,
        Upnp = h.Upnp, Snmp = h.Snmp, SnmpIdentity = h.SnmpIdentity, Printer = h.Printer, Discovery = h.Discovery, Web = h.Web, Banners = h.Banners,
        Location = h.Location, Ipv6 = h.Ipv6, FoundBy = h.FoundBy, Seen = h.ScannedAt,
    };

    /// <summary>Works out the device type, its confidence and reason, the votes and the OS guess.</summary>
    public static void Classify(HostResult h, OuiInfo? oui)
    {
        var v = DeviceClassifier.Classify(Clues(h, oui));
        h.OsGuess = v.Os;
        h.TypeVotes = [.. v.Votes];
        h.DeviceType = v.Type;
        h.DeviceConfidence = v.Confidence;
        h.DeviceReason = v.Reason;
    }

    /// <summary>The strongest reasons behind the device's type, strongest first.</summary>
    public static List<string> Reasons(HostResult h, int max = 4) => DeviceClassifier.Reasons(h.DeviceType, h.TypeVotes, h.IsGateway, max);

    /// <summary>The next most likely type and its strongest reason, when it scored at least 60% of the device's type.</summary>
    public static (DeviceType Type, string Reason)? CloseSecond(HostResult h) => DeviceClassifier.CloseSecond(h.DeviceType, h.TypeVotes, h.IsGateway);

    /// <summary>Every fact known about the host with its source and confidence (saved in .mnscan v2).</summary>
    public static List<Evidence> Evidence(HostResult h) => EvidenceBuilder.Build(Clues(h), h.TypeVotes, h.OsGuess);
}
