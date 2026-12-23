namespace MultiNetScanner.Core;

/// <summary>
/// Puts together everything that says where a device physically is: the switch port it's plugged into, where that
/// switch says it lives, what the device says about itself, and LLDP/CDP announcements.
/// </summary>
public static class Locator
{
    public static List<string> Describe(HostResult h, Func<uint, HostResult?> byIp)
    {
        var lines = new List<string>();
        if (h.Snmp?.Location is { Length: > 0 } own) lines.Add($"The device says it's in: “{own}”.");
        if (h.Location is { } loc)
        {
            var sw = byIp(loc.SwitchIp);
            lines.Add($"Plugged into {loc.SwitchName} ({IpUtil.ToText(loc.SwitchIp)}), port {loc.Port}" + (loc.Vlan is int v ? $", VLAN {v}." : "."));
            if (sw?.Snmp?.Location is { Length: > 0 } swLoc) lines.Add($"That switch says it's in: “{swLoc}”.");
            if (loc.DevicesOnPort > 1)
                lines.Add($"{loc.DevicesOnPort - 1} other device(s) share that port, so it's behind " +
                          (loc.Neighbor != null ? loc.Neighbor : "a small switch, a desk phone or a Wi-Fi access point") + ".");
            else lines.Add("It's the only device on that port: follow the cable from that port, or check the patch panel label.");
        }
        foreach (var d in h.Discovery.Where(d => d.Source is "LLDP" or "CDP" && !string.IsNullOrEmpty(d.Detail)))
            lines.Add($"{d.Source}: it {d.Detail}.");
        if (lines.Count == 0)
        {
            lines.Add(h.RandomizedMac
                ? "It uses a private (randomized) MAC, so it's almost surely a phone, tablet or laptop on Wi-Fi."
                : "Not placed yet: no switch shared its MAC table.");
            lines.Add("Turn on read-only SNMP on your switches (Settings ▸ SNMP communities) and scan again to see the exact switch port.");
        }
        return lines;
    }
}
