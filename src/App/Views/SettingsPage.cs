using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using MultiNetScanner.Services;
using MultiNetScanner.ViewModels;
using static MultiNetScanner.Views.PageKit;

namespace MultiNetScanner.Views;

/// <summary>Every scan option, the "Open with" commands, and app preferences. Changes save as you go.</summary>
public sealed class SettingsPage : UserControl
{
    private readonly ScanWorkspace _ws;
    /// <summary>The scan tab whose options are shown: each tab has its own.</summary>
    private ScanViewModel _vm => _ws.Current;
    private AppSettings Settings => AppSettings.Current;
    private ScanOptions O => _vm.Plan.Options;
    private bool _building;

    public SettingsPage(ScanWorkspace ws)
    {
        _ws = ws;
        Unloaded += (_, _) => Settings.Save();
    }

    public SettingsPage Refreshed()
    {
        _building = true;
        var col = Column(1000);
        col.Children.Add(Title("Settings"));
        col.Children.Add(Subtitle(_ws.HasManyTabs
            ? $"These scan options are for {_vm.Name}; each scan plan has its own. Open another plan's tab to change its options. Changes are saved straight away. Editing any scan option switches this plan's profile to Custom (now: {_vm.Profile})."
            : $"Changes are saved straight away. Editing any scan option switches the profile to Custom (now: {_vm.Profile})."));

        // ── Profile ──
        col.Children.Add(Card(Stack(
            Heading("Start from a profile"),
            Muted("Fast: the 5 most telling ports, short waits, no SNMP or share listing. Standard: 32 ports, every identity check. Deep: 141 ports, 3 pings each (shows packet loss), longer waits, filtered ports listed."),
            new Border { Height = 10 },
            Row(ProfileButton("Fast"), ProfileButton("Standard"), ProfileButton("Deep")))));

        // ── Speed ──
        int cores = Environment.ProcessorCount;
        col.Children.Add(Card(Stack(
            Heading("Speed"),
            Number("Scan agents", "How many addresses are worked on at the same time. More agents finish big ranges faster; the app still limits how many pings and ARP requests are in the air at once so busy Wi-Fi doesn't drop replies.",
                   () => O.Agents, v => { O.Agents = v; _vm.Agents = v; }, 1, 4096),
            Number("CPU cores to use", $"0 = all {cores} cores. Lower it to keep this PC responsive during very large scans.",
                   () => O.CpuCores, v => O.CpuCores = v, 0, cores),
            Number("Ping and ARP requests in flight", "Upper limit for discovery traffic. 96 is safe on Wi-Fi; wired networks can take 256.",
                   () => O.MaxPingsInFlight, v => { O.MaxPingsInFlight = v; O.MaxArpInFlight = v; }, 8, 1024))));

        // ── Discovery ──
        col.Children.Add(Card(Stack(
            Heading("Finding devices"),
            Number("Pings per address", "1 is fastest. 3 or more also measures packet loss.", () => O.PingCount, v => O.PingCount = v, 1, 10),
            Number("Ping timeout (ms)", null, () => O.PingTimeoutMs, v => O.PingTimeoutMs = v, 100, 10000),
            Check("Ask for MAC addresses (ARP)", "Finds devices on your own network even when they ignore ping, and gives the maker.", () => O.UseArp, v => O.UseArp = v),
            Check("Knock on common ports", "Finds devices with ping blocked across routers and VPNs.", () => O.UseTcpDiscovery, v => O.UseTcpDiscovery = v),
            Text("Ports to knock on", null, () => O.TcpDiscoveryPorts, v => O.TcpDiscoveryPorts = v),
            Check("Treat every address as live", "Scans ports on every address even if nothing answers. Much slower; for firewalled hosts.", () => O.TreatAllAsAlive, v => O.TreatAllAsAlive = v),
            Check("Skip network and broadcast addresses", "e.g. .0 and .255 in a /24.", () => O.SkipNetworkAndBroadcast, v => O.SkipNetworkAndBroadcast = v))));

        // ── Ports ──
        var portsBox = new TextBox { Text = O.Ports, AcceptsReturn = false, TextWrapping = TextWrapping.Wrap, MinHeight = 56, Margin = new Thickness(0, 4, 0, 6) };
        portsBox.TextChanged += (_, _) =>
        {
            if (_building) return;
            PortScanner.ParsePorts(portsBox.Text, out var error);
            if (error != null) { portsBox.ToolTip = error; return; }
            portsBox.ToolTip = null; O.Ports = portsBox.Text; Changed();
        };
        var presets = new WrapPanel();
        foreach (var p in PortLists.Presets)
        {
            var b = Button(p.Title, click: (_, _) => portsBox.Text = p.Ports);
            b.ToolTip = p.Hint; b.Margin = new Thickness(0, 0, 8, 6);
            presets.Children.Add(b);
        }
        col.Children.Add(Card(Stack(
            Heading("Ports"),
            Check("Scan ports", null, () => O.ScanPorts, v => O.ScanPorts = v),
            Label("Ports (commas and ranges, e.g. 22,80,443,8000-8100)"), portsBox, presets,
            Number("Port timeout (ms)", null, () => O.PortTimeoutMs, v => O.PortTimeoutMs = v, 100, 10000),
            Number("Ports at once per device", "Many routers and printers drop bursts; 8 is reliable.", () => O.PortParallelPerHost, v => O.PortParallelPerHost = v, 1, 256),
            Check("List filtered ports", "Ports that didn't answer at all (often a firewall).", () => O.ReportFilteredPorts, v => O.ReportFilteredPorts = v))));

        // ── Identification ──
        col.Children.Add(Card(Stack(
            Heading("Identifying devices"),
            Check("DNS names", null, () => O.ResolveDns, v => O.ResolveDns = v),
            Check("Windows names, workgroup and logged-on user (NetBIOS)", null, () => O.NetBios, v => O.NetBios = v),
            Check("Bonjour names (mDNS)", "Apple devices, printers, smart speakers.", () => O.Mdns, v => O.Mdns = v),
            Check("UPnP descriptions", "TVs, media players, routers, cameras: model names and makers.", () => O.Upnp, v => O.Upnp = v),
            Check("SNMP", "Printers, switches, UPSes, NAS: system name, description and location.", () => O.Snmp, v => O.Snmp = v),
            Text("SNMP community", null, () => O.SnmpCommunity, v => O.SnmpCommunity = v),
            Check("Web page titles, server and certificate", null, () => O.WebDetect, v => O.WebDetect = v),
            Check("Service greetings (SSH, FTP, mail, databases, VNC)", null, () => O.Banners, v => O.Banners = v),
            Check("Shared folders", null, () => O.Shares, v => O.Shares = v),
            Check("Include hidden shares (C$, ADMIN$)", null, () => O.HiddenShares, v => O.HiddenShares = v),
            Number("Probe timeout (ms)", null, () => O.ProbeTimeoutMs, v => O.ProbeTimeoutMs = v, 200, 15000),
            Number("DNS timeout (ms)", null, () => O.DnsTimeoutMs, v => O.DnsTimeoutMs = v, 200, 15000))));

        // ── Openers ──
        var openers = new ObservableCollection<Opener>(Settings.Openers);
        openers.CollectionChanged += (_, _) => Settings.Openers = openers.ToList();
        var grid = new DataGrid
        {
            ItemsSource = openers, AutoGenerateColumns = false, CanUserAddRows = true, CanUserDeleteRows = true, HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, MaxHeight = 380, Margin = new Thickness(0, 10, 0, 0), RowHeaderWidth = 0,
        };
        grid.Columns.Add(new DataGridTextColumn { Header = "Name", Binding = new System.Windows.Data.Binding(nameof(Opener.Name)), Width = 200 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Program or URL", Binding = new System.Windows.Data.Binding(nameof(Opener.Command)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "Arguments", Binding = new System.Windows.Data.Binding(nameof(Opener.Arguments)), Width = 150 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Only when ports open", Binding = new System.Windows.Data.Binding(nameof(Opener.RequiresPorts)), Width = 170 });
        grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Console", Binding = new System.Windows.Data.Binding(nameof(Opener.InTerminal)), Width = 70 });
        grid.RowEditEnding += (_, _) => Dispatcher.BeginInvoke(() => { Settings.Openers = openers.ToList(); Settings.Save(); });
        col.Children.Add(Card(Stack(
            Heading("Open with"),
            Muted("Commands offered when you select or right-click a device. Placeholders: {ip} {name} {mac} {port}. Add a row at the bottom; select a row and press Delete to remove it."),
            grid,
            new Border { Height = 10 },
            Row(Button("Restore the defaults", "", click: (_, _) => { Settings.Openers = Opener.Defaults(); Settings.Save(); Refreshed(); })))));

        // ── App ──
        col.Children.Add(Card(Stack(
            Heading("App"),
            Check("Remember devices and flag new ones", "Keeps a list of MAC addresses seen on your networks (stored only on this PC).",
                  () => Settings.TrackNewDevices, v => Settings.TrackNewDevices = v, isScanOption: false),
            Muted($"Settings and device history are stored in {AppSettings.Folder}"))));

        Content = Scroll(col);
        _building = false;
        return this;
    }

