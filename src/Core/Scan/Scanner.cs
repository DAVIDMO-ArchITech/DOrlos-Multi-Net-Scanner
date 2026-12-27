using System.Diagnostics;
using System.Net;
using System.Threading.Channels;

namespace MultiNetScanner.Core;

public sealed record ScanProgress(long Done, long Total, int Alive, int ActiveAgents, double HostsPerSecond, TimeSpan Elapsed)
{
    public double Fraction => Total == 0 ? 0 : (double)Done / Total;
    public TimeSpan? Remaining => HostsPerSecond <= 0 || Done == 0 ? null : TimeSpan.FromSeconds((Total - Done) / HostsPerSecond);
}

public sealed record ScanSummary(long Scanned, int Alive, TimeSpan Elapsed, bool Cancelled);

/// <summary>
/// Network-safety limits shared by every scan running at the same time (several scan plans), so two plans together
/// never put more pings, ARP requests or sockets in the air than one scan would.
/// </summary>
public sealed class ScanLimits(int pings, int arps, int sockets)
{
    public SemaphoreSlim PingGate { get; } = new(Math.Clamp(pings, 1, 1024));
    public SemaphoreSlim ArpGate { get; } = new(Math.Clamp(arps, 1, 1024));
    public SemaphoreSlim Sockets { get; } = new(Math.Clamp(sockets, 256, 3000));
    internal int SocketCount = Math.Clamp(sockets, 256, 3000);
}

/// <summary>
/// One set of limits for every scan running in this app at the same time (one per tab). The first scan to start
/// sets the ping and ARP limits; each scan that joins adds its share of sockets, up to the 3,000 cap.
/// </summary>
public static class SharedScanLimits
{
    private static readonly Lock Gate = new();
    private static ScanLimits? _current;
    private static int _users;

    public static ScanLimits Acquire(ScanOptions o, long addresses)
    {
        int agents = (int)Math.Clamp(o.Agents, 1, Math.Max(1, Math.Min(4096, addresses)));
        lock (Gate)
        {
            if (_current == null)
            {
                _current = new ScanLimits(o.MaxPingsInFlight, o.MaxArpInFlight, agents * 8);
                PortScanner.GlobalSockets = _current.Sockets;
            }
            else
            {
                int more = Math.Min(agents * 8, 3000 - _current.SocketCount);
                if (more > 0) { _current.Sockets.Release(more); _current.SocketCount += more; }
            }
            _users++;
            ThreadPool.GetMinThreads(out int minWorker, out int minIo);
            ThreadPool.SetMinThreads(Math.Min(minWorker + agents + 16, 1024), minIo); // ARP lookups block a thread each
            return _current;
        }
    }

    public static void Release()
    {
        lock (Gate) { if (--_users <= 0) { _users = 0; _current = null; } }
    }
}

/// <summary>
/// The scan engine. A pool of agents (parallel workers) pulls addresses from a queue that deals addresses
/// round-robin from every target, so several subnets are scanned at the same time. For each address:
///   1. discovery: ping + ARP + a few TCP ports, all at once (a device only has to answer one of them)
///   2. for live devices: ports, DNS, NetBIOS, Bonjour, SNMP, UPnP, web pages and shared folders, all at once
///   3. MAC vendor lookup and device-type classification
/// </summary>
public sealed class Scanner
{
    public event Action<HostResult>? HostCompleted;
    public event Action<ScanProgress>? Progress;

    private readonly PauseGate _pause = new();
    public bool IsPaused => _pause.IsPaused;
    public void Pause() => _pause.Pause();
    public void Resume() => _pause.Resume();

    private long _done;
    private int _alive, _active;

