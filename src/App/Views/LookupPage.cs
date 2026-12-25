using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static MultiNetScanner.Views.PageKit;

namespace MultiNetScanner.Views;

/// <summary>Offline MAC address / maker lookup, plus information about (and updates to) the MAC database.</summary>
public sealed class LookupPage : UserControl
{
    public sealed record Row(string Query, string Prefix, string Maker, string Short, string Country, string Block, string Type, string Note);

    private readonly MainWindow _main;
    private readonly TextBox _input = new() { AcceptsReturn = true, MinHeight = 64, MaxHeight = 160, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontSize = 14 };
    private readonly DataGrid _grid = PageKit.Grid();
    private readonly TextBlock _summary = Muted("");
    private readonly TextBlock _dbText = new() { TextWrapping = TextWrapping.Wrap, LineHeight = 21 };
    private readonly TextBlock _dbTypes = Muted("");
    private readonly TextBlock _updateStatus = Muted("");
    private readonly Button _update, _revert;
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private CancellationTokenSource? _updateCts;

    public LookupPage(MainWindow main)
    {
        _main = main;
        var col = Column(1200);
        col.HorizontalAlignment = HorizontalAlignment.Stretch;
        col.Children.Add(Title("MAC lookup"));
        col.Children.Add(Subtitle("Find the maker of any network device from its MAC address, or search makers by name. Works offline."));

        _input.Margin = new Thickness(0, 4, 0, 8);
        _input.TextChanged += (_, _) => { _debounce.Stop(); _debounce.Start(); };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Run(); };
        _grid.Columns.Add(Col("You typed", nameof(Row.Query), 150));
        _grid.Columns.Add(Col("Block", nameof(Row.Prefix), 130));
        _grid.Columns.Add(Col("Maker", nameof(Row.Maker), 340));
        _grid.Columns.Add(Col("Short name", nameof(Row.Short), 190));
        _grid.Columns.Add(Col("Country", nameof(Row.Country), 130));
        _grid.Columns.Add(Col("Device type", nameof(Row.Type), 150));
        _grid.Columns.Add(Col("Registry", nameof(Row.Block), 120));
        _grid.Columns.Add(Col("Note", nameof(Row.Note), 200));
        _grid.MinHeight = 220; _grid.MaxHeight = 460;
        _grid.Margin = new Thickness(0, 8, 0, 0);
        var copy = new MenuItem { Header = "Copy" };
        copy.Click += (_, _) =>
        {
            var rows = _grid.SelectedItems.OfType<Row>().Select(r => $"{r.Query}\t{r.Prefix}\t{r.Maker}\t{r.Country}\t{r.Type}");
            MultiNetScanner.Services.ClipboardText.Set(string.Join(Environment.NewLine, rows));
        };
        _grid.ContextMenu = new ContextMenu { Items = { copy } };

        col.Children.Add(Card(Stack(
            Label("MAC addresses or maker names (one per line, or paste a whole list)"),
            _input,
            Muted("Any format works: 00:1A:2B:3C:4D:5E, 00-1a-2b-3c-4d-5e, 001A.2B3C.4D5E, or just the first 6 digits. Type a name like “Hikvision” to list its blocks."),
            _summary,
            _grid)));

        _update = Button("Download updated companion database", "", primary: true, click: async (_, _) => await UpdateAsync());
        _revert = Button("Use the built-in copy", "", click: (_, _) => Revert());
        col.Children.Add(Card(Stack(
            Heading("MAC database"),
            _dbText,
            new Border { Height = 8 },
            _dbTypes,
            new Border { Height = 12 },
            Row(_update, _revert),
            _updateStatus)));

