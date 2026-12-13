using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace MultiNetScanner.Core;

/// <summary>Wake-on-LAN "magic packets".</summary>
public static class WakeOnLan
{
    public static byte[] MagicPacket(ulong mac)
    {
        var p = new byte[102];
        for (int i = 0; i < 6; i++) p[i] = 0xFF;
        var m = MacAddress.ToBytes(mac);
        for (int r = 0; r < 16; r++) Buffer.BlockCopy(m, 0, p, 6 + r * 6, 6);
        return p;
    }

    /// <summary>Sends the packet to the global broadcast, the subnet broadcast of every adapter, and the last known IP; on ports 9 and 7.</summary>
    public static async Task<int> SendAsync(ulong mac, uint? lastIp = null)
    {
        var packet = MagicPacket(mac);
        var targets = new HashSet<IPEndPoint>();
        foreach (int port in new[] { 9, 7 })
        {
            targets.Add(new IPEndPoint(IPAddress.Broadcast, port));
            foreach (var n in LocalNetworks.Get()) targets.Add(new IPEndPoint(IpUtil.ToIp(n.Broadcast), port));
            if (lastIp is uint ip)
            {
                targets.Add(new IPEndPoint(IpUtil.ToIp(ip), port));
                targets.Add(new IPEndPoint(IpUtil.ToIp(ip | 0xFF), port)); // directed /24 broadcast for routed subnets
            }
        }
        using var udp = new UdpClient { EnableBroadcast = true };
        int sent = 0;
        foreach (var ep in targets)
        {
            try { await udp.SendAsync(packet, ep); sent++; } catch (SocketException) { }
        }
        return sent;
    }
}

/// <summary>A user-defined "Open with" command, e.g. ssh {ip} or a browser on http://{ip}:8080.</summary>
public sealed class Opener
{
    public string Name { get; set; } = "";
    /// <summary>Program or URL. Placeholders: {ip} {name} {mac} {port}</summary>
    public string Command { get; set; } = "";
    public string Arguments { get; set; } = "";
    /// <summary>Only offer this when one of these ports is open (blank = always).</summary>
    public string RequiresPorts { get; set; } = "";
    public bool InTerminal { get; set; }

    public static List<Opener> Defaults() =>
    [
        new() { Name = "Open in web browser", Command = "http://{ip}/", RequiresPorts = "80,81,8000,8080,8081,8888,3000,5000,9000" },
        new() { Name = "Open in web browser (HTTPS)", Command = "https://{ip}/", RequiresPorts = "443,8443,4433,5001" },
        new() { Name = "Explore shared folders", Command = "explorer.exe", Arguments = @"\\{ip}", RequiresPorts = "445,139" },
        new() { Name = "Remote Desktop", Command = "mstsc.exe", Arguments = "/v:{ip}", RequiresPorts = "3389" },
        new() { Name = "SSH", Command = "ssh.exe", Arguments = "{ip}", RequiresPorts = "22", InTerminal = true },
        new() { Name = "Telnet", Command = "telnet.exe", Arguments = "{ip}", RequiresPorts = "23", InTerminal = true },
        new() { Name = "FTP in Explorer", Command = "ftp://{ip}/", RequiresPorts = "21" },
        new() { Name = "Radmin Viewer", Command = @"%ProgramFiles(x86)%\Radmin Viewer 3\Radmin.exe", Arguments = "/connect:{ip}:4899", RequiresPorts = "4899" },
        new() { Name = "VNC Viewer", Command = "vncviewer.exe", Arguments = "{ip}", RequiresPorts = "5900" },
        new() { Name = "Ping continuously", Command = "ping.exe", Arguments = "-t {ip}", InTerminal = true },
        new() { Name = "Trace route", Command = "tracert.exe", Arguments = "{ip}", InTerminal = true },
    ];

    public bool AppliesTo(HostResult h)
    {
        if (string.IsNullOrWhiteSpace(RequiresPorts)) return true;
        var need = PortScanner.ParsePorts(RequiresPorts, out _);
        return need.Any(h.OpenPorts.Contains);
    }

    private string Fill(string s, HostResult h)
    {
        int port = PortScanner.ParsePorts(RequiresPorts, out _).FirstOrDefault(h.OpenPorts.Contains);
        return Environment.ExpandEnvironmentVariables(s)
            .Replace("{ip}", h.Ip).Replace("{name}", string.IsNullOrEmpty(h.Name) ? h.Ip : h.Name)
            .Replace("{mac}", h.Mac ?? "").Replace("{port}", port == 0 ? "" : port.ToString());
    }

    public void Run(HostResult h)
    {
        var cmd = Fill(Command, h);
        var args = Fill(Arguments, h);
        // Web addresses use the open port when it isn't the default
        if (cmd.StartsWith("http") && Command.Contains("{ip}/") && !string.IsNullOrEmpty(RequiresPorts))
        {
            int port = PortScanner.ParsePorts(RequiresPorts, out _).FirstOrDefault(h.OpenPorts.Contains);
            bool https = cmd.StartsWith("https");
            if (port != 0 && port != (https ? 443 : 80)) cmd = cmd.Replace($"{h.Ip}/", $"{h.Ip}:{port}/");
        }
        var psi = InTerminal
            ? new ProcessStartInfo("cmd.exe", $"/k \"\"{cmd}\" {args}\"") { UseShellExecute = true }
            : new ProcessStartInfo(cmd, args) { UseShellExecute = true };
        Process.Start(psi);
    }
}

/// <summary>Remote shutdown / restart of Windows PCs (needs admin rights on the target, like the built-in shutdown command).</summary>
public static class RemotePower
{
    public static async Task<(bool Ok, string Message)> RunAsync(string ip, bool restart, int delaySeconds, bool force, string? message)
    {
        var args = $"{(restart ? "/r" : "/s")} /m \\\\{ip} /t {Math.Clamp(delaySeconds, 0, 315360000)}{(force ? " /f" : "")}";
        if (!string.IsNullOrWhiteSpace(message)) args += $" /c \"{message.Replace("\"", "'")[..Math.Min(message.Length, 500)]}\"";
        var psi = new ProcessStartInfo("shutdown.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
        using var p = Process.Start(psi)!;
        var err = await p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        return p.ExitCode == 0 ? (true, restart ? "Restart sent." : "Shutdown sent.") : (false, string.IsNullOrWhiteSpace(err) ? $"shutdown.exe exit code {p.ExitCode}" : err.Trim());
    }

    public static Task<(bool Ok, string Message)> AbortAsync(string ip)
    {
        var psi = new ProcessStartInfo("shutdown.exe", $"/a /m \\\\{ip}") { CreateNoWindow = true, UseShellExecute = false };
        using var p = Process.Start(psi)!;
        p.WaitForExit(10000);
        return Task.FromResult(p.ExitCode == 0 ? (true, "Cancelled.") : (false, $"Couldn't cancel (exit code {p.ExitCode})."));
    }
}