    /// <param name="source">The adapter to scan from (null or automatic = Windows picks by route).</param>
    /// <param name="limits">Limits shared with other scans running at the same time; null = this scan's own.</param>
    public async Task<ScanSummary> RunAsync(ParsedTargets targets, ScanOptions o, CancellationToken ct, ScanSource? source = null, ScanLimits? limits = null)
    {
        var sw = Stopwatch.StartNew();
        _done = 0; _alive = 0; _active = 0;
        var ranges = targets.Merged;
        long total = ranges.Sum(r => r.Count);

        int agents = (int)Math.Clamp(o.Agents, 1, Math.Max(1, Math.Min(4096, total)));
        if (limits == null)
        {
            ThreadPool.GetMinThreads(out int minWorker, out int minIo);
            ThreadPool.SetMinThreads(Math.Max(minWorker, Math.Min(agents + 16, 1024)), minIo); // ARP lookups block a thread each
            limits = new ScanLimits(o.MaxPingsInFlight, o.MaxArpInFlight, agents * 8);
            PortScanner.GlobalSockets = limits.Sockets;
        }

        // Windows' own knowledge, gathered while the scan runs: names in the DNS cache, IPv6 neighbors after an all-nodes ping.
        var dnsCacheTask = o.ResolveDns ? WindowsNetInfo.DnsCacheByAddressAsync(ct) : Task.FromResult(new Dictionary<uint, string>());
        var ipv6Task = o.UseArp ? WindowsNetInfo.PingAllIPv6NodesAsync(ct) : Task.FromResult(new List<NeighborEntry>());
        var ctx = new Context(o, LocalNetworks.Get(), Arp.ReadCache(), targets, source ?? ScanSource.Automatic)
        {
            DnsCache = dnsCacheTask,
            PingGate = limits.PingGate,
            ArpGate = limits.ArpGate,
        };
        using var web = o.WebDetect ? new WebProbe(Math.Max(1500, o.ProbeTimeoutMs)) : null;
        using var discovery = o.DeviceDiscovery ? new DiscoveryListener() : null;
        discovery?.Start(ctx.Locals.Where(l => !l.IsVirtual));
        using var probeHttp = o.DeviceDiscovery ? OpenInfo.NewHttp(o.ProbeTimeoutMs) : null;
        ctx.Discovery = discovery; ctx.ProbeHttp = probeHttp;
        using var ssdp = o.Upnp ? new Ssdp() : null;
        ssdp?.Start(ctx.Locals.Where(l => !l.IsVirtual));
        ctx.Web = web; ctx.Ssdp = ssdp;

        // Listen on the adapter (pktmon, one admin prompt) for ARP, LLDP and CDP while the scan runs.
        var heardArp = new System.Collections.Concurrent.ConcurrentDictionary<uint, ulong>();
        var heardNeighbors = new System.Collections.Concurrent.ConcurrentDictionary<ulong, NeighborAnnouncement>();
        var alerts = new System.Collections.Concurrent.ConcurrentDictionary<uint, ArpAlert>();
        var arpWatch = new ArpWatch(ctx.Gateways, ctx.ArpCache);
        await using var listener = o.ListenDuringScan && PktMonListener.IsAvailable ? new PktMonListener() : null;
        if (o.ListenDuringScan && listener is null) Status?.Invoke("Scanning without listening: it needs Packet Monitor from Windows 10 version 2004 or later.");
        if (listener != null)
        {
            listener.ArpHeard += a =>
            {
                if (a.SenderIp != 0 && MacAddress.IsUsable(a.SenderMac)) heardArp.TryAdd(a.SenderIp, a.SenderMac);
                if (arpWatch.Observe(a) is { } alert) { alerts.TryAdd(alert.Ip, alert); Status?.Invoke("⚠ " + alert.Text); }
            };
            listener.NeighborHeard += n => heardNeighbors[n.SourceMac] = n;
            listener.Status += m => Status?.Invoke(m);
            if (!listener.Start()) Status?.Invoke("Scanning without listening.");
        }

        var queue = Channel.CreateBounded<uint>(new BoundedChannelOptions(agents * 4) { SingleWriter = true });
        var producer = Task.Run(async () =>
        {
            try
            {
                foreach (var ip in Interleave(ranges))
                {
                    await _pause.WaitAsync(ct);
                    await queue.Writer.WriteAsync(ip, ct);
                }
            }
            finally { queue.Writer.TryComplete(); }
        }, ct);

        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
        var reporter = Task.Run(async () =>
        {
            try { while (await timer.WaitForNextTickAsync(ct)) Report(total, sw); } catch (OperationCanceledException) { }
        }, CancellationToken.None);

        var workers = Enumerable.Range(0, agents).Select(_ => Task.Run(async () =>
        {
            await foreach (var ip in queue.Reader.ReadAllAsync(ct))
            {
                await _pause.WaitAsync(ct);
                Interlocked.Increment(ref _active);
                try
                {
                    var h = await ScanHostAsync(ip, ctx, ct);
                    if (h.IsAlive) { Interlocked.Increment(ref _alive); ctx.Alive.Add(h); }
                    HostCompleted?.Invoke(h);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    Debug.WriteLine($"{IpUtil.ToText(ip)}: {ex}");
                    HostCompleted?.Invoke(new HostResult { IpValue = ip, Status = HostStatus.Dead, Subnet = ctx.LabelFor(ip), ScannedAt = DateTime.Now });
                }
                finally
                {
                    Interlocked.Decrement(ref _active);
                    Interlocked.Increment(ref _done);
                }
            }
        }, ct)).ToArray();

        bool cancelled = false;
        try { await Task.WhenAll(workers.Append(producer)); }
        catch (OperationCanceledException) { cancelled = true; }
        timer.Dispose();
        await reporter;
        Report(total, sw);
        if (listener is { IsRunning: true })
        {
            Status?.Invoke("Collecting what was heard on the wire…");
            await listener.StopAsync();
            if (!cancelled) AttachHeard(ctx, heardArp, heardNeighbors, alerts);
        }
        if (!cancelled) CheckGatewayMacs(ctx);
        if (!cancelled) AttachIpv6(ctx, await ipv6Task);
        if (!cancelled && o.SwitchPorts) await LocateAsync(ctx, ct);
        return new ScanSummary(Interlocked.Read(ref _done), _alive, sw.Elapsed, cancelled);
    }

