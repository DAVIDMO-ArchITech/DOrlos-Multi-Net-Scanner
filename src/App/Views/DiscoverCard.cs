using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using MultiNetScanner.Services;
using static MultiNetScanner.Views.PageKit;

namespace MultiNetScanner.Views;

/// <summary>
/// "Find devices": everything on this PC's own networks, without a full scan. Reads Windows' neighbor table, sends
/// ARP to every address (mass) or one address (targeted), listens to the adapters with Packet Monitor for ARP,
/// LLDP and CDP, and asks what it finds over SNMP so the device database can name the exact model.
/// </summary>
public sealed class DiscoverCard
{
    public sealed class Row : INotifyPropertyChanged
    {
        public required uint IpValue { get; init; }
        public string Ip => IpUtil.ToText(IpValue);
        private ulong? _mac; public ulong? MacValue { get => _mac; set { if (Set(ref _mac, value)) { On(nameof(Mac)); On(nameof(Maker)); } } }
        public string Mac => _mac is ulong m ? MacAddress.Format(m) : "";
        public string Maker => _mac is ulong m ? OuiDatabase.Shared.Lookup(m)?.ShortName ?? (MacAddress.IsLocallyAdministered(m) ? "(private MAC)" : "") : "";
        private string _how = ""; public string How { get => _how; set => Set(ref _how, value); }
        private string _name = ""; public string Name { get => _name; set => Set(ref _name, value); }
        private string _model = ""; public string Model { get => _model; set => Set(ref _model, value); }
        private string _type = ""; public string Type { get => _type; set => Set(ref _type, value); }
        private string _details = ""; public string Details { get => _details; set => Set(ref _details, value); }
        private DateTime _last = DateTime.Now; public DateTime LastHeard { get => _last; set => Set(ref _last, value); }
        public readonly HashSet<string> Methods = [];

        public void AddMethod(string m) { if (Methods.Add(m)) How = string.Join(" + ", Methods); LastHeard = DateTime.Now; }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void On(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        private bool Set<T>(ref T f, T v, [CallerMemberName] string? n = null)
        {
            if (EqualityComparer<T>.Default.Equals(f, v)) return false;
            f = v; On(n!); return true;
        }
    }