    private Button ProfileButton(string name)
    {
        var b = Button(name, primary: _vm.Profile == name, click: (_, _) => { _vm.Profile = name; Settings.Save(); Refreshed(); });
        return b;
    }

    private void Changed(bool isScanOption = true)
    {
        if (_building) return;
        if (isScanOption && _vm.Profile != "Custom") _vm.Profile = "Custom";
        Settings.Save();
    }

    private UIElement Check(string label, string? hint, Func<bool> get, Action<bool> set, bool isScanOption = true)
    {
        var cb = new CheckBox { Content = label, IsChecked = get(), Margin = new Thickness(0, 4, 0, hint == null ? 4 : 0) };
        cb.Click += (_, _) => { set(cb.IsChecked == true); Changed(isScanOption); };
        if (hint == null) return cb;
        var h = Muted(hint); h.Margin = new Thickness(28, 0, 0, 6); h.FontSize = 12;
        return Stack(cb, h);
    }

    private UIElement Number(string label, string? hint, Func<int> get, Action<int> set, int min, int max)
    {
        var box = new TextBox { Text = get().ToString(), Width = 110, HorizontalAlignment = HorizontalAlignment.Left };
        box.TextChanged += (_, _) =>
        {
            if (int.TryParse(box.Text, out int v) && v >= min && v <= max) { box.ToolTip = null; set(v); Changed(); }
            else box.ToolTip = $"Enter a number from {min} to {max}";
        };
        var p = Stack(Label(label), box);
        p.Margin = new Thickness(0, 4, 0, 8);
        if (hint != null) { var h = Muted(hint); h.FontSize = 12; h.Margin = new Thickness(0, 3, 0, 0); p.Children.Add(h); }
        return p;
    }

    private UIElement Text(string label, string? hint, Func<string> get, Action<string> set)
    {
        var box = new TextBox { Text = get(), MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Stretch };
        box.TextChanged += (_, _) => { set(box.Text); Changed(); };
        var p = Stack(Label(label), box);
        p.Margin = new Thickness(0, 4, 0, 8);
        if (hint != null) p.Children.Add(Muted(hint));
        return p;
    }
}
