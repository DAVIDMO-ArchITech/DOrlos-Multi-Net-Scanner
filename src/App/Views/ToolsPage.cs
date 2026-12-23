using System.Windows;
using System.Windows.Controls;
using MultiNetScanner.Services;
using MultiNetScanner.ViewModels;
using static MultiNetScanner.Views.PageKit;

namespace MultiNetScanner.Views;

/// <summary>Finding devices (neighbor table, ARP, listening, SNMP), Wake-on-LAN by MAC, and the history of every device this PC has seen on its networks.</summary>
public sealed class ToolsPage : UserControl
{
    public sealed record HistoryRow(string Mac, string LastIp, string Name, string Vendor, string Type, DateTime FirstSeen, DateTime LastSeen, string State);

    private readonly ScanWorkspace _ws;
    private ScanViewModel _vm => _ws.Current;
    private readonly TextBox _wakeMac = new() { Width = 220, Margin = new Thickness(0, 0, 8, 0) };
    private readonly TextBox _wakeIp = new() { Width = 160, Margin = new Thickness(0, 0, 8, 0) };
    private readonly TextBlock _wakeStatus = Muted("");
    private readonly TextBox _search = new() { Width = 280, Margin = new Thickness(0, 0, 8, 0) };
    private readonly CheckBox _missingOnly = new() { Content = "Only devices missing from the last scan", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly DataGrid _grid = PageKit.Grid();
    private readonly DiscoverCard _discover;
    private readonly TextBlock _historyInfo = Muted("");
    private List<HistoryRow> _rows = [];

    public ToolsPage(ScanWorkspace ws)
    {
        _discover = new DiscoverCard(ips =>
        {
            foreach (var ip in ips) ws.Current.AddTarget(ip);
            return ws.Current.Name;
        });
        _ws = ws;
        var col = Column(1200);
        col.HorizontalAlignment = HorizontalAlignment.Stretch;
        col.Children.Add(Title("Network Tools"));
        col.Children.Add(Subtitle("Find devices on this network, wake up a PC from anywhere on it, and keep track of every device that has ever joined it."));
        col.Children.Add(_discover.View);
        col.Children.Add(new NetworkInfoCard().View);

        // ── Wake-on-LAN ──
        col.Children.Add(Card(Stack(
            Heading("Wake-on-LAN"),
            Muted("Sends a “magic packet” that turns on a sleeping or switched-off PC, if Wake-on-LAN is enabled in its BIOS and network adapter settings."),
            new Border { Height = 10 },
            Row(Stack(Label("MAC address"), _wakeMac), Stack(Label("Last IP (optional, for other subnets)"), _wakeIp),
                WakeButton()),
            _wakeStatus)));

        // ── History ──
        _search.TextChanged += (_, _) => Filter();
        _missingOnly.Click += (_, _) => Filter();
        _grid.Columns.Add(Col("State", nameof(HistoryRow.State), 120));
        _grid.Columns.Add(Col("MAC address", nameof(HistoryRow.Mac), 150));
        _grid.Columns.Add(Col("Last IP", nameof(HistoryRow.LastIp), 120));
        _grid.Columns.Add(Col("Name", nameof(HistoryRow.Name), 180));
        _grid.Columns.Add(Col("Maker", nameof(HistoryRow.Vendor), 260));
        _grid.Columns.Add(Col("Device type", nameof(HistoryRow.Type), 140));
        var first = Col("First seen", nameof(HistoryRow.FirstSeen), 150); ((System.Windows.Data.Binding)first.Binding).StringFormat = "g";
        var last = Col("Last seen", nameof(HistoryRow.LastSeen), 150); ((System.Windows.Data.Binding)last.Binding).StringFormat = "g";
        _grid.Columns.Add(first); _grid.Columns.Add(last);
        _grid.MinHeight = 260; _grid.MaxHeight = 560; _grid.Margin = new Thickness(0, 10, 0, 0);
        _grid.SelectionChanged += (_, _) =>
        {
            if (_grid.SelectedItem is HistoryRow r) { _wakeMac.Text = r.Mac; _wakeIp.Text = r.LastIp; }
        };

        col.Children.Add(Card(Stack(
            Heading("Device history"),
            Muted("Every device with a real MAC address that a scan has found. New devices are flagged on the scan page; devices that stop answering show here as missing. Turn this off in Settings."),
            new Border { Height = 10 },
            Row(_search, Button("Forget selected", "", click: (_, _) => Forget(false)), Button("Forget all", null, click: (_, _) => Forget(true)), _missingOnly),
            _historyInfo,
            _grid)));
        _search.ToolTip = "Search by MAC, IP, name, maker or type";

        Content = Scroll(col);
    }

    private Button WakeButton()
    {
        var b = Button("Wake up", "\uE7E8", primary: true, click: async (_, _) => await WakeAsync());
        b.VerticalAlignment = VerticalAlignment.Bottom;
        return b;
    }

    public ToolsPage Refreshed()
    {
        _vm.ReloadKnown();
        var missing = _vm.MissingDevices.Select(d => d.Mac).ToHashSet();
        var online = _vm.RowsForExport(visibleOnly: false).Where(h => h.IsAlive && h.Mac != null).Select(h => h.Mac!).ToHashSet();
        _rows = _vm.Known.Devices.Values
            .Select(d => new HistoryRow(d.Mac, d.LastIp, d.Name ?? "", d.Vendor ?? "", d.Type ?? "", d.FirstSeen, d.LastSeen,
                missing.Contains(d.Mac) ? "Missing" : online.Contains(d.Mac) ? (d.FirstSeen > DateTime.Now.AddHours(-12) && d.FirstSeen == d.LastSeen ? "New" : "Online") : "Not in last scan"))
            .OrderBy(r => r.State switch { "Missing" => 0, "New" => 1, "Online" => 2, _ => 3 })
            .ThenBy(r => IpUtil.TryParse(r.LastIp, out var ip) ? ip : uint.MaxValue).ToList();
        Filter();
        return this;
    }

    private void Filter()
    {
        var q = _search.Text.Trim();
        var shown = _rows.Where(r => (_missingOnly.IsChecked != true || r.State == "Missing") &&
            (q.Length == 0 || $"{r.Mac} {r.LastIp} {r.Name} {r.Vendor} {r.Type}".Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
        _grid.ItemsSource = shown;
        int miss = _rows.Count(r => r.State == "Missing");
        _historyInfo.Text = _rows.Count == 0 ? "No devices recorded yet. Run a scan first."
            : $"{_rows.Count:N0} devices known" + (miss > 0 ? $" · {miss} missing from the last scan" : "") + (shown.Count != _rows.Count ? $" · {shown.Count} shown" : "");
    }

    private void Forget(bool all)
    {
        var macs = all ? _rows.Select(r => r.Mac).ToList() : _grid.SelectedItems.OfType<HistoryRow>().Select(r => r.Mac).ToList();
        if (macs.Count == 0) return;
        if (MessageBox.Show(Window.GetWindow(this), $"Forget {macs.Count} device(s)? They'll be flagged as new the next time they're seen.",
                            App.AppName, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        foreach (var m in macs) _vm.Known.Devices.Remove(m);
        SettingsStore.Save(_vm.Known);
        Refreshed();
    }

    private async Task WakeAsync()
    {
        if (!MacAddress.TryParse(_wakeMac.Text, out var mac)) { _wakeStatus.Text = "That doesn't look like a MAC address (12 hex digits)."; return; }
        uint? ip = IpUtil.TryParse(_wakeIp.Text.Trim(), out var v) ? v : null;
        int sent = await WakeOnLan.SendAsync(mac, ip);
        _wakeStatus.Text = sent > 0 ? $"Magic packet sent to {MacAddress.Format(mac)} ({sent} copies over every network). Give it a minute to start."
                                    : "Couldn't send the packet. Check that this PC is connected to a network.";
    }
}
