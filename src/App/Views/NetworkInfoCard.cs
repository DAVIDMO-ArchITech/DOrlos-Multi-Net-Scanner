using System.Windows;
using System.Windows.Controls;
using static MultiNetScanner.Views.PageKit;

namespace MultiNetScanner.Views;

/// <summary>"This PC's networks": adapters (like ipconfig /all) and routes (like route print), read without admin.</summary>
public sealed class NetworkInfoCard
{
    public sealed record AdapterRow(string Name, string Kind, string Speed, string Addresses, string Gateway, string Dns, string Dhcp, string Mac);
    public sealed record RouteRow(string Destination, string Via, string Adapter, int Metric);

    private readonly DataGrid _adapters = PageKit.Grid();
    private readonly DataGrid _routes = PageKit.Grid();
    private readonly CheckBox _allRoutes = new() { Content = "Show every route (including IPv6 and host routes)", Margin = new Thickness(0, 8, 0, 0) };

    public UIElement View { get; }

    public NetworkInfoCard()
    {
        _adapters.Columns.Add(Col("Adapter", nameof(AdapterRow.Name), 170));
        _adapters.Columns.Add(Col("Kind", nameof(AdapterRow.Kind), 90));
        _adapters.Columns.Add(Col("Speed", nameof(AdapterRow.Speed), 80));
        _adapters.Columns.Add(Col("Addresses", nameof(AdapterRow.Addresses), 260, star: true));
        _adapters.Columns.Add(Col("Gateway", nameof(AdapterRow.Gateway), 120));
        _adapters.Columns.Add(Col("DNS servers", nameof(AdapterRow.Dns), 160));
        _adapters.Columns.Add(Col("DHCP server", nameof(AdapterRow.Dhcp), 110));
        _adapters.Columns.Add(Col("MAC address", nameof(AdapterRow.Mac), 140));
        _adapters.MaxHeight = 220;
        _routes.Columns.Add(Col("Network", nameof(RouteRow.Destination), 220));
        _routes.Columns.Add(Col("Reached via", nameof(RouteRow.Via), 220));
        _routes.Columns.Add(Col("Adapter", nameof(RouteRow.Adapter), 200, star: true));
        _routes.Columns.Add(Col("Metric", nameof(RouteRow.Metric), 70));
        _routes.MaxHeight = 220; _routes.Margin = new Thickness(0, 8, 0, 0);
        _allRoutes.Click += (_, _) => Refresh();

        View = Card(Stack(
            Heading("This PC's networks"),
            Muted("Every adapter that's up, with its gateway, DNS and DHCP servers, and the routes that decide which network traffic leaves through. Read from Windows; nothing is sent."),
            new Border { Height = 8 },
            Row(Button("Refresh", "\uE72C", click: (_, _) => Refresh())),
            _adapters, _allRoutes, _routes));
        Refresh();
    }

    private void Refresh()
    {
        var adapters = WindowsNetInfo.Adapters();
        _adapters.ItemsSource = adapters.Select(a => new AdapterRow(a.Name, a.KindText, a.SpeedText, string.Join(", ", a.Addresses),
            string.Join(", ", a.Gateways), string.Join(", ", a.DnsServers), string.Join(", ", a.DhcpServers), a.Mac == 0 ? "" : MacAddress.Format(a.Mac))).ToList();
        var names = adapters.Where(a => a.Index >= 0).GroupBy(a => a.Index).ToDictionary(g => g.Key, g => g.First().Name);
        var routes = WindowsNetInfo.Routes().Where(r => names.ContainsKey(r.InterfaceIndex));
        if (_allRoutes.IsChecked != true)
            routes = routes.Where(r => r.Destination.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && r.PrefixLength is > 0 and < 32 or 0
                                       && !r.Destination.ToString().StartsWith("224.") && !r.Destination.ToString().StartsWith("127."));
        _routes.ItemsSource = routes.OrderBy(r => r.PrefixLength == 0 ? 0 : 1).ThenBy(r => r.Metric)
            .Select(r => new RouteRow(r.IsDefault ? "Everything else (default route)" : $"{r.Destination}/{r.PrefixLength}",
                r.IsOnLink ? "Directly attached" : $"Gateway {r.NextHop}", names[r.InterfaceIndex], r.Metric)).ToList();
    }
}