    /// <summary>Raised when hosts already reported get new facts (their switch port), so views can refresh.</summary>
    public event Action<IReadOnlyList<HostResult>>? HostsUpdated;
    /// <summary>Plain-language status for after-scan steps.</summary>
    public event Action<string>? Status;

    /// <summary>Gives each device the IPv6 addresses Windows has seen for its MAC.</summary>
    private void AttachIpv6(Context c, List<NeighborEntry> v6)
    {
        if (v6.Count == 0) return;
        var byMac = v6.GroupBy(n => n.Mac!.Value).ToDictionary(g => g.Key, g => g.Select(n => n.Address.ToString()).Distinct().ToList());
        var updated = new List<HostResult>();
        foreach (var h in c.Alive)
            if (h.MacValue is ulong m && byMac.TryGetValue(m, out var addrs)) { h.Ipv6 = addrs; updated.Add(h); }
        if (updated.Count > 0) HostsUpdated?.Invoke(updated);
    }

    /// <summary>Fills in MACs from ARP heard on the wire, and adds what LLDP/CDP announcements said about each device.</summary>
    private void AttachHeard(Context c, IDictionary<uint, ulong> arp, IDictionary<ulong, NeighborAnnouncement> neighbors, IDictionary<uint, ArpAlert> alerts)
    {
        var updated = new HashSet<HostResult>();
        foreach (var h in c.Alive)
        {
            if (alerts.TryGetValue(h.IpValue, out var alert)) { h.IpConflict = alert.Text; updated.Add(h); }
            if (arp.TryGetValue(h.IpValue, out var mac))
            {
                if (h.MacValue == null) { h.MacValue = mac; h.MacSource = "Heard (ARP)"; Identify(h); updated.Add(h); }
                if (!h.FoundBy.Contains("Heard")) { h.FoundBy.Add("Heard"); updated.Add(h); }
            }
            var n = (h.MacValue is ulong m && neighbors.TryGetValue(m, out var byMac) ? byMac : null)
                ?? neighbors.Values.FirstOrDefault(x => x.ManagementAddresses.Any(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && IpUtil.TryParse(a.ToString(), out var ip) && ip == h.IpValue));
            if (n != null && !h.Discovery.Any(d => d.Source == n.Protocol))
            {
                h.Discovery.Add(new DiscoveryInfo(n.Protocol, n.DeviceName, n.Platform, n.Manufacturer, n.Software, n.Serial,
                    NeighborKind(n.Capabilities), n.PortId is { Length: > 0 } port ? $"announced from port {port}" + (n.Vlan is int v ? $", VLAN {v}" : "") + (n.TagVlans.Count > 0 ? $", tagged VLAN {string.Join(" / ", n.TagVlans)}" : "") : null));
                Identify(h);
                updated.Add(h);
            }
        }
        int extra = arp.Keys.Count(ip => c.InTargets(ip) && !c.Alive.Any(h => h.IpValue == ip));
        Status?.Invoke($"Heard {arp.Count} address(es) and {neighbors.Count} LLDP/CDP announcement(s)" + (extra > 0 ? $"; {extra} heard device(s) didn't answer the scan." : "."));
        if (updated.Count > 0) HostsUpdated?.Invoke(updated.ToList());
    }

    /// <summary>Flags a router whose MAC changed while the scan ran: a failover, or something answering as the router.</summary>
    private void CheckGatewayMacs(Context c)
    {
        var now = Arp.ReadCache();
        var updated = new List<HostResult>();
        foreach (var gw in c.Gateways)
        {
            if (!c.ArpCache.TryGetValue(gw, out var before) || !now.TryGetValue(gw, out var after) || before == after || !MacAddress.IsUsable(after)) continue;
            var text = new ArpAlert(ArpAlertKind.GatewayClaimed, gw, before, after, DateTime.Now).Text;
            Status?.Invoke("⚠ " + text);
            foreach (var h in c.Alive.Where(h => h.IpValue == gw && h.IpConflict == null)) { h.IpConflict = text; updated.Add(h); }
        }
        if (updated.Count > 0) HostsUpdated?.Invoke(updated);
    }

    private static string? NeighborKind(IReadOnlyList<string> caps) =>
        caps.Any(x => x.Contains("phone", StringComparison.OrdinalIgnoreCase)) ? "phone"
        : caps.Any(x => x.Contains("router", StringComparison.OrdinalIgnoreCase)) ? "router"
        : caps.Any(x => x.Contains("bridge", StringComparison.OrdinalIgnoreCase) || x.Contains("switch", StringComparison.OrdinalIgnoreCase) || x.Contains("access point", StringComparison.OrdinalIgnoreCase) || x.Contains("wlan", StringComparison.OrdinalIgnoreCase)) ? "network"
        : null;

    private static readonly HashSet<DeviceType> MaybeSwitch = [DeviceType.NetworkEquipment, DeviceType.Router, DeviceType.Firewall, DeviceType.Unknown];