    private readonly ObservableCollection<Row> _rows = [];
    private readonly Dictionary<uint, Row> _byIp = [];
    private readonly TextBlock _status = Muted("");
    private readonly TextBox _oneIp = new() { Width = 160, Margin = new Thickness(0, 0, 8, 0) };
    private readonly CheckBox _showWindow = new() { Content = "Show the Packet Monitor window", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly Button _listen;
    private readonly PktMonListener _listener = new();
    private CancellationTokenSource? _work;
    private ArpWatch? _arpWatch;

    public UIElement View { get; }

    /// <param name="addToScan">Adds addresses to the current scan plan's targets and returns the plan's name.</param>
    public DiscoverCard(Func<IReadOnlyList<string>, string> addToScan)
    {
        _listen = Button("Listen", "\uE7F6", click: async (_, _) => await ToggleListenAsync());
        _listener.Status += s => Ui(() => _status.Text = s);
        _listener.ArpHeard += a => Ui(() => OnArp(a));
        _listener.NeighborHeard += n => Ui(() => OnNeighbor(n));
        Application.Current.Exit += (_, _) => { if (_listener.IsRunning) Task.Run(_listener.StopAsync).Wait(TimeSpan.FromSeconds(20)); };

        var grid = PageKit.Grid();
        grid.Columns.Add(Col("IP address", nameof(Row.Ip), 120));
        grid.Columns.Add(Col("MAC address", nameof(Row.Mac), 140));
        grid.Columns.Add(Col("Maker", nameof(Row.Maker), 170));
        grid.Columns.Add(Col("Name", nameof(Row.Name), 160));
        grid.Columns.Add(Col("Model", nameof(Row.Model), 220, star: true));
        grid.Columns.Add(Col("Type", nameof(Row.Type), 120));
        grid.Columns.Add(Col("Found by", nameof(Row.How), 170));
        var last = Col("Last heard", nameof(Row.LastHeard), 90); ((System.Windows.Data.Binding)last.Binding).StringFormat = "T";
        grid.Columns.Add(last);
        // Details (address conflicts, the switch port and VLAN, software) are often long, and a column for them was
        // squeezed to nothing at common window sizes. They get their own full-width line under the row instead.
        var details = new FrameworkElementFactory(typeof(TextBlock));
        details.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Row.Details)));
        details.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        details.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 0, 12, 8));
        details.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        var hideEmpty = new Style(typeof(TextBlock));
        hideEmpty.Triggers.Add(new Trigger { Property = TextBlock.TextProperty, Value = "", Setters = { new Setter(UIElement.VisibilityProperty, Visibility.Collapsed) } });
        details.SetValue(FrameworkElement.StyleProperty, hideEmpty);
        grid.RowDetailsTemplate = new DataTemplate { VisualTree = details };
        grid.RowDetailsVisibilityMode = DataGridRowDetailsVisibilityMode.Visible;
        grid.ItemsSource = _rows;
        grid.MinHeight = 220; grid.MaxHeight = 520; grid.Margin = new Thickness(0, 10, 0, 0);
        grid.SelectionChanged += (_, _) => { if (grid.SelectedItem is Row r) _oneIp.Text = r.Ip; };

        var live = Button("Live view", "\uE7B3", click: (_, _) =>
        {
            if (_listener.IsRunning) { _status.Text = "Stop listening first: Packet Monitor runs one capture at a time."; return; }
            if (!PktMonListener.OpenLiveView()) _status.Text = "Couldn't open Packet Monitor (it needs admin, and Windows 10 version 2004 or later).";
        });
        live.ToolTip = "Opens Packet Monitor's own live display of ARP, LLDP and CDP in a console window (admin).";
        _listen.ToolTip = "Listens on this PC's network adapters (wired and Wi-Fi) for ARP, LLDP and CDP with Windows' Packet Monitor. Needs admin: Windows asks once.";
        var add = Button("Add to scan", "\uE710", click: (_, _) =>
        {
            var pick = grid.SelectedItems.OfType<Row>().ToList();
            if (pick.Count == 0) pick = _rows.ToList();
            if (pick.Count == 0) { _status.Text = "Find some devices first."; return; }
            var plan = addToScan(pick.Select(r => r.Ip).ToList());
            _status.Text = $"Added {pick.Count} address(es) to the targets of “{plan}”. Run the scan for the full picture (ports, names, web pages).";
        });
        add.ToolTip = "Adds the selected devices (or all of them, when none are selected) to the current scan plan's targets.";
        var ask = Button("Ask", null, click: async (_, _) => await AskOneAsync());
        ask.VerticalAlignment = VerticalAlignment.Bottom;

        View = Card(Stack(
            Heading("Find devices on this network"),
            Muted("Finds what's on this PC's own networks without a full scan. The neighbor table and ARP find devices that ignore ping. Listening hears devices as they talk, and switches, phones and access points that announce themselves (LLDP/CDP). Identify asks each device over SNMP and names the exact model from the device database."),
            new Border { Height = 10 },
            Row(Button("Neighbor table", "\uE8F1", click: (_, _) => ReadNeighbors()),
                Button("ARP sweep", "\uE721", primary: true, click: async (_, _) => await SweepAsync()),
                _listen, live, _showWindow),
            new Border { Height = 8 },
            Row(Stack(Label("One address"), _oneIp), ask,
                Button("Identify with SNMP", "\uE9D9", click: async (_, _) => await IdentifyAsync()),
                add,
                Button("Clear", null, click: (_, _) => { _rows.Clear(); _byIp.Clear(); _arpWatch = null; _status.Text = ""; })),
            _status,
            grid));
    }

    private static void Ui(Action a) => Application.Current.Dispatcher.BeginInvoke(a);

    private Row Get(uint ip)
    {
        if (_byIp.TryGetValue(ip, out var r)) return r;
        r = new Row { IpValue = ip };
        _byIp[ip] = r;
        int i = 0;
        while (i < _rows.Count && _rows[i].IpValue < ip) i++;
        _rows.Insert(i, r);
        return r;
    }

    private static List<LocalNetwork> Networks() => LocalNetworks.Get().Where(l => !l.IsVirtual && l.Prefix is >= 16 and <= 30).ToList();

    private void ReadNeighbors()
    {
        int n = 0;
        foreach (var e in NeighborTable.Read().Where(e => !e.IsIPv6))
        {
            uint ip = IpUtil.ToUInt(e.Address);
            if (IpUtil.ToText(ip).EndsWith(".255") || (ip >> 28) == 14) continue; // broadcast / multicast
            var r = Get(ip);
            r.MacValue ??= e.Mac;
            r.AddMethod("Neighbor table");
            if (e.IsRouter) r.Type = "Router";
            n++;
        }
        int v6 = NeighborTable.Read().Count(e => e.IsIPv6);
        _status.Text = $"Windows' neighbor table lists {n} IPv4 device(s)" + (v6 > 0 ? $" and {v6} IPv6 address(es)" : "") + ". Nothing was sent on the network.";
    }

    private async Task SweepAsync()
    {
        var nets = Networks();
        if (nets.Count == 0) { _status.Text = "This PC isn't on a network that ARP can reach."; return; }
        _work?.Cancel();
        _work = new CancellationTokenSource();
        var ct = _work.Token;
        foreach (var net in nets)
        {
            uint mask = IpUtil.MaskFromPrefix(net.Prefix), first = (net.Address & mask) + 1, count = Math.Min(~mask - 1, 4094);
            var ips = Enumerable.Range(0, (int)count).Select(i => first + (uint)i).Where(ip => ip != net.Address).ToList();
            int found = 0;
            var progress = new Progress<int>(d => _status.Text = $"ARP sweep of {net.AdapterName} ({IpUtil.ToText(first - 1)}/{net.Prefix}): {d:N0} of {ips.Count:N0} asked, {found} answered…");
            await Arp.SweepAsync(ips, _ => net.Address, 128, (ip, mac) => Ui(() =>
            {
                found++;
                var r = Get(ip);
                r.MacValue = mac;
                r.AddMethod("ARP");
            }), progress, ct);
            if (ct.IsCancellationRequested) return;
            _status.Text = $"ARP sweep of {net.AdapterName} done: {found} device(s) answered.";
        }
    }

    private async Task AskOneAsync()
    {
        if (!IpUtil.TryParse(_oneIp.Text.Trim(), out uint ip)) { _status.Text = "Type an IP address to ask."; return; }
        var net = Networks().FirstOrDefault(n => n.Contains(ip));
        if (net is null) { _status.Text = $"{IpUtil.ToText(ip)} isn't on a network this PC is attached to, so ARP can't reach it. Identify with SNMP still can."; Get(ip); return; }
        _status.Text = $"Asking {IpUtil.ToText(ip)} for its MAC…";
        var mac = await Arp.ResolveAsync(ip, CancellationToken.None, net.Address);
        if (mac is ulong m) { var r = Get(ip); r.MacValue = m; r.AddMethod("ARP"); _status.Text = $"{IpUtil.ToText(ip)} answered: {MacAddress.Format(m)}."; }
        else _status.Text = $"{IpUtil.ToText(ip)} didn't answer ARP. Nothing is using that address right now (or it's off).";
    }

    private async Task IdentifyAsync()
    {
        var targets = _rows.ToList();
        if (targets.Count == 0) { _status.Text = "Find some devices first (neighbor table, ARP sweep or listening), or type one address and press Ask."; return; }
        var options = AppSettings.Current.Options;
        var creds = options.SnmpCredentials().Concat(AppSettings.Current.SnmpV3.Credentials()).ToList();
        var community = string.Join(", ", creds.Select(c => c.Describe()).Distinct());
        int answered = 0, named = 0, done = 0;
        using var gate = new SemaphoreSlim(32);
        await Task.WhenAll(targets.Select(async r =>
        {
            await gate.WaitAsync();
            try
            {
                var got = await Snmp.GetSystemAsync(r.IpValue, creds, 1500, CancellationToken.None);
                if (got is not var (info, _)) return;
                Interlocked.Increment(ref answered);
                var id = DeviceDatabase.Shared.Identify(info.ObjectId, info.Description);
                if (id is { Match: >= SnmpMatch.Family }) Interlocked.Increment(ref named);
                Ui(() =>
                {
                    r.AddMethod("SNMP");
                    if (!string.IsNullOrEmpty(info.Name)) r.Name = info.Name;
                    r.Model = id is { Match: >= SnmpMatch.Family } ? id.DisplayName : Short(info.Description) ?? id?.Brand ?? "";
                    if (id is { Type: not DeviceType.Unknown }) r.Type = DeviceTypes.Name(id.Type);
                    r.Details = string.Join(" · ", new[] { id?.Status is { } s ? $"Maker status: {s}" : null, Short(info.Description), info.ObjectId }.Where(x => !string.IsNullOrEmpty(x)));
                });
            }
            finally
            {
                int d = Interlocked.Increment(ref done);
                Ui(() => _status.Text = $"Asking over SNMP ({community}): {d} of {targets.Count}, {answered} answered…");
            }
        }));
        _status.Text = $"SNMP: {answered} of {targets.Count} device(s) answered; the device database named the model of {named}." +
                       (answered == 0 ? " Devices only answer when SNMP is on and they accept one of the communities or the v3 user in Settings." : "");
    }

    private static string? Short(string? s) => s is null ? null : s.Length > 90 ? s[..90] + "…" : s;

    private async Task ToggleListenAsync()
    {
        if (_listener.IsRunning)
        {
            _listen.IsEnabled = false;
            _status.Text = "Stopping (finishing the current round)…";
            await _listener.StopAsync();
            _listen.IsEnabled = true;
            SetListenText("Listen");
            return;
        }
        if (_listener.Start(roundSeconds: 15, showWindow: _showWindow.IsChecked == true))
        {
            SetListenText("Stop listening");
            _status.Text = "Listening on wired and Wi-Fi adapters. Devices appear every 15 seconds as they're heard; switches announce themselves every 30–60 seconds.";
        }
    }

    private void SetListenText(string text)
    {
        if (_listen.Content is StackPanel sp && sp.Children.OfType<TextBlock>().LastOrDefault() is { } tb) tb.Text = text;
        else _listen.Content = text;
    }

    private void OnArp(ArpSeen a)
    {
        if (a.SenderIp == 0 || !MacAddress.IsUsable(a.SenderMac))
        {
            if (a.Kind == ArpKind.Probe && MacAddress.IsUsable(a.SenderMac)) _status.Text = $"A device ({MacAddress.Format(a.SenderMac)}) is joining and checking {IpUtil.ToText(a.TargetIp)} is free.";
            return;
        }
        _arpWatch ??= new ArpWatch(LocalNetworks.Get().Where(l => l.Gateway != 0).Select(l => l.Gateway), Arp.ReadCache());
        var r = Get(a.SenderIp);
        if (_arpWatch.Observe(a) is { } alert)
        {
            r.Details = "⚠ " + alert.Text;
            _status.Text = "⚠ " + alert.Text;
            return; // keep the first owner's MAC in the row
        }
        r.MacValue = a.SenderMac;
        r.AddMethod(a.Kind == ArpKind.Announcement ? "Heard (announced itself)" : "Heard (ARP)");
        if (a.TagVlans.Count > 0 && (r.Details.Length == 0 || r.Details.StartsWith("Tagged VLAN"))) r.Details = TagText(a.TagVlans);
    }

    /// <summary>"Tagged VLAN 40", or "Tagged VLANs 100 / 40" for QinQ (outer tag first).</summary>
    private static string TagText(IReadOnlyList<int> tags) => (tags.Count == 1 ? "Tagged VLAN " : "Tagged VLANs ") + string.Join(" / ", tags);

    private void OnNeighbor(NeighborAnnouncement n)
    {
        var ip = n.ManagementAddresses.FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
        Row r;
        if (ip != null) r = Get(IpUtil.ToUInt(ip));
        else if (_rows.FirstOrDefault(x => x.MacValue == n.SourceMac) is { } byMac) r = byMac;
        else { _status.Text = $"{n.Protocol}: {n.DeviceName ?? n.ChassisId} announced itself without an IP address (port {n.PortId})."; return; }
        r.MacValue ??= n.SourceMac;
        r.AddMethod(n.Protocol);
        if (!string.IsNullOrEmpty(n.DeviceName)) r.Name = n.DeviceName;
        if (string.IsNullOrEmpty(r.Model) && (n.Platform ?? n.Manufacturer) is { } model) r.Model = n.Manufacturer is { } mk && n.Platform is { } p && !p.StartsWith(mk, StringComparison.OrdinalIgnoreCase) ? $"{mk} {p}" : model;
        if (string.IsNullOrEmpty(r.Type) && n.Capabilities.Count > 0)
            r.Type = n.Capabilities.Contains("Phone") ? "IP phone" : n.Capabilities.Contains("Access point") ? "Access point"
                   : n.Capabilities.Contains("Router") ? "Router" : n.Capabilities.Contains("Bridge") || n.Capabilities.Contains("Switch") ? "Switch" : "";
        r.Details = string.Join(" · ", new[]
        {
            n.PortId is { } port ? $"This PC is on its port {port}" + (n.PortDescription is { } pd ? $" ({pd})" : "") : null,
            n.Vlan is int v ? $"VLAN {v}" : null,
            n.TagVlans.Count > 0 ? TagText(n.TagVlans) : null,
            Short(n.Software),
        }.Where(x => x != null));
    }
}
