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

        var ctx = new Context(o, LocalNetworks.Get(), Arp.ReadCache(), targets, source ?? ScanSource.Automatic)
        {
            PingGate = limits.PingGate,
            ArpGate = limits.ArpGate,
        };
        using var web = o.WebDetect ? new WebProbe(Math.Max(1500, o.ProbeTimeoutMs)) : null;
        using var ssdp = o.Upnp ? new Ssdp() : null;
        ssdp?.Start(ctx.Locals.Where(l => !l.IsVirtual));
        ctx.Web = web; ctx.Ssdp = ssdp;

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
                    if (h.IsAlive) Interlocked.Increment(ref _alive);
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
        return new ScanSummary(Interlocked.Read(ref _done), _alive, sw.Elapsed, cancelled);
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
        public WebProbe? Web;
        public SemaphoreSlim PingGate = new(96), ArpGate = new(96);
        public Ssdp? Ssdp;
        private readonly List<TargetSpec> _specs = targets.Specs;
        public string LabelFor(uint ip)
        {
            foreach (var s in _specs) if (s.Ranges.Any(r => r.Contains(ip))) return s.Label;
            return "";
        }
    }

    private static readonly HashSet<int> RetryPorts = [21, 22, 23, 53, 80, 443, 445, 631, 3389, 5000, 5900, 8080, 8443, 9100];

    private static async Task<T> Gated<T>(SemaphoreSlim gate, Func<Task<T>> work, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try { return await work(); } finally { gate.Release(); }
    }

    private static readonly int[] HttpPorts = [80, 81, 8000, 8008, 8080, 8081, 8888, 3000, 5000, 9000, 7547];
    private static readonly int[] HttpsPorts = [443, 8443, 4433, 5001, 10443];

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
        var portsTask = o.ScanPorts && c.Ports.Count > 0
            ? PortScanner.ScanAsync(ip, c.Ports.Except(tcpOpen).Except(tcpClosed).ToList(), o.PortTimeoutMs, o.PortParallelPerHost, ct, src)
            : Task.FromResult((new List<int>(), new List<int>(), new List<int>()));
        var dnsTask = o.ResolveDns ? ReverseDnsAsync(ip, o.DnsTimeoutMs, ct) : Task.FromResult<string?>(null);
        var nbTask = o.NetBios ? NetBios.QueryAsync(ip, o.ProbeTimeoutMs, ct) : Task.FromResult<NetBiosInfo?>(null);
        var mdnsTask = o.Mdns ? Mdns.ReverseLookupAsync(ip, o.ProbeTimeoutMs, ct) : Task.FromResult<string?>(null);
        var snmpTask = o.Snmp ? Snmp.GetSystemAsync(ip, o.SnmpCommunity, o.ProbeTimeoutMs, ct) : Task.FromResult<SnmpInfo?>(null);
        var ssdpTask = c.Ssdp?.UnicastSearchAsync(ip, o.ProbeTimeoutMs, ct) ?? Task.CompletedTask;
        await Task.WhenAll(portsTask, dnsTask, nbTask, mdnsTask, snmpTask, ssdpTask);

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
        if (nbTask.Result is { } nb)
        {
            h.NetBiosName = nb.ComputerName; h.Workgroup = nb.Workgroup; h.LoggedOnUser = nb.User;
            if (h.MacValue == null && nb.Mac is ulong nbMac) { h.MacValue = nbMac; h.MacSource = "NetBIOS"; }
        }
        h.MdnsName = mdnsTask.Result;
        h.Snmp = snmpTask.Result;
        h.SnmpIdentity = DeviceDatabase.Shared.Identify(h.Snmp?.ObjectId);

        // 3) Services that need open ports
        var more = new List<Task>();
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

        // 4) Vendor + device type
        Identify(h);
        h.ScanMs = (int)sw.ElapsedMilliseconds;
        return h;
    }

    /// <summary>Looks up the MAC maker and works out the device type from everything known about the host.</summary>
    public static void Identify(HostResult h)
    {
        OuiInfo? oui = null;
        if (h.MacValue is ulong mac)
        {
            oui = OuiDatabase.Shared.Lookup(mac);
            h.RandomizedMac = MacAddress.IsLocallyAdministered(mac) && oui?.Block != OuiBlock.Cid;
            if (oui != null) { h.Vendor = oui.Vendor; h.VendorShort = oui.ShortName; h.VendorCountry = oui.Country; }
            else if (h.RandomizedMac) h.Vendor = "Private address (randomized by the device)";
        }
        var reportedOs = h.OsGuess;
        DeviceClassifier.Classify(h, oui);
        if (!h.IsThisPc && !string.IsNullOrEmpty(reportedOs) && string.IsNullOrEmpty(h.OsGuess)) h.OsGuess = reportedOs;
    }

    private static async Task<string?> ReverseDnsAsync(uint ip, int timeoutMs, CancellationToken ct)
    {
        try
        {
            var entry = await Dns.GetHostEntryAsync(IpUtil.ToText(ip), ct).WaitAsync(TimeSpan.FromMilliseconds(timeoutMs), ct);
            var name = entry.HostName;
            return string.IsNullOrWhiteSpace(name) || name == IpUtil.ToText(ip) ? null : name;
        }
        catch (Exception) when (!ct.IsCancellationRequested) { return null; }
    }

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