    /// <summary>Reads the MAC tables of every switch that answered SNMP and puts each device on its switch port.</summary>
    private async Task LocateAsync(Context c, CancellationToken ct)
    {
        var switches = c.Alive.Where(h => h.SnmpCredential != null && MaybeSwitch.Contains(h.DeviceType)).ToList();
        if (switches.Count == 0) return;
        Status?.Invoke($"Reading the MAC tables of {switches.Count} possible switch(es)…");
        using var gate = new SemaphoreSlim(8);
        var tables = await Task.WhenAll(switches.Select(async s =>
        {
            await gate.WaitAsync(ct);
            try
            {
                return await SwitchTables.ReadAsync(s.IpValue, s.SnmpCredential!, string.IsNullOrEmpty(s.Name) ? s.Ip : s.Name,
                    Math.Max(1500, c.O.ProbeTimeoutMs), ct, DeviceDatabase.Enterprise(s.Snmp?.ObjectId));
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { Debug.WriteLine($"{s.Ip} switch table: {ex.Message}"); return null; }
            finally { gate.Release(); }
        }));
        var found = tables.OfType<SwitchTable>().ToList();
        if (found.Count == 0) { Status?.Invoke("No switch shared its MAC table over SNMP, so switch ports aren't shown."); return; }
        var where = SwitchTables.Locate(found);
        var updated = new List<HostResult>();
        foreach (var h in c.Alive)
            if (h.MacValue is ulong mac && where.TryGetValue(mac, out var loc) && loc.SwitchIp != h.IpValue) { h.Location = loc; updated.Add(h); }
        Status?.Invoke($"Switch ports: {updated.Count} device(s) placed using {found.Count} switch table(s).");
        if (updated.Count > 0) HostsUpdated?.Invoke(updated);
    }

    private void Report(long total, Stopwatch sw)
    {
        long done = Interlocked.Read(ref _done);
        double rate = sw.Elapsed.TotalSeconds > 0.2 ? done / sw.Elapsed.TotalSeconds : 0;
        Progress?.Invoke(new ScanProgress(done, total, _alive, _active, rate, sw.Elapsed));
    }

    /// <summary>Deals addresses one at a time from each range in turn, so every subnet makes progress together.</summary>
    public static IEnumerable<uint> Interleave(List<IpRange> ranges)
    {
        var cursors = ranges.Select(r => (long)r.Start).ToArray();
        bool any = true;
        while (any)
        {
            any = false;
            for (int i = 0; i < ranges.Count; i++)
            {
                if (cursors[i] > ranges[i].End) continue;
                any = true;
                yield return (uint)cursors[i]++;
            }
        }
    }

    // ── One host ──────────────────────────────────────────────────────────────

    private sealed class Context(ScanOptions o, List<LocalNetwork> locals, Dictionary<uint, ulong> arpCache, ParsedTargets targets, ScanSource source)
    {
        public readonly ScanOptions O = o;
        public readonly List<LocalNetwork> Locals = locals;
        public readonly ScanSource Source = source;
        /// <summary>The directly attached network this address is on, as seen from the plan's adapter (any adapter when automatic).</summary>
        public LocalNetwork? LocalFor(uint ip) =>
            Source.IsAutomatic ? Locals.FirstOrDefault(n => n.Contains(ip)) : Source.Networks.FirstOrDefault(n => n.Contains(ip));
        public readonly HashSet<uint> LocalIps = locals.Select(l => l.Address).ToHashSet();
        public readonly HashSet<uint> Gateways = locals.Where(l => l.Gateway != 0).Select(l => l.Gateway).ToHashSet();
        public readonly Dictionary<uint, ulong> ArpCache = arpCache;
        public readonly List<int> Ports = PortScanner.ParsePorts(o.Ports, out _);
        public readonly List<int> DiscoveryPorts = PortScanner.ParsePorts(o.TcpDiscoveryPorts, out _);
        public readonly List<SnmpCredential> SnmpCredentials = o.SnmpCredentials();
        /// <summary>The SNMP credential that worked last: most networks use one, so it's tried first.</summary>
        public volatile SnmpCredential? LastSnmp;
        public readonly System.Collections.Concurrent.ConcurrentBag<HostResult> Alive = [];
        public DiscoveryListener? Discovery;
        public HttpClient? ProbeHttp;
        public Task<Dictionary<uint, string>> DnsCache = Task.FromResult(new Dictionary<uint, string>());
        public WebProbe? Web;
        public SemaphoreSlim PingGate = new(96), ArpGate = new(96);
        public Ssdp? Ssdp;
        private readonly List<TargetSpec> _specs = targets.Specs;
        public bool InTargets(uint ip) => _specs.Any(s => s.Ranges.Any(r => r.Contains(ip)));
        public string LabelFor(uint ip)
        {
            foreach (var s in _specs) if (s.Ranges.Any(r => r.Contains(ip))) return s.Label;
            return "";
        }
    }

    // Port knowledge comes from the engine's port lists; what to do with it is decided here.
    private static readonly HashSet<int> RetryPorts = PortLists.Retry.Numbers().ToHashSet();

    private static async Task<T> Gated<T>(SemaphoreSlim gate, Func<Task<T>> work, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try { return await work(); } finally { gate.Release(); }
    }

    private static readonly HashSet<int> HttpPorts = PortLists.WebPages.Numbers().ToHashSet();
    private static readonly HashSet<int> HttpsPorts = PortLists.SecureWebPages.Numbers().ToHashSet();

    /// <summary>Up to three more pings with a longer wait (2 s each), stopping at the first reply; null when none come back.</summary>
    private static async Task<PingResult?> SecondChancePingAsync(uint ip, CancellationToken ct, uint src)
    {
        const int Tries = 3, WaitMs = 2000;
        for (int i = 1; i <= Tries && !ct.IsCancellationRequested; i++)
        {
            var r = await Pinger.PingAsync(ip, 1, WaitMs, ct, src);
            if (r.Received > 0) return r with { Sent = i };
        }
        return null;
    }

    private static async Task<HostResult> ScanHostAsync(uint ip, Context c, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var o = c.O;
        var h = new HostResult { IpValue = ip, Subnet = c.LabelFor(ip), ScannedAt = DateTime.Now, Status = HostStatus.Dead };
        var local = c.LocalFor(ip);
        uint src = c.Source.AddressFor(ip);
        h.IsThisPc = c.LocalIps.Contains(ip);
        h.IsGateway = c.Gateways.Contains(ip);

        // 1) Discovery: all methods at once
        var pingTask = o.PingCount > 0 ? Gated(c.PingGate, () => Pinger.PingAsync(ip, o.PingCount, o.PingTimeoutMs, ct, src), ct) : Task.FromResult(new PingResult(0, 0, null, null, null, null));
        var tcpTask = o.UseTcpDiscovery && c.DiscoveryPorts.Count > 0
            ? PortScanner.ScanAsync(ip, c.DiscoveryPorts, Math.Min(o.PortTimeoutMs, 900), c.DiscoveryPorts.Count, ct, src)
            : Task.FromResult((new List<int>(), new List<int>(), new List<int>()));
        await pingTask;

        // ARP: the ping (and TCP probes) made Windows resolve the address, so just read the neighbor table.
        // Only when the table can't say for sure do we fall back to a blocking ARP request.
        ulong? arpMac = null;
        if (o.UseArp && local != null && !h.IsThisPc)
        {
            var (state, nmac) = Arp.GetNeighbor(ip, local.InterfaceIndex);
            if (state is Arp.NeighborState.Reachable or Arp.NeighborState.Permanent && nmac != null) arpMac = nmac;
            else if (state is Arp.NeighborState.Stale or Arp.NeighborState.Probe or Arp.NeighborState.Delay or Arp.NeighborState.Missing || o.PingCount == 0)
                arpMac = await Gated(c.ArpGate, () => Arp.ResolveAsync(ip, ct, local.Address), ct);
        }
        await tcpTask;

        var ping = pingTask.Result;
        var (tcpOpen, tcpClosed, _) = tcpTask.Result;
        h.PingsSent = ping.Sent; h.PingsReceived = ping.Received; h.PingMs = ping.AvgMs; h.Ttl = ping.Ttl;
        if (ping.Received > 0) h.FoundBy.Add("Ping");
        if (arpMac != null) h.FoundBy.Add("ARP");
        if (tcpOpen.Count > 0 || tcpClosed.Count > 0) h.FoundBy.Add("TCP");
        if (h.IsThisPc) h.FoundBy.Add("This PC");

        bool alive = h.FoundBy.Count > 0;
        if (!alive && !o.TreatAllAsAlive)
        {
            h.ScanMs = (int)sw.ElapsedMilliseconds;
            return h;
        }
        h.Status = alive ? HostStatus.Alive : HostStatus.Dead;
        if (!alive) h.FoundBy.Add("Assumed");

        // MAC
        if (h.IsThisPc && local != null && local.Mac != 0) { h.MacValue = local.Mac; h.MacSource = "This PC"; }
        else if (arpMac != null) { h.MacValue = arpMac; h.MacSource = "ARP"; }
        else if (local != null && c.ArpCache.TryGetValue(ip, out var cached)) { h.MacValue = cached; h.MacSource = "ARP cache"; }

        // 2) Identification: all at once
        var scanList = o.DeviceDiscovery ? c.Ports.Union(DeviceProbes.Ports) : c.Ports;
        var portsTask = o.ScanPorts && c.Ports.Count > 0
            ? PortScanner.ScanAsync(ip, scanList.Except(tcpOpen).Except(tcpClosed).ToList(), o.PortTimeoutMs, o.PortParallelPerHost, ct, src)
            : Task.FromResult((new List<int>(), new List<int>(), new List<int>()));
        var dnsTask = o.ResolveDns ? ReverseDnsAsync(ip, o.DnsTimeoutMs, ct) : Task.FromResult<string?>(null);
        var nbTask = o.NetBios ? NetBios.QueryAsync(ip, o.ProbeTimeoutMs, ct) : Task.FromResult<NetBiosInfo?>(null);
        var mdnsTask = o.Mdns ? Mdns.ReverseLookupAsync(ip, o.ProbeTimeoutMs, ct) : Task.FromResult<string?>(null);
        var snmpTask = o.Snmp && c.SnmpCredentials.Count > 0 ? Snmp.GetSystemAsync(ip, c.SnmpCredentials, o.ProbeTimeoutMs, ct, c.LastSnmp) : Task.FromResult<(SnmpInfo, SnmpCredential)?>(null);
        var ssdpTask = c.Ssdp?.UnicastSearchAsync(ip, o.ProbeTimeoutMs, ct) ?? Task.CompletedTask;
        // Found another way but quiet to the first ping: phones and TVs on Wi-Fi doze and answer late, or drop the first
        // one. Give them a second chance alongside the port scan, so it adds no time unless they are the last to finish.
        var lateTask = alive && o.PingCount > 0 && ping.Received == 0 && !h.IsThisPc
            ? Gated(c.PingGate, () => SecondChancePingAsync(ip, ct, src), ct) : Task.FromResult<PingResult?>(null);
        await Task.WhenAll(portsTask, dnsTask, nbTask, mdnsTask, snmpTask, ssdpTask, lateTask);
        if (lateTask.Result is { Received: > 0 } late)
        {
            h.PingsSent += late.Sent; h.PingsReceived += late.Received; h.PingMs = late.AvgMs; h.Ttl = late.Ttl;
            h.FoundBy.Insert(0, "Ping");
        }

        var (open, _, filtered) = portsTask.Result;
        // Routers and printers with flood protection silently drop part of a burst of connections. If this host's
        // network stack is clearly answering (some port open or refused), ask again, gently, about the ports that
        // got no answer, so nothing that is really open is missed. Hosts that drop everything are not retried.
        bool responsive = open.Count > 0 || tcpOpen.Count > 0 || tcpClosed.Count > 0;
        var retry = responsive && filtered.Count <= 64 ? filtered : filtered.Where(RetryPorts.Contains).ToList();
        if (retry.Count > 0 && (responsive || h.FoundBy.Contains("Ping")))
        {
            var (open2, _, _) = await PortScanner.ScanAsync(ip, retry, Math.Max(o.PortTimeoutMs, 1000), 4, ct, src);
            open = open.Concat(open2).ToList();
            filtered = filtered.Except(open2).ToList();
        }
        h.OpenPorts = open.Concat(tcpOpen.Where(c.Ports.Contains)).Distinct().Order().ToList();
        if (o.ReportFilteredPorts) h.FilteredPorts = filtered;
        // Discovery ports that answered are worth showing even if they weren't in the port list.
        foreach (var p in tcpOpen) if (!h.OpenPorts.Contains(p)) h.OpenPorts.Add(p);
        h.OpenPorts.Sort();

        h.DnsName = dnsTask.Result;
        if (h.DnsName == null && !h.IsThisPc && (await c.DnsCache).TryGetValue(ip, out var cachedName)) { h.DnsName = cachedName; h.DnsSource = "DNS cache"; }
        if (nbTask.Result is { } nb)
        {
            h.NetBiosName = nb.ComputerName; h.Workgroup = nb.Workgroup; h.LoggedOnUser = nb.User;
            if (h.MacValue == null && nb.Mac is ulong nbMac) { h.MacValue = nbMac; h.MacSource = "NetBIOS"; }
        }
        h.MdnsName = mdnsTask.Result;
        if (snmpTask.Result is var (snmpInfo, snmpCred))
        {
            h.Snmp = snmpInfo; h.SnmpCredential = snmpCred; h.SnmpAccess = snmpCred.Describe();
            c.LastSnmp = snmpCred;
        }
        h.SnmpIdentity = DeviceDatabase.Shared.Identify(h.Snmp?.ObjectId, h.Snmp?.Description);

        // 3) Services that need open ports
        var more = new List<Task>();
        // Printers and copiers of every brand: model, serial, page count and supply levels from the standard Printer MIB.
        if (h.SnmpCredential is { } pc && (h.SnmpIdentity?.Type == DeviceType.Printer || h.OpenPorts.Contains(9100) || h.OpenPorts.Contains(631)))
            more.Add(PrinterMib.ReadAsync(ip, pc, Math.Max(1500, o.ProbeTimeoutMs), ct).ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully) h.Printer = t.Result;
            }, TaskScheduler.Default));
        if (c.Web != null)
        {
            var webPorts = h.OpenPorts.Where(p => HttpPorts.Contains(p)).Take(2).Select(p => (p, false))
                .Concat(h.OpenPorts.Where(p => HttpsPorts.Contains(p)).Take(2).Select(p => (p, true))).ToList();
            var webTasks = webPorts.Select(w => c.Web.ProbeAsync(ip, w.p, w.Item2, ct)).ToList();
            more.Add(Task.WhenAll(webTasks).ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully) h.Web = t.Result.Where(w => w != null).Select(w => w!).ToList();
            }, TaskScheduler.Default));
        }
        if (o.Banners)
        {
            var bannerPorts = h.OpenPorts.Where(Banners.Ports.Contains).Take(4).ToList();
            var bannerTasks = bannerPorts.Select(p => Banners.GrabAsync(ip, p, Math.Max(1500, o.ProbeTimeoutMs), ct)).ToList();
            more.Add(Task.WhenAll(bannerTasks).ContinueWith(t =>
            {
                if (!t.IsCompletedSuccessfully) return;
                var d = new SortedDictionary<int, string>();
                for (int i = 0; i < bannerPorts.Count; i++) if (t.Result[i] is { } b) d[bannerPorts[i]] = b;
                h.Banners = d;
            }, TaskScheduler.Default));
        }
        if (o.Shares && h.OpenPorts.Contains(445) && !h.IsThisPc)
            more.Add(SmbShares.ListAsync(ip, o.HiddenShares, Math.Max(2000, o.ProbeTimeoutMs * 2), ct).ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully) h.Shares = t.Result;
            }, TaskScheduler.Default));
        if (c.ProbeHttp != null && !h.IsThisPc)
        {
            c.Discovery?.AskDirect(ip);
            more.Add(DeviceProbes.ProbeAsync(ip, h.OpenPorts, c.ProbeHttp, o.ProbeTimeoutMs, ct).ContinueWith(t =>
            {
                // Identity only: a UPS's battery and power state are live readings, which belong in IT.Show, not a scan.
                if (t.IsCompletedSuccessfully) lock (h.Discovery) h.Discovery.AddRange(t.Result.Select(d => d.Source == "NUT" ? d with { Detail = null } : d));
            }, TaskScheduler.Default));
        }
        if (c.Ssdp != null)
            more.Add(c.Ssdp.DescribeAsync(ip, ct).ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully) h.Upnp = t.Result;
            }, TaskScheduler.Default));
        await Task.WhenAll(more);
        ct.ThrowIfCancellationRequested();

        if (h.IsThisPc)
        {
            h.NetBiosName ??= Environment.MachineName;
            h.LoggedOnUser ??= $"{Environment.UserDomainName}\\{Environment.UserName}";
            if (h.Workgroup == null)
                try { h.Workgroup = System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().DomainName is { Length: > 0 } dn ? dn : null; } catch { }
        }

        // What the device announced through network-wide discovery while we were busy with it.
        if (c.Discovery != null)
            foreach (var d in c.Discovery.For(ip))
                if (!h.Discovery.Any(x => x.Source == d.Source)) h.Discovery.Add(d);

        // 4) Vendor + device type
        Identify(h);

        // 5) Smart second pass: now that we have an idea what this is, try the ports that kind of device usually has.
        if (o.SmartSecondPass && o.ScanPorts && h.IsAlive && !h.IsThisPc)
        {
            var likely = DeviceDatabase.Shared.LikelyPorts(h.SnmpIdentity?.FamilyId, h.DeviceType)
                .Where(p => !c.Ports.Contains(p) && !c.DiscoveryPorts.Contains(p)).Take(24).ToList();
            if (likely.Count > 0)
            {
                var (open2, _, _) = await PortScanner.ScanAsync(ip, likely, o.PortTimeoutMs, o.PortParallelPerHost, ct, src);
                if (open2.Count > 0)
                {
                    h.SecondPassPorts = open2.Order().ToList();
                    h.OpenPorts = h.OpenPorts.Concat(open2).Distinct().Order().ToList();
                    // Read what the new ports say, as for the first pass: web pages (if none came back yet) and greetings.
                    var extra = new List<Task>();
                    if (c.Web != null && h.Web.Count == 0)
                    {
                        var webPorts = open2.Where(HttpPorts.Contains).Take(2).Select(p => (p, false))
                            .Concat(open2.Where(HttpsPorts.Contains).Take(2).Select(p => (p, true))).ToList();
                        if (webPorts.Count > 0)
                            extra.Add(Task.WhenAll(webPorts.Select(w => c.Web.ProbeAsync(ip, w.p, w.Item2, ct))).ContinueWith(t =>
                            {
                                if (t.IsCompletedSuccessfully) h.Web = t.Result.Where(w => w != null).Select(w => w!).ToList();
                            }, TaskScheduler.Default));
                    }
                    if (o.Banners)
                    {
                        var bannerPorts = open2.Where(p => Banners.Ports.Contains(p) && !h.Banners.ContainsKey(p)).Take(4).ToList();
                        if (bannerPorts.Count > 0)
                            extra.Add(Task.WhenAll(bannerPorts.Select(p => Banners.GrabAsync(ip, p, Math.Max(1500, o.ProbeTimeoutMs), ct))).ContinueWith(t =>
                            {
                                if (!t.IsCompletedSuccessfully) return;
                                var d = new SortedDictionary<int, string>(h.Banners);
                                for (int i = 0; i < bannerPorts.Count; i++) if (t.Result[i] is { } b) d[bannerPorts[i]] = b;
                                h.Banners = d;
                            }, TaskScheduler.Default));
                    }
                    await Task.WhenAll(extra);
                    Identify(h);
                }
            }
        }
        h.ScanMs = (int)sw.ElapsedMilliseconds;
        return h;
    }

    /// <summary>Looks up the MAC maker and works out the device type from everything known about the host.</summary>
    public static void Identify(HostResult h)
    {
        OuiInfo? oui = null;
        h.MacVendor = null;
        if (h.MacValue is ulong mac)
        {
            oui = OuiDatabase.Shared.Lookup(mac);
            h.RandomizedMac = MacAddress.IsLocallyAdministered(mac) && oui?.Block != OuiBlock.Cid;
            if (oui != null) { h.Vendor = oui.Vendor; h.VendorShort = oui.ShortName; h.VendorCountry = oui.Country; }
            else if (h.RandomizedMac) h.Vendor = "Private address (randomized by the device)";
        }
        var reportedOs = h.OsGuess;
        HostClassifier.Classify(h, oui);
        UseDeviceMaker(h);
        if (!h.IsThisPc && !string.IsNullOrEmpty(reportedOs) && string.IsNullOrEmpty(h.OsGuess)) h.OsGuess = reportedOs;
    }

    /// <summary>
    /// The device's own SNMP answer names its maker more reliably than the MAC block: many printers, cameras and appliances
    /// use network modules made by someone else. When the two disagree, the device's maker is shown and the MAC block's
    /// maker is kept as <see cref="HostResult.MacVendor"/>.
    /// </summary>
    public static void UseDeviceMaker(HostResult h)
    {
        if (h.IsThisPc || h.SnmpIdentity?.Brand is not { Length: > 0 } brand) return;
        if (h.Vendor is { Length: > 0 } v && SameMaker(v, brand)) return;
        if (h.Vendor is { Length: > 0 } macVendor && !h.RandomizedMac) h.MacVendor = macVendor;
        h.Vendor = brand; h.VendorShort = brand; h.VendorCountry = null;
    }

    /// <summary>Short brand names and the registered names they go by.</summary>
    private static readonly Dictionary<string, string[]> MakerAliases = new()
    {
        ["hp"] = ["hewlett"], ["hpe"] = ["hewlett"], ["apc"] = ["americanpowerconversion", "schneider"],
        ["schneider"] = ["americanpowerconversion"], ["supermicro"] = ["supermicro"], ["hikvision"] = ["hikvision"],
        ["dahua"] = ["dahua"], ["lexmark"] = ["lexmark"], ["konicaminolta"] = ["konica"], ["fujifilm"] = ["fuji"],
    };

    /// <summary>
    /// "Brother Industries, LTD." and "Brother" are the same maker, and so are "Hewlett Packard" and "HP / HPE":
    /// compare letters only, either way round, each part of a "A / B" brand, and the short-name aliases.
    /// </summary>
    public static bool SameMaker(string registered, string brand)
    {
        static string Letters(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        var reg = Letters(registered);
        if (reg.Length == 0) return false;
        foreach (var part in brand.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var b = Letters(part);
            if (b.Length == 0) continue;
            if (reg.Contains(b) || b.Contains(reg)) return true;
            var first = Letters(new string(part.TakeWhile(c => c != ' ' && c != ',').ToArray()));
            if (first.Length >= 3 && reg.StartsWith(first)) return true;
            if (MakerAliases.TryGetValue(b, out var names) && names.Any(reg.StartsWith)) return true;
        }
        return false;
    }

    private static async Task<string?> ReverseDnsAsync(uint ip, int timeoutMs, CancellationToken ct)
    {
        try
        {
            var entry = await Dns.GetHostEntryAsync(IpUtil.ToText(ip), ct).WaitAsync(TimeSpan.FromMilliseconds(timeoutMs), ct);
            var name = entry.HostName;
            // Names that tools write into the hosts file for this PC (Docker Desktop adds host.docker.internal) are not its DNS name.
            return string.IsNullOrWhiteSpace(name) || name == IpUtil.ToText(ip) || IsHostsFileAlias(name) ? null : name;
        }
        catch (Exception) when (!ct.IsCancellationRequested) { return null; }
    }

    private static bool IsHostsFileAlias(string name) =>
        name.EndsWith(".docker.internal", StringComparison.OrdinalIgnoreCase) || name.Equals("localhost", StringComparison.OrdinalIgnoreCase);

    /// <summary>Re-scans a list of addresses (the "Rescan selected" command).</summary>
    public Task<ScanSummary> RescanAsync(IEnumerable<uint> ips, string label, ScanOptions o, CancellationToken ct)
    {
        var ranges = ips.Select(i => new IpRange(i, i)).ToList();
        var targets = new ParsedTargets([new TargetSpec(label, label, ranges)], []);
        return RunAsync(targets, o, ct);
    }
}

/// <summary>An async pause switch.</summary>
public sealed class PauseGate
{
    private volatile TaskCompletionSource? _tcs;
    public bool IsPaused => _tcs != null;
    public void Pause() { _tcs ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); }
    public void Resume() { Interlocked.Exchange(ref _tcs, null)?.TrySetResult(); }
    public Task WaitAsync(CancellationToken ct) => _tcs is { } t ? t.Task.WaitAsync(ct) : Task.CompletedTask;
}
