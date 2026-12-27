using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using MultiNetScanner.Services;
using MultiNetScanner.ViewModels;

namespace MultiNetScanner.Views;

public partial class ScanPage : UserControl
{
    private readonly ScanViewModel _vm;
    private AppSettings Settings => AppSettings.Current;

    private bool _fitQueued;

    /// <summary>Refit once the results stop changing for a moment (a scan adds rows in bursts).</summary>
    private void FitColumnsSoon()
    {
        if (_fitQueued) return;
        _fitQueued = true;
        Dispatcher.BeginInvoke(() => { _fitQueued = false; FitColumns(); }, System.Windows.Threading.DispatcherPriority.ContextIdle);
    }

    /// <summary>
    /// App Intelligence Detection is only as wide as its longest current tags (every row, not just the ones on screen),
    /// so its header reads App.I.D.; Switchport is as wide as its longest switch and port, its header kept readable.
    /// </summary>
    private void FitColumns()
    {
        double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var face = new Typeface(Grid.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var bold = new Typeface(Grid.FontFamily, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        double W(string t, Typeface f, double size) => string.IsNullOrEmpty(t) ? 0
            : new FormattedText(t, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, f, size, Brushes.White, dip).WidthIncludingTrailingWhitespace;
        const double Cell = 14, Header = 26;   // cell padding; header padding plus the sort arrow
        double headerSize = Grid.FontSize;
        var rows = Grid.Items.OfType<HostResult>().ToList();
        // Each tag: its text at 9 pt bold, 4 px padding a side, a 1 px border, 4 px after it.
        double tags = rows.Count == 0 ? 0 : rows.Max(h => h.Badges.Sum(b => W(b.Text, bold, 9) + 8 + 2 + 4));
        AppIdCol.Width = Math.Ceiling(Math.Max(W("App.I.D.", face, headerSize) + Header, tags + Cell));
        // The switch and port ("core-sw1 port Gi1/0/5"); a note in brackets after it may be cut.
        static string Port(HostResult h) => h.Location is null ? "" : (h.LocationText ?? "") is var t && t.IndexOf(" (", StringComparison.Ordinal) is int i and > 0 ? t[..i] : t;
        double ports = rows.Count == 0 ? 0 : rows.Max(h => W(Port(h), face, Grid.FontSize));
        SwitchportCol.Width = Math.Ceiling(Math.Max(W("Switchport", face, headerSize) + Header, ports + Cell));
    }

    public ScanPage(ScanViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        ProfileBox.ItemsSource = ScanViewModel.Profiles;
        ApplyColumnVisibility();
        UpdateDetails();
        ((System.Collections.Specialized.INotifyCollectionChanged)Grid.Items).CollectionChanged += (_, _) => FitColumnsSoon();
        Loaded += (_, _) => FitColumns();
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ScanViewModel.Selected)) { BuildDetails(vm.Selected); UpdateDetails(); }
        };
        InputBindings.Add(new KeyBinding(new RelayCommand(() => { SearchBox.Focus(); SearchBox.SelectAll(); }), Key.F, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayCommand(() => Copy(Selection().Select(h => h.Ip))), Key.C, ModifierKeys.Control));
    }

    private Window? Owner => Window.GetWindow(this);

    private List<HostResult> Selection() =>
        Grid.SelectedItems.OfType<HostResult>().OrderBy(h => h.IpValue).ToList() is { Count: > 0 } list ? list
        : _vm.Selected is { } s ? [s] : [];

    // ── Details panel ─────────────────────────────────────────────────────────

    /// <summary>The width the user dragged the panel to, kept while it's hidden.</summary>
    private double _detailsWidth = 380;

    /// <summary>The details panel is open exactly while a device is selected, so the results get the room otherwise.</summary>
    private void UpdateDetails()
    {
        bool open = _vm.Selected != null;
        DetailsPane.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        Splitter.Visibility = DetailsPane.Visibility;
        DetailsCol.MinWidth = open ? 280 : 0;
        DetailsCol.Width = open ? new GridLength(_detailsWidth) : new GridLength(0);
        // Like the menu's arrow on the left, the arrow rides on the panel's inner edge: against the details
        // panel while it's open (in a gutter beside the results), and at the page's edge while it's closed.
        System.Windows.Controls.Grid.SetColumn(DetailsToggle, open ? 2 : 3);
        DetailsToggle.HorizontalAlignment = open ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        DetailsToggle.Margin = open ? new Thickness(-DetailsToggle.Width, 0, 0, 0) : new Thickness(0, 0, -20, 0);
        Grid.Margin = open ? new Thickness(0, 0, DetailsToggle.Width - Splitter.Width, 0) : new Thickness(0);
        // The arrow points the way the panel will move when clicked.
        DetailsToggleGlyph.Text = open ? "\uE76C" : "\uE76B";
        DetailsToggle.ToolTip = open ? "Hide the details (deselects the device)" : "Show the details of the selected device (or the first one)";
    }

    private void Splitter_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (DetailsCol.ActualWidth >= 280) _detailsWidth = DetailsCol.ActualWidth;
    }

    private void DetailsToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Selected != null) { Deselect(); return; }
        var pick = Grid.SelectedItem as HostResult ?? Grid.Items.OfType<HostResult>().FirstOrDefault();
        if (pick == null) return;
        Grid.SelectedItem = pick;
        Grid.ScrollIntoView(pick);
    }

    private void Deselect()
    {
        Grid.UnselectAll();
        _vm.Selected = null;
    }

    /// <summary>
    /// A click on a clear part of the window (no button, box, list row or other control) deselects the device and
    /// closes the details panel. Clicks inside the panel keep it open.
    /// </summary>
    public void DeselectIfClear(DependencyObject? source)
    {
        if (_vm.Selected == null || source == null) return;
        for (var d = source; d != null; d = d is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                 ? System.Windows.Media.VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
        {
            if (ReferenceEquals(d, DetailsPane) || ReferenceEquals(d, DetailsToggle)) return;
            if (d is ButtonBase or TextBoxBase or PasswordBox or ComboBox or ComboBoxItem or Slider or ScrollBar or Thumb
                or DataGridRow or DataGridColumnHeader or ListBoxItem or MenuItem or Menu or GridSplitter
                or System.Windows.Documents.Hyperlink) return;
            if (d is FrameworkElement { Cursor: { } c } && c == Cursors.Hand) return; // clickable things such as the scan plan tabs
            if (d is Window) break;
        }
        Deselect();
    }

    private void BuildDetails(HostResult? h)
    {
        ActionsList.Items.Clear();
        foreach (var g in new[] { IdentityGrid, NetworkGrid, ServicesGrid, ReportsGrid }) { g.Children.Clear(); g.RowDefinitions.Clear(); g.ColumnDefinitions.Clear(); }
        if (h == null) return;

        foreach (var o in Settings.Openers.Where(o => o.AppliesTo(h)).Take(6))
            ActionsList.Items.Add(ActionButton(OpenerGlyph(o), o.Name, () => RunOpener(o, h)));
        if (h.MacValue != null) ActionsList.Items.Add(ActionButton("", "Wake up", () => _ = WakeAsync([h])));
        if (h.IsAlive && !h.IsThisPc) ActionsList.Items.Add(ActionButton("\uE707", "Where is it?", () =>
            MessageBox.Show(Owner, string.Join("\n\n", Locator.Describe(h, ip => _vm.Hosts.FirstOrDefault(x => x.IpValue == ip))),
                $"Where is {(h.Name.Length > 0 ? h.Name : h.Ip)}?", MessageBoxButton.OK, MessageBoxImage.Information)));
        ActionsList.Items.Add(ActionButton("", "Rescan", () => _ = _vm.RescanAsync([h])));
        ActionsList.Items.Add(ActionButton("", "Copy details", () => Copy([Exporter.Render([h], ExportFormat.Text, h.Ip)])));

        Rows(IdentityGrid,
            ("Name", h.Name), ("Device type", h.DeviceTypeName.Length > 0 ? $"{h.DeviceTypeName} ({h.DeviceConfidence} confidence)" : null),
            ("Why we think so", WhyText(h)),
            ("Maker", h.Vendor), ("Maker's country", h.VendorCountry),
            ("Network card maker", h.MacVendor is { } mv ? $"{mv}  (the MAC address block's owner; the device itself says {h.Vendor})" : null), ("Model", h.Model.Length > 0 ? h.Model : null),
            ("Operating system", h.OsGuess), ("DNS name", h.DnsName is { } dn ? dn + (h.DnsSource is { } ds ? $"  (from {ds})" : "") : null), ("Windows name", h.NetBiosName), ("Bonjour name", h.MdnsName),
            ("Workgroup / domain", h.Workgroup), ("Logged-on user", h.LoggedOnUser),
            ("Seen before", h.IsAlive && Settings.TrackNewDevices ? (h.IsNew ? "No: new on this network" : "Yes" + (h.KnownNote is { } kn ? $". {kn}" : "")) : null));
        Rows(NetworkGrid,
            ("IP address", h.Ip), ("MAC address", h.Mac is null ? null : h.Mac + (h.RandomizedMac ? "  (private, randomized by the device)" : "") + $"  · via {h.MacSource}"),
            ("Ping", h.PingMs is null ? (h.IsAlive ? "No reply (found another way)" : null) : $"{h.PingText}  ·  TTL {h.Ttl}"),
            ("Packet loss", h.PingsSent > 1 ? $"{h.PacketLoss:0}% ({h.PingsSent - h.PingsReceived} of {h.PingsSent} lost)" : null),
            ("Found by", h.FoundByText), ("Target", h.Subnet), ("Scan time", h.ScanMs > 0 ? $"{h.ScanMs:N0} ms at {h.ScannedAt:T}" : null),
            ("IPv6", h.Ipv6.Count > 0 ? string.Join("\n", h.Ipv6) : null),
            ("Switchport", h.Location is { } loc ? h.LocationText + $"  · switch at {IpUtil.ToText(loc.SwitchIp)}" : null),
            ("VLAN", h.Vlan?.ToString()),
            ("SNMP", h.SnmpAccess is { } acc ? $"Answered ({acc})" : null),
            ("Gateway", h.IsGateway ? "Yes: this is the router for this network" : null),
            ("Same MAC at", _vm.SameMac(h) is { Count: > 0 } same
                ? string.Join(", ", same.Select(x => x.Ip)) + "  (normal for routers and firewalls with several networks; otherwise an address conflict or proxy-ARP)" : null),
            ("Address conflict", h.IpConflict),
            ("Report disagrees", h.Conflict));
        Rows(ServicesGrid,
            ("Open ports", h.OpenPorts.Count > 0 ? string.Join(", ", h.OpenPorts.Select(h.PortText)) : (h.IsAlive ? "None of the scanned ports" : null)),
            ("Filtered ports", h.FilteredPorts.Count > 0 ? h.FilteredPortsText : null),
            ("Found by second pass", h.SecondPassPorts.Count > 0 ? string.Join(", ", h.SecondPassPorts.Select(h.PortText)) + "  (ports this kind of device usually has)" : null),
            ("Web pages", h.Web.Count > 0 ? string.Join("\n", h.Web.Select(w => $"{w.Url}  {w.Title ?? ""}  [{w.Server ?? $"HTTP {w.Status}"}]" + (w.CertSubject != null ? $"  cert: {w.CertSubject}" : ""))) : null),
            ("Greetings", h.Banners.Count > 0 ? string.Join("\n", h.Banners.Select(b => $"{b.Key}: {b.Value}")) : null),
            ("Shared folders", h.Shares.Count > 0 ? string.Join(", ", h.Shares) : null));
        Rows(ReportsGrid,
            ("Printer", h.Printer is { } pr ? string.Join("  ·  ", new[] { pr.Model, pr.Serial is { } sn ? $"serial {sn}" : null,
                pr.PageCount is long pc ? $"{pc:N0} pages" : null, pr.Status }.Where(x => !string.IsNullOrEmpty(x))) : null),
            ("Supplies", h.Printer?.Supplies.Count > 0 ? string.Join("\n", h.Printer.Supplies) : null),
            ("SNMP name", h.Snmp?.Name), ("SNMP says", h.Snmp?.Description), ("SNMP location", h.Snmp?.Location), ("SNMP contact", h.Snmp?.Contact),
            ("UPnP name", h.Upnp?.FriendlyName), ("UPnP maker", h.Upnp?.Manufacturer),
            ("UPnP model", h.Upnp?.Model is null ? null : $"{h.Upnp.Model} {h.Upnp.ModelNumber}".Trim()), ("UPnP type", h.Upnp?.DeviceType),
            ("UPnP server", h.Upnp?.Server),
            ("Devices say", h.Discovery.Count > 0 ? string.Join("\n", h.Discovery.Select(d =>
                $"{d.Source}: " + string.Join(", ", new[] { d.Name is { Length: > 0 } n ? $"“{n}”" : null, d.MakerModel, d.Firmware is { Length: > 0 } f ? $"firmware {f}" : null, d.Detail }
                    .Where(x => !string.IsNullOrWhiteSpace(x))))) : null));
        ReportsHeader.Visibility = ReportsGrid.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The strongest reasons behind the device type, and the runner-up when it was close.</summary>
    private static string? WhyText(HostResult h)
    {
        if (h.TypeVotes.Count == 0) return null;
        var lines = HostClassifier.Reasons(h).Select(r => "• " + r).ToList();
        if (HostClassifier.CloseSecond(h) is { } other)
            lines.Add($"Could also be: {DeviceTypes.Name(other.Type)} ({other.Reason})");
        return lines.Count > 0 ? string.Join("\n", lines) : null;
    }

    private static void Rows(Grid g, params (string Label, string? Value)[] rows)
    {
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        foreach (var (label, value) in rows)
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            int r = g.RowDefinitions.Count;
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var l = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap };
            l.SetResourceReference(StyleProperty, "DetailLabel");
            var v = new TextBox { Text = value };
            v.SetResourceReference(StyleProperty, "DetailValue");
            System.Windows.Controls.Grid.SetRow(l, r); System.Windows.Controls.Grid.SetRow(v, r); System.Windows.Controls.Grid.SetColumn(v, 1);
            g.Children.Add(l); g.Children.Add(v);
        }
    }

    private Button ActionButton(string glyph, string text, Action click)
    {
        var b = new Button { Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(10, 5, 10, 5) };
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        var icon = new TextBlock { Text = glyph, FontSize = 13, Margin = new Thickness(0, 0, 6, 0) };
        icon.SetResourceReference(StyleProperty, "Icon");
        p.Children.Add(icon);
        p.Children.Add(new TextBlock { Text = text });
        b.Content = p;
        b.Click += (_, _) => click();
        return b;
    }

    private static string OpenerGlyph(Opener o) =>
        o.Command.StartsWith("http") ? "" : o.Command.StartsWith("explorer") ? "" : o.Command.StartsWith("mstsc") ? ""
        : o.InTerminal ? "" : "";

    // ── Actions ───────────────────────────────────────────────────────────────

    private void RunOpener(Opener o, HostResult h)
    {
        try { o.Run(h); }
        catch (Exception ex) { MessageBox.Show(Owner, $"Couldn't run “{o.Name}”:\n\n{ex.Message}", App.AppName, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private async Task WakeAsync(IReadOnlyList<HostResult> hosts)
    {
        int n = 0;
        foreach (var h in hosts.Where(h => h.MacValue != null)) { await WakeOnLan.SendAsync(h.MacValue!.Value, h.IpValue); n++; }
        _vm.Status = n == 0 ? "No MAC address known for that device, so it can't be woken." : $"Wake-on-LAN sent to {n} device(s). It can take a minute to start.";
    }

    private async Task PowerAsync(IReadOnlyList<HostResult> hosts, bool restart)
    {
        var choice = PowerDialog.Ask(Owner, hosts, restart);
        if (choice == null) return;
        var results = new List<string>();
        foreach (var h in hosts)
        {
            var (ok, msg) = await RemotePower.RunAsync(h.Ip, restart, choice.DelaySeconds, choice.Force, choice.Message);
            results.Add($"{h.Ip}: {msg}");
        }
        MessageBox.Show(Owner, string.Join("\n", results), App.AppName, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Copy(IEnumerable<string?> lines)
    {
        var text = string.Join(Environment.NewLine, lines.Where(l => !string.IsNullOrEmpty(l)));
        if (text.Length == 0) return;
        _vm.Status = ClipboardText.Set(text) ? "Copied." : "Couldn't copy: another program is using the clipboard. Try again.";
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(Grid, d) is DataGridRow row && row.Item is HostResult h)
        {
            var o = Settings.Openers.FirstOrDefault(o => o.AppliesTo(h) && !string.IsNullOrEmpty(o.RequiresPorts));
            if (o != null) RunOpener(o, h);
        }
    }

    private void Grid_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var hosts = Selection();
        RowMenu.Items.Clear();
        if (hosts.Count == 0) { e.Handled = true; return; }
        var h = hosts[0];
        if (hosts.Count == 1)
        {
            foreach (var o in Settings.Openers.Where(o => o.AppliesTo(h)))
                RowMenu.Items.Add(Item(o.Name, OpenerGlyph(o), () => RunOpener(o, h)));
            RowMenu.Items.Add(new Separator());
        }
        RowMenu.Items.Add(Item(hosts.Count == 1 ? "Rescan" : $"Rescan {hosts.Count} devices", "", () => _ = _vm.RescanAsync(hosts), _vm.IsIdle));
        RowMenu.Items.Add(Item("Wake up (Wake-on-LAN)", "", () => _ = WakeAsync(hosts), hosts.Any(x => x.MacValue != null)));
        var copy = Item("Copy", "", null);
        copy.Items.Add(Item("IP address", null, () => Copy(hosts.Select(x => x.Ip))));
        copy.Items.Add(Item("MAC address", null, () => Copy(hosts.Select(x => x.Mac))));
        copy.Items.Add(Item("Name", null, () => Copy(hosts.Select(x => x.Name))));
        copy.Items.Add(Item("IP and name", null, () => Copy(hosts.Select(x => $"{x.Ip}\t{x.Name}"))));
        copy.Items.Add(Item("Everything (as text)", null, () => Copy([Exporter.Render(hosts, ExportFormat.Text, "Devices")])));
        copy.Items.Add(Item("Everything (for Excel)", null, () => Copy([Exporter.Render(hosts, ExportFormat.Tsv, "Devices")])));
        RowMenu.Items.Add(copy);
        RowMenu.Items.Add(Item("Add a comment…", "", () =>
        {
            var text = InputDialog.Ask(Owner, "Comment", $"Comment for {(hosts.Count == 1 ? (h.Name.Length > 0 ? h.Name : h.Ip) : $"{hosts.Count} devices")}:", h.Comment ?? "", "Save");
            if (text != null) foreach (var x in hosts) x.Comment = text;
        }));
        RowMenu.Items.Add(Item("Add to the scan list", "", () => { foreach (var x in hosts) _vm.AddTarget(x.Ip); }));
        RowMenu.Items.Add(new Separator());
        var power = Item("Remote power", "", null);
        bool windows = hosts.All(x => x.OpenPorts.Contains(445) || x.OpenPorts.Contains(135));
        power.Items.Add(Item("Restart…", "", () => _ = PowerAsync(hosts, true), windows));
        power.Items.Add(Item("Shut down…", "", () => _ = PowerAsync(hosts, false), windows));
        power.Items.Add(Item("Cancel a pending shutdown", null, async () => { foreach (var x in hosts) await RemotePower.AbortAsync(x.Ip); _vm.Status = "Cancel sent."; }, windows));
        if (!windows) power.ToolTip = "Only for Windows PCs with file sharing (port 445 or 135 open)";
        RowMenu.Items.Add(power);
    }

    private static MenuItem Item(string header, string? glyph, Action? click, bool enabled = true)
    {
        var m = new MenuItem { Header = header, IsEnabled = enabled };
        if (glyph != null)
        {
            var icon = new TextBlock { Text = glyph };
            icon.SetResourceReference(StyleProperty, "Icon");
            m.Icon = icon;
        }
        if (click != null) m.Click += (_, _) => click();
        return m;
    }

    // ── Target helpers ────────────────────────────────────────────────────────

    private void Networks_Click(object sender, RoutedEventArgs e)
    {
        _vm.RefreshNetworks();
        var menu = new ContextMenu { PlacementTarget = NetworksButton, Placement = PlacementMode.Bottom };
        foreach (var n in _vm.Networks)
        {
            var target = LocalNetworks.SuggestedTarget(n);
            var m = Item($"{target}   {n.AdapterName}{(n.IsVirtual ? " (virtual)" : "")}", n.IsWireless ? "" : "", () => _vm.AddTarget(target));
            m.ToolTip = $"{n.Description}\nThis PC: {IpUtil.ToText(n.Address)}" + (n.Gateway != 0 ? $"\nRouter: {IpUtil.ToText(n.Gateway)}" : "");
            menu.Items.Add(m);
        }
        if (_vm.Networks.Count == 0) menu.Items.Add(Item("No connected networks found", null, null, false));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Scan all my real networks", "", () =>
            _vm.Targets = string.Join(Environment.NewLine, _vm.Networks.Where(n => !n.IsVirtual).Select(LocalNetworks.SuggestedTarget).Distinct())));
        menu.Items.Add(Item("Clear the list", "", () => _vm.Targets = ""));
        menu.IsOpen = true;
    }

    private void Favorites_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = FavoritesButton, Placement = PlacementMode.Bottom };
        foreach (var f in Settings.Favorites)
        {
            var m = Item(f.Name, "", () => _vm.Targets = f.Targets);
            m.ToolTip = f.Targets;
            menu.Items.Add(m);
        }
        if (Settings.Favorites.Count > 0) menu.Items.Add(new Separator());
        menu.Items.Add(Item("Save this list as a favorite…", "", () =>
        {
            var name = InputDialog.Ask(Owner, "Save favorite", "Name for this list of networks:", Settings.Favorites.Count == 0 ? "Office" : "", "Save");
            if (name == null) return;
            Settings.Favorites.RemoveAll(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            Settings.Favorites.Add(new Favorite { Name = name, Targets = _vm.Targets });
            Settings.Save();
        }, _vm.Targets.Trim().Length > 0));
        if (Settings.Favorites.Count > 0)
        {
            var del = Item("Delete a favorite", "", null);
            foreach (var f in Settings.Favorites.ToList())
                del.Items.Add(Item(f.Name, null, () => { Settings.Favorites.Remove(f); Settings.Save(); }));
            menu.Items.Add(del);
        }
        menu.IsOpen = true;
    }

    private void ShowAll_Checked(object sender, RoutedEventArgs e) => _vm.ShowDead = true;

    // ── Columns ───────────────────────────────────────────────────────────────

    public void ApplyColumnVisibility()
    {
        // columns renamed in 2.0.23 and 2.0.29: keep them hidden for anyone who had hidden them under the old names
        foreach (var (old, now) in new[] { ("Status", "App Intelli"), ("App Intelli", "App Intelligence Detection"), ("Switch port", "Switchport") })
            if (Settings.HiddenColumns.Remove(old) && !Settings.HiddenColumns.Contains(now)) Settings.HiddenColumns.Add(now);
        foreach (var c in Grid.Columns)
            if (c.Header is string name && name.Length > 0)
                c.Visibility = Settings.HiddenColumns.Contains(name) ? Visibility.Collapsed : Visibility.Visible;
    }

    private ContextMenu ColumnsMenu()
    {
        var menu = new ContextMenu();
        foreach (var c in Grid.Columns)
        {
            if (c.Header is not string name || name.Length == 0) continue;
            var m = new MenuItem { Header = name, IsCheckable = true, IsChecked = c.Visibility == Visibility.Visible, StaysOpenOnClick = true };
            m.Click += (_, _) =>
            {
                c.Visibility = m.IsChecked ? Visibility.Visible : Visibility.Collapsed;
                Settings.HiddenColumns.Remove(name);
                if (!m.IsChecked) Settings.HiddenColumns.Add(name);
                Settings.Save();
            };
            menu.Items.Add(m);
        }
        return menu;
    }

    private void Columns_Click(object sender, RoutedEventArgs e)
    {
        var menu = ColumnsMenu();
        menu.PlacementTarget = (UIElement)sender;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    // ── Device Categories and Custom Filters ─────────────────────────────────────

    /// <summary>Device Categories: the kinds of device found, with their counts; tick one or more to show only those.</summary>
    private void Categories_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = CategoriesButton, Placement = PlacementMode.Bottom };
        var all = new MenuItem { Header = "Show every category", IsEnabled = _vm.TypeChips.Any(c => c.IsChecked) };
        all.Click += (_, _) => { foreach (var c in _vm.TypeChips) c.IsChecked = false; };
        menu.Items.Add(all);
        menu.Items.Add(new Separator());
        foreach (var chip in _vm.TypeChips)
        {
            var icon = new TextBlock { Text = chip.Glyph };
            icon.SetResourceReference(StyleProperty, "Icon");
            var count = new TextBlock { Text = chip.Count.ToString(), FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 0, 0, 0) };
            count.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            var header = new DockPanel { MinWidth = 220 };
            DockPanel.SetDock(count, Dock.Right);
            header.Children.Add(count);
            header.Children.Add(new TextBlock { Text = chip.Name });
            var m = new MenuItem { Header = header, Icon = icon, IsCheckable = true, IsChecked = chip.IsChecked, StaysOpenOnClick = true };
            m.Click += (_, _) => chip.IsChecked = m.IsChecked;
            menu.Items.Add(m);
        }
        if (_vm.TypeChips.Count == 0) menu.Items.Add(new MenuItem { Header = "Scan first: the kinds of device found are listed here", IsEnabled = false });
        menu.IsOpen = true;
    }

    private Popup? _filtersPopup;

    /// <summary>Custom Filters: rules of column + text + show only / don't show. Every rule must match.</summary>
    private void Filters_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Filters.Count == 0) _vm.AddFilter();
        var rows = new StackPanel();
        void Build()
        {
            rows.Children.Clear();
            foreach (var f in _vm.Filters.ToList())
            {
                var row = new System.Windows.Controls.Grid { Margin = new Thickness(0, 0, 0, 8) };
                foreach (var w in new[] { 150.0, 270, 0, 36 }) row.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
                var col = new ComboBox { ItemsSource = ScanViewModel.FilterColumns.Select(c => c.Header).ToList(), SelectedItem = f.Column, Margin = new Thickness(0, 0, 8, 0) };
                col.SelectionChanged += (_, _) => f.Column = col.SelectedItem as string ?? f.Column;
                var mode = new ComboBox { ItemsSource = new[] { "Show only results that include", "Don't show results that include" }, SelectedIndex = f.Exclude ? 1 : 0, Margin = new Thickness(0, 0, 8, 0) };
                mode.SelectionChanged += (_, _) => f.Exclude = mode.SelectedIndex == 1;
                var text = new TextBox { Text = f.Text, MinWidth = 160, VerticalContentAlignment = VerticalAlignment.Center };
                text.TextChanged += (_, _) => f.Text = text.Text;
                var remove = new Button { Content = new TextBlock { Text = "\uE711", FontSize = 12 }, ToolTip = "Remove this filter", Margin = new Thickness(6, 0, 0, 0) };
                ((TextBlock)remove.Content).SetResourceReference(StyleProperty, "Icon");
                remove.SetResourceReference(StyleProperty, "SubtleButton");
                remove.Click += (_, _) => { _vm.RemoveFilter(f); if (_vm.Filters.Count == 0) _vm.AddFilter(); Build(); };
                System.Windows.Controls.Grid.SetColumn(mode, 1); System.Windows.Controls.Grid.SetColumn(text, 2); System.Windows.Controls.Grid.SetColumn(remove, 3);
                row.Children.Add(col); row.Children.Add(mode); row.Children.Add(text); row.Children.Add(remove);
                rows.Children.Add(row);
            }
        }
        Build();
        var title = new TextBlock { Text = "Custom Filters", FontSize = 15, FontWeight = FontWeights.SemiBold };
        var note = new TextBlock { Text = "Pick a column, then type what to show or hide. Part of a word is enough: \"cam park\" finds cam-parking. Every filter must match.", FontSize = 12, Margin = new Thickness(0, 2, 0, 12), TextWrapping = TextWrapping.Wrap };
        note.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        var add = new Button { Content = "+ Add a filter" };
        add.SetResourceReference(StyleProperty, "SubtleButton");
        add.Click += (_, _) => { _vm.AddFilter(); Build(); };
        var clear = new Button { Content = "Clear all filters", Margin = new Thickness(8, 0, 0, 0) };
        clear.SetResourceReference(StyleProperty, "SubtleButton");
        clear.Click += (_, _) => { _vm.ClearColumnFilters(); _vm.AddFilter(); Build(); };
        var done = new Button { Content = "Done", MinWidth = 80, HorizontalAlignment = HorizontalAlignment.Right };
        done.SetResourceReference(StyleProperty, "PrimaryButton");
        var bottom = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        DockPanel.SetDock(done, Dock.Right);
        bottom.Children.Add(done);
        bottom.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { add, clear } });
        var card = new Border { Padding = new Thickness(16), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Width = 720,
            Child = new StackPanel { Children = { title, note, rows, bottom } } };
        card.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "ControlStrokeColorDefaultBrush");
        _filtersPopup = new Popup { PlacementTarget = FiltersButton, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, Child = card };
        done.Click += (_, _) => _filtersPopup.IsOpen = false;
        // Drop the empty rules when it closes, so the button counts only the filters in use.
        _filtersPopup.Closed += (_, _) => { foreach (var f in _vm.Filters.Where(x => string.IsNullOrWhiteSpace(x.Text)).ToList()) _vm.RemoveFilter(f); };
        _filtersPopup.IsOpen = true;
        if (rows.Children.Count > 0 && ((System.Windows.Controls.Grid)rows.Children[^1]).Children[2] is TextBox last) last.Focus();
    }

    private void Header_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is DataGridColumnHeader h) h.ContextMenu = ColumnsMenu();
    }

    // ── Files ─────────────────────────────────────────────────────────────────

    private void Export_Click(object sender, RoutedEventArgs e) => Export();

    /// <summary>The report designer, previewing with this tab's devices (or every tab's, merged, when asked).</summary>
    private void Report_Click(object sender, RoutedEventArgs e) => Report();

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.IsIdle) { _vm.Status = "Stop the scan first, then clear."; return; }
        _vm.Clear();
        _vm.Status = "Cleared. Press Scan to scan again.";
    }

    public void Report()
    {
        // With no results yet it still opens, on an empty report, so a design (logo, colours, pieces) can be made first.
        if (!_vm.HasResults && !_vm.Workspace.Tabs.Any(t => t.HasResults)) { ReportDesigner.Open(Owner, [], _vm.Name, ReportSource()); return; }
        if (ExportSets("Report Creator", out _) is not { Count: > 0 } sets) return;
        ReportDesigner.Open(Owner, sets[0].Rows, sets[0].Name, ReportSource());
    }

    /// <summary>Lets the Report Creator load a saved scan: it opens in this tab, as File → Open scan would.</summary>
    private ReportDesigner.ScanSource ReportSource() => new(
        Replaces: () => _vm.HasResults
            ? $"The {_vm.AliveCount} live devices now in the \"{_vm.Name}\" tab will be replaced by the devices in this file."
            : $"It opens in the \"{_vm.Name}\" tab, which has no results yet.",
        Load: path =>
        {
            if (!_vm.IsIdle) throw new InvalidOperationException("A scan is running. Stop it first, then load the saved scan.");
            _vm.OpenScan(path, restoreTargets: true);
            return (_vm.RowsForExport(visibleOnly: false), _vm.Name);
        },
        Folder: Settings.LastFolder);

    /// <summary>
    /// What to export when there are several tabs: this tab (what's shown), every tab merged into one list, or one
    /// file per tab. Null = cancelled. Each set is (tab name, rows).
    /// </summary>
    private List<(string Name, List<HostResult> Rows)>? ExportSets(string verb, out bool separate)
    {
        separate = false;
        var ws = _vm.Workspace;
        var others = ws.Tabs.Where(t => t != _vm && t.HasResults).ToList();
        if (others.Count == 0) return [(_vm.Name, _vm.RowsForExport(visibleOnly: true))];
        var choice = ChoiceDialog.Ask(Owner, verb, $"{others.Count + (_vm.HasResults ? 1 : 0)} scan plans have results. What should go in?",
            ($"This scan plan ({_vm.Name})", "What's shown in this tab, with its filters."),
            ("All scan plans merged into one", "Every plan's devices in one list. A device found by more than one plan is listed once, from the first plan that found it alive."),
            ("Each scan plan as its own file", "One file per plan, named after the plan."));
        switch (choice)
        {
            case null: return null;
            case 0: return [(_vm.Name, _vm.RowsForExport(visibleOnly: true))];
            case 1:
                var merged = ws.Tabs.SelectMany(t => t.RowsForExport(visibleOnly: false))
                    .GroupBy(h => h.IpValue).Select(g => g.FirstOrDefault(h => h.IsAlive) ?? g.First()).OrderBy(h => h.IpValue).ToList();
                return [("All scan plans", merged)];
            default:
                separate = true;
                return ws.Tabs.Where(t => t.HasResults).Select(t => (t.Name, t.RowsForExport(visibleOnly: false))).ToList();
        }
    }

    /// <summary>When no tab has results yet, says so in a note that fades away, and returns true.</summary>
    private bool NothingToExport()
    {
        if (_vm.HasResults || _vm.Workspace.Tabs.Any(t => t.HasResults)) return false;
        ShowToast(_vm.IsScanning
            ? "No devices found yet. Export once the scan finds some."
            : "Run a scan first, then export the results.");
        return true;
    }

    /// <summary>Shows a short note under Export Options: it slides in, stays a moment, then fades away.</summary>
    public void ShowToast(string text)
    {
        ToastText.Text = text;
        _vm.Status = text;
        Toast.Visibility = Visibility.Visible;
        var fade = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(2.8) };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.15))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.1))));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.8)), new QuadraticEase()));
        fade.Completed += (_, _) => { if (Toast.Opacity == 0) Toast.Visibility = Visibility.Collapsed; };
        Toast.BeginAnimation(OpacityProperty, fade);
        ToastShift.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(-8, 0, TimeSpan.FromSeconds(0.2)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
    }

    private static string SafeName(string name) => string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

    private string TitleFor(string tab, IReadOnlyList<HostResult> rows) =>
        $"Network scan · {tab} · {string.Join(", ", rows.Select(h => h.Subnet).Where(x => x.Length > 0).Distinct().Take(6))}";

    public void Export()
    {
        if (NothingToExport()) return;
        var sets = ExportSets("Export", out bool separate);
        if (sets == null) return;
        if (sets.Sum(x => x.Rows.Count) == 0) { _vm.Status = "Nothing to export yet."; return; }
        var rows = sets.SelectMany(x => x.Rows).ToList();
        // Which kinds of file (one or more, and the columns), or straight into Excel; then where to save.
        if (ExportFormatDialog.Ask(Owner, rows.Count) is not { } choice) return;
        var columns = ColumnPicker.Current;
        if (choice.EditReport) { ReportDesigner.Open(Owner, rows, sets.Count == 1 ? sets[0].Name : "All scan plans", ReportSource()); return; }
        if (choice.OpenInExcel) { WriteWorkbooks(sets, rows.Count, columns); return; }
        var formats = choice.Formats;
        var folder = Directory.Exists(Settings.LastFolder) ? Settings.LastFolder : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string stem, dir;
        if (formats.Count == 1)
        {
            var (_, fname, fext) = Exporter.Formats.First(f => f.Format == formats[0]);
            var dlg = new SaveFileDialog
            {
                Title = separate ? $"Export {sets.Count} scan plans (one file each; the plan's name is added to this name)" : $"Export {rows.Count} device(s)",
                FileName = $"Network scan {DateTime.Now:yyyy-MM-dd HHmm}", Filter = $"{fname} (*.{fext})|*.{fext}", DefaultExt = fext, InitialDirectory = folder,
            };
            if (dlg.ShowDialog(Owner) != true) return;
            dir = Path.GetDirectoryName(dlg.FileName) ?? "";
            stem = Path.GetFileNameWithoutExtension(dlg.FileName);
        }
        else
        {
            var dlg = new SaveFileDialog
            {
                Title = $"Export as {formats.Count} kinds of file: pick a folder and a name (each kind adds its own extension)",
                FileName = $"Network scan {DateTime.Now:yyyy-MM-dd HHmm}", Filter = "Every chosen kind of file|*.*", AddExtension = false,
                OverwritePrompt = false, InitialDirectory = folder,
            };
            if (dlg.ShowDialog(Owner) != true) return;
            dir = Path.GetDirectoryName(dlg.FileName) ?? "";
            stem = Path.GetFileName(dlg.FileName);
            // "Office.pdf" typed by habit: drop an extension that belongs to one of the chosen kinds.
            var typed = Path.GetExtension(stem).TrimStart('.');
            if (typed.Length > 0 && Exporter.Formats.Any(f => formats.Contains(f.Format) && f.Ext.Equals(typed, StringComparison.OrdinalIgnoreCase)))
                stem = Path.GetFileNameWithoutExtension(stem);
        }

        // One file per kind (and per plan when exporting plans separately). Two kinds with one extension get a tag.
        var jobs = new List<(string Path, ExportFormat Format, string Plan, List<HostResult> Rows)>();
        foreach (var fmt in formats)
        {
            var ext = Exporter.Formats.First(f => f.Format == fmt).Ext;
            bool shared = formats.Count(f => Exporter.Formats.First(x => x.Format == f).Ext == ext) > 1;
            string tag = shared ? $" ({ExportFormatDialog.ShortName(fmt)})" : "";
            if (!separate) jobs.Add((Path.Combine(dir, $"{stem}{tag}.{ext}"), fmt, sets[0].Name, rows));
            else foreach (var (name, set) in sets) jobs.Add((Path.Combine(dir, $"{stem} - {SafeName(name)}{tag}.{ext}"), fmt, name, set));
        }
        if (formats.Count > 1 && jobs.Where(j => File.Exists(j.Path)).Select(j => Path.GetFileName(j.Path)).ToList() is { Count: > 0 } existing &&
            MessageBox.Show(Owner, $"These files are already there and will be replaced:\n\n{string.Join("\n", existing.Take(12))}{(existing.Count > 12 ? $"\n…and {existing.Count - 12} more" : "")}\n\nReplace them?",
                App.AppName, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            foreach (var j in jobs) Exporter.Export(j.Path, j.Rows, j.Format, TitleFor(j.Plan, j.Rows), columns, choice.ExcelSheets);
            Settings.LastFolder = dir;
            var kinds = string.Join(", ", formats.Select(f => Exporter.Formats.First(x => x.Format == f).Ext.ToUpperInvariant()));
            _vm.Status = jobs.Count == 1 ? $"Exported {rows.Count} device(s) to {jobs[0].Path}"
                : $"Exported {rows.Count} device(s) as {kinds}{(separate ? $", one file per plan ({sets.Count} plans)" : "")} to {dir}";
            if (jobs.Count == 1) { if (formats[0] is ExportFormat.Html or ExportFormat.Excel or ExportFormat.Pdf or ExportFormat.Word) OpenFile(jobs[0].Path); }
            else ShowInFolder(jobs[0].Path);
        }
        catch (Exception ex) { MessageBox.Show(Owner, $"Couldn't export:\n\n{ex.Message}", App.AppName, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void ShowInFolder(string path)
    {
        try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\""); }
        catch (Exception ex) { _vm.Status += $" (Couldn't open the folder: {ex.Message})"; }
    }

    private void OpenInExcel_Click(object sender, RoutedEventArgs e) => OpenInExcel(sender as UIElement);

    /// <summary>Asks for the columns (a flyout with one button, Confirm), then writes what's shown to a workbook in the
    /// temp folder and opens it, with no Save dialog. Clicking away from the flyout keeps the columns and exports nothing.</summary>
    public void OpenInExcel(UIElement? anchor = null)
    {
        if (NothingToExport()) return;
        var sets = ExportSets("Workbook Export", out _);
        if (sets == null) return;
        int count = sets.Sum(x => x.Rows.Count);
        if (count == 0) { _vm.Status = "Nothing to open yet."; return; }
        anchor ??= this;
        ColumnPicker.Show(anchor, count, columns => WriteWorkbooks(sets, count, columns), anchor == this ? System.Windows.Controls.Primitives.PlacementMode.Center : System.Windows.Controls.Primitives.PlacementMode.Bottom);
    }

    private void WriteWorkbooks(List<(string Name, List<HostResult> Rows)> sets, int count, List<string> columns)
    {
        try
        {
            var dir = Path.Combine(Path.GetTempPath(), "Multi-Net Scanner");
            Directory.CreateDirectory(dir);
            foreach (var (name, rows) in sets.Where(x => x.Rows.Count > 0))
            {
                var path = Path.Combine(dir, $"Network scan {SafeName(name)} {DateTime.Now:yyyy-MM-dd HHmmss}.xlsx");
                Exporter.Export(path, rows, ExportFormat.Excel, TitleFor(name, rows), columns, Settings.ExcelSheets);
                OpenFile(path);
            }
            _vm.Status = $"Opened {count} device(s) in Excel{(sets.Count > 1 ? $" ({sets.Count} workbooks)" : "")}. Use Save As in Excel to keep it.";
        }
        catch (Exception ex) { MessageBox.Show(Owner, $"Couldn't create the workbook:\n\n{ex.Message}", App.AppName, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void OpenFile(string path)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { _vm.Status = $"Saved, but Windows couldn't open it ({ex.Message}). Is Excel or another spreadsheet app installed?"; }
    }

    public void SaveScan()
    {
        if (!_vm.HasResults) { _vm.Status = "Nothing to save yet."; return; }
        var dlg = new SaveFileDialog
        {
            Title = "Save this scan", Filter = "Multi-Net scan (*.mnscan)|*.mnscan", FileName = $"Network scan {DateTime.Now:yyyy-MM-dd HHmm}",
            InitialDirectory = Directory.Exists(Settings.LastFolder) ? Settings.LastFolder : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(Owner) != true) return;
        try { _vm.SaveScan(dlg.FileName); Settings.LastFolder = Path.GetDirectoryName(dlg.FileName) ?? ""; _vm.Status = $"Saved to {dlg.FileName}"; }
        catch (Exception ex) { MessageBox.Show(Owner, $"Couldn't save:\n\n{ex.Message}", App.AppName, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    public void ImportReport()
    {
        if (_vm.IsScanning) { _vm.Status = "Wait for the scan to finish, then import."; return; }
        var dlg = new OpenFileDialog
        {
            Title = "Import a report from Angry IP Scanner, Advanced IP Scanner or any CSV with an IP column",
            Filter = "Scan reports (*.csv;*.txt;*.xml;*.tsv)|*.csv;*.txt;*.xml;*.tsv|All files|*.*",
            Multiselect = true,
            InitialDirectory = Directory.Exists(Settings.LastFolder) ? Settings.LastFolder : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(Owner) != true) return;
        foreach (var file in dlg.FileNames)
        {
            try { _vm.ImportReport(file); Settings.LastFolder = Path.GetDirectoryName(file) ?? ""; }
            catch (Exception ex) { MessageBox.Show(Owner, $"Couldn't read {Path.GetFileName(file)}:\n\n{ex.Message}", App.AppName, MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
    }

    public void OpenScan(string? path = null, bool restoreTargets = true)
    {
        if (path == null)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Open a saved scan", Filter = "Multi-Net scan (*.mnscan)|*.mnscan|All files|*.*",
                InitialDirectory = Directory.Exists(Settings.LastFolder) ? Settings.LastFolder : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            };
            if (dlg.ShowDialog(Owner) != true) return;
            path = dlg.FileName;
        }
        try { _vm.OpenScan(path, restoreTargets); }
        catch (Exception ex) { MessageBox.Show(Owner, $"Couldn't open that file:\n\n{ex.Message}", App.AppName, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}
