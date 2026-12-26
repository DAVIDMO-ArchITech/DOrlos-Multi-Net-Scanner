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
            Text("SNMP communities", "Separate several with commas; they're tried at the same time. Never saved into scan files.", () => O.SnmpCommunity, v => O.SnmpCommunity = v),
            SnmpV3Panel(),
            Check("Find each device's switch port", "After the scan, reads the MAC tables of switches that answered SNMP (read-only).", () => O.SwitchPorts, v => O.SwitchPorts = v),
            Check("Smart second pass", "Once a device is identified, also checks the ports that kind of device usually has.", () => O.SmartSecondPass, v => O.SmartSecondPass = v),
            Check("Device announcements (cameras, printers, TVs, MikroTik, Ubiquiti)", "Asks devices to describe themselves: ONVIF/WS-Discovery, AirPlay, Cast, Roku, IPP, MNDP and Ubiquiti discovery.", () => O.DeviceDiscovery, v => O.DeviceDiscovery = v),
            Check("Listen on the adapter during the scan", "Uses Windows Packet Monitor to hear ARP, LLDP and CDP while scanning. Windows asks for admin rights once per scan.", () => O.ListenDuringScan, v => O.ListenDuringScan = v),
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
            Check("Remember devices and flag new ones", "Off by default. Recognizes devices across scans by MAC, serial number and name, and flags new ones. Kept in one file on this PC.",
                  () => Settings.TrackNewDevices, v =>
                  {
                      if (v && !Settings.TrackNewDevices && MessageBox.Show(Window.GetWindow(this),
                              "Turning on device history creates a file:\n\n" +
                              $"File name:  {System.IO.Path.GetFileName(Services.SettingsStore.DeviceHistoryFile)}\n" +
                              "File type:  .json (plain JSON text)\n" +
                              $"Folder:  {System.IO.Path.GetDirectoryName(Services.SettingsStore.DeviceHistoryFile)}\n\n" +
                              "It keeps the MAC addresses, names and serial numbers of devices seen on your networks, only on this PC. Deleting it starts the history over. Turn it on?",
                              App.AppName, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) { Refreshed(); return; }
                      Settings.TrackNewDevices = v;
                  }, isScanOption: false),
            Check("Doorbell for new devices", "When a scan finds a device never seen before and the app is in the background, the taskbar button flashes and Windows chimes once.",
                  () => Settings.DoorbellNewDevices, v => Settings.DoorbellNewDevices = v, isScanOption: false),
            StoragePanel())));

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

    /// <summary>The SNMPv3 user: used by every scan plan, passwords encrypted for this Windows user.</summary>
    private UIElement SnmpV3Panel()
    {
        var v3 = Settings.SnmpV3;
        var user = new TextBox { Text = v3.User, Width = 220, Margin = new Thickness(0, 0, 12, 0) };
        var context = new TextBox { Text = v3.Context, Width = 140 };
        var auth = new ComboBox { Width = 120, Margin = new Thickness(0, 0, 8, 0), ItemsSource = new[] { "None", "MD5", "SHA-1", "SHA-256" }, SelectedIndex = (int)v3.Auth };
        var priv = new ComboBox { Width = 120, Margin = new Thickness(0, 0, 8, 0), ItemsSource = new[] { "None", "DES", "AES-128" }, SelectedIndex = (int)v3.Priv };
        var authPw = new PasswordBox { Width = 200 };
        var privPw = new PasswordBox { Width = 200 };
        var state = Muted("");
        void ShowState()
        {
            state.Text = !v3.IsSet ? "No v3 user: only the communities above are tried."
                : $"Saved: {string.Join(", ", v3.Credentials().Select(c => c.Describe()))}. Passwords are stored encrypted for your Windows account"
                  + (v3.AuthSecret.Length > 0 ? "" : " (no authentication password yet)") + ".";
            state.FontSize = 12;
            privPw.IsEnabled = priv.IsEnabled = auth.SelectedIndex > 0;
        }
        void Save() { Settings.Save(); ShowState(); }
        user.TextChanged += (_, _) => { v3.User = user.Text.Trim(); Save(); };
        context.TextChanged += (_, _) => { v3.Context = context.Text.Trim(); Save(); };
        auth.SelectionChanged += (_, _) => { v3.Auth = (SnmpAuth)Math.Max(0, auth.SelectedIndex); Save(); };
        priv.SelectionChanged += (_, _) => { v3.Priv = (SnmpPriv)Math.Max(0, priv.SelectedIndex); Save(); };
        authPw.PasswordChanged += (_, _) => { v3.AuthPassword = authPw.Password; Save(); };
        privPw.PasswordChanged += (_, _) => { v3.PrivPassword = privPw.Password; Save(); };
        authPw.ToolTip = privPw.ToolTip = "Leave empty to keep the saved password. Type to replace it.";
        ShowState();
        var panel = Stack(
            Label("SNMPv3 user (optional)"),
            Row(Stack(Muted("User name"), user), Stack(Muted("Context (usually empty)"), context)),
            new Border { Height = 6 },
            Row(Stack(Muted("Authentication"), auth), Stack(Muted("Authentication password"), authPw)),
            new Border { Height = 6 },
            Row(Stack(Muted("Encryption"), priv), Stack(Muted("Encryption password"), privPw)),
            state);
        panel.Margin = new Thickness(0, 4, 0, 10);
        return panel;
    }

    /// <summary>Registry or one settings file beside the app: where settings and report designs live (device history is its own file).</summary>
    private UIElement StoragePanel()
    {
        var where = Muted(Services.SettingsStore.Location);
        var reg = new RadioButton { Content = "Windows Registry, for this Windows user (device history, if on, is one file in AppData)", GroupName = "store", Margin = new Thickness(0, 4, 0, 2) };
        // A TextBlock, not a plain string: in a string, WPF takes the first "_" as an access key and hides it.
        var folder = new RadioButton { Content = new TextBlock { Text = $"One file beside the app: {Services.SettingsStore.SettingsName}.json (portable: copy the app folder and your settings come along)" }, GroupName = "store", Margin = new Thickness(0, 2, 0, 4) };
        void Show() { reg.IsChecked = Services.SettingsStore.Current == Services.SettingsStore.Mode.Registry; folder.IsChecked = !reg.IsChecked; where.Text = "Kept in " + Services.SettingsStore.Location; }
        void Pick(Services.SettingsStore.Mode m)
        {
            if (_building || Services.SettingsStore.Current == m) return;
            Settings.Save();
            if (MessageBox.Show(Window.GetWindow(this), "Move settings, report designs and device history there?\n\nUser names come along; passwords and SNMP communities don't, so enter them again after switching.",
                    App.AppName, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) { Show(); return; }
            if (Services.SettingsStore.SwitchTo(m, AppSettings.WithoutSecrets) is { } problem) MessageBox.Show(Window.GetWindow(this), problem, App.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
            else
            {
                AppSettings.Reload();
                OuiDatabase.UserDbPath = Services.SettingsStore.CompanionMacDb;
                OuiDatabase.Reload();
                MessageBox.Show(Window.GetWindow(this), "Moved. Restart the app so every page uses the new place, and enter SNMP passwords and communities again.", App.AppName, MessageBoxButton.OK, MessageBoxImage.Information);
            }
            Show();
        }
        reg.Checked += (_, _) => Pick(Services.SettingsStore.Mode.Registry);
        folder.Checked += (_, _) => Pick(Services.SettingsStore.Mode.AppFolder);
        Show();
        return Stack(Label("Where settings, device history and report designs are saved"), reg, folder, where);
    }
}