        Content = Scroll(col);
        ShowDbInfo();
        Loaded += (_, _) => _input.Focus();
    }

    private void Run()
    {
        var db = OuiDatabase.Shared;
        var rows = new List<Row>();
        var lines = _input.Text.Split(['\n', '\r', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var raw in lines.Take(5000))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (MacAddress.TryParse(line, out var mac))
            {
                var note = MacAddress.IsMulticast(mac) ? "Multicast/group address" : MacAddress.IsLocallyAdministered(mac) ? "Private (randomized) address: no maker" : "";
                var info = db.Lookup(mac);
                // An unregistered private or group address says why in the Maker column: the Note column can be off-screen.
                var unknown = MacAddress.IsMulticast(mac) ? "Multicast/group address: no maker" : MacAddress.IsLocallyAdministered(mac) ? "Private (randomized) address: no maker" : "Not registered";
                rows.Add(info == null ? new Row(line, "", unknown, "", "", "", "", note) : ToRow(line, FormatBlock(mac, info.PrefixBits), info, note));
            }
            else if (db.LookupPrefix(line) is { } pinfo)
            {
                rows.Add(ToRow(line, line.ToUpperInvariant(), pinfo, ""));
            }
            else if (line.Length >= 2)
            {
                foreach (var (prefix, info) in db.Search(line, 1000)) rows.Add(ToRow(line, prefix, info, ""));
            }
        }
        _grid.ItemsSource = rows;
        _summary.Text = lines.Length == 0 ? "" : rows.Count == 0 ? "No matches." : $"{rows.Count:N0} result{(rows.Count == 1 ? "" : "s")}" + (rows.Count >= 1000 ? " (first 1,000 shown; be more specific)" : "");
    }

    private static string FormatBlock(ulong mac, int bits) => OuiDatabase.FormatPrefix(mac >> (48 - bits), bits);

    private static Row ToRow(string query, string prefix, OuiInfo i, string note) => new(
        query, prefix, i.IsPrivateListing ? "Private listing (maker asked IEEE to hide its name)" : i.Vendor, i.ShortName, i.Country,
        i.BlockName, i.Type == DeviceType.Unknown ? "" : DeviceTypes.Name(i.Type) + (i.StrongType ? "" : " (likely)"), note);

    private void ShowDbInfo()
    {
        var db = OuiDatabase.Shared;
        _dbText.Text = $"{db.Count:N0} maker blocks, built {db.BuiltUtc:d MMMM yyyy}\n" +
                       $"Sources: {db.Sources}\n" +
                       $"In use: {db.Origin}\n" +
                       $"SHA-256: {db.Sha256}";
        var types = db.CountByType().Where(kv => kv.Key != DeviceType.Unknown).OrderByDescending(kv => kv.Value).Take(14)
                      .Select(kv => $"{DeviceTypes.Name(kv.Key)} {kv.Value:N0}");
        _dbTypes.Text = "Blocks with a known device type: " + string.Join(" · ", types);
        _revert.Visibility = Services.SettingsStore.CompanionMacDb != null ? Visibility.Visible : Visibility.Collapsed;
        _main.UpdateDbInfo();
    }

    private async Task UpdateAsync()
    {
        if (_updateCts != null) { _updateCts.Cancel(); return; }
        var newPath = Services.SettingsStore.NewMacDbPath();
        if (Services.SettingsStore.CompanionMacDb == null && MessageBox.Show(Window.GetWindow(this),
                "Download updated companion database?\n\nThe newest MAC maker lists (IEEE, Wireshark, maclookup.app) are saved as a separate file that the app uses " +
                "instead of its built-in copy. Keep it with the app's data.\n\n" +
                $"File name:  {Path.GetFileName(newPath)}\n" +
                "File type:  .db (SQLite database)\n" +
                $"Folder:  {Path.GetDirectoryName(newPath)}\n\n" +
                "Later updates add a newer file with a later date; the app always uses the newest one. \"Use the built-in copy\" deletes them.",
                App.AppName, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _updateCts = new CancellationTokenSource();
        _update.Content = "Cancel";
        var before = OuiDatabase.Shared.Count;
        try
        {
            var progress = new Progress<string>(s => _updateStatus.Text = s);
            OuiDatabase.UserDbPath = newPath;
            var result = await OuiBuilder.UpdateUserDatabaseAsync(progress, _updateCts.Token);
            Services.SettingsStore.Remember(Services.SettingsStore.DataFolder, Services.SettingsStore.MacDbName, Services.SettingsStore.FileKind.MacDatabase);
            OuiDatabase.Reload();
            int diff = OuiDatabase.Shared.Count - before;
            _updateStatus.Text = $"Updated: {OuiDatabase.Shared.Count:N0} blocks ({(diff >= 0 ? "+" : "")}{diff:N0}). Downloaded from IEEE, Wireshark and maclookup.app.";
        }
        catch (OperationCanceledException) { _updateStatus.Text = "Update cancelled. The current database is still in use."; }
        catch (Exception ex) { _updateStatus.Text = $"Couldn't update: {ex.Message}. The current database is still in use."; }
        finally
        {
            _updateCts = null;
            OuiDatabase.UserDbPath = Services.SettingsStore.CompanionMacDb;
            _update.Content = Row(Styled(new TextBlock { Text = "", Margin = new Thickness(0, 0, 8, 0), FontSize = 14, Foreground = System.Windows.Media.Brushes.White }, "Icon"), new TextBlock { Text = "Update from the internet" });
            ShowDbInfo();
            Run();
        }
    }

    private void Revert()
    {
        try { Services.SettingsStore.DeleteMacDbs(); } catch (Exception ex) { _updateStatus.Text = ex.Message; return; }
        OuiDatabase.UserDbPath = null;
        OuiDatabase.Reload();
        _updateStatus.Text = "Switched back to the copy built into the app.";
        ShowDbInfo();
        Run();
    }
}
