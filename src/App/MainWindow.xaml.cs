using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using MultiNetScanner.Services;
using MultiNetScanner.ViewModels;
using MultiNetScanner.Views;

namespace MultiNetScanner;

public partial class MainWindow : Window
{
    private readonly ScanViewModel _vm = new();
    private readonly ScanPage _scanPage;
    private LookupPage? _lookupPage;
    private ToolsPage? _toolsPage;
    private SettingsPage? _settingsPage;
    private AppSettings Settings => AppSettings.Current;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        _scanPage = new ScanPage(_vm);
        PageHost.Content = _scanPage;

        Width = Settings.WindowWidth; Height = Settings.WindowHeight;
        if (Settings.Maximized) WindowState = WindowState.Maximized;
        DetailsMenu.IsChecked = Settings.ShowDetails;
        CheckTheme();
        UpdateDbInfo();

        _vm.PropertyChanged += Vm_PropertyChanged;
        _vm.ScanFinished += () =>
        {
            if (!IsActive) FlashTaskbar();
        };

        InputBindings.Add(new KeyBinding(new RelayCommand(() => _scanPage.OpenScan()), Key.O, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayCommand(() => _scanPage.SaveScan()), Key.S, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayCommand(() => _scanPage.Export()), Key.E, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayCommand(() => _scanPage.OpenInExcel()), Key.E, ModifierKeys.Control | ModifierKeys.Shift));
        InputBindings.Add(new KeyBinding(new RelayCommand(() => { NavLookup.IsChecked = true; }), Key.L, ModifierKeys.Control));

        // A .mnscan file passed on the command line (e.g. double-clicked) opens straight away.
        var file = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(a => a.EndsWith(".mnscan", StringComparison.OrdinalIgnoreCase));
        if (file != null) Loaded += (_, _) => _scanPage.OpenScan(file);
    }

    public void UpdateDbInfo()
    {
        try
        {
            var db = OuiDatabase.Shared;
            DbInfo.Text = $"MAC database: {db.Count:N0} makers · {db.BuiltUtc:MMM yyyy}";
            DbInfo.ToolTip = $"{db.Origin}\nBuilt {db.BuiltUtc:yyyy-MM-dd} from {db.Sources}\nSHA-256 {db.Sha256}";
        }
        catch (Exception ex) { DbInfo.Text = "MAC database unavailable"; DbInfo.ToolTip = ex.Message; }
    }

    private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ScanViewModel.Progress):
            case nameof(ScanViewModel.IsScanning):
            case nameof(ScanViewModel.IsPaused):
                Taskbar.ProgressState = !_vm.IsScanning ? TaskbarItemProgressState.None
                    : _vm.IsPaused ? TaskbarItemProgressState.Paused : TaskbarItemProgressState.Normal;
                Taskbar.ProgressValue = _vm.Progress;
                break;
        }
    }

    private void FlashTaskbar()
    {
        Taskbar.ProgressState = TaskbarItemProgressState.Normal;
        Taskbar.ProgressValue = 1;
        Activated += ClearFlash;
        void ClearFlash(object? s, EventArgs e) { Taskbar.ProgressState = TaskbarItemProgressState.None; Activated -= ClearFlash; }
    }

    // ── Navigation ────────────────────────────────────────────────────────────

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (PageHost == null || sender is not RadioButton { Tag: string tag }) return;
        PageHost.Content = tag switch
        {
            "lookup" => _lookupPage ??= new LookupPage(this),
            "tools" => (_toolsPage ??= new ToolsPage(_vm)).Refreshed(),
            "settings" => (_settingsPage ??= new SettingsPage(_vm)).Refreshed(),
            _ => _scanPage,
        };
    }

    public void ShowScanPage() => NavScan.IsChecked = true;

    // ── Menu ──────────────────────────────────────────────────────────────────

    private void OpenScan_Click(object sender, RoutedEventArgs e) { ShowScanPage(); _scanPage.OpenScan(); }
    private void SaveScan_Click(object sender, RoutedEventArgs e) => _scanPage.SaveScan();
    private void Export_Click(object sender, RoutedEventArgs e) => _scanPage.Export();
    private void OpenInExcel_Click(object sender, RoutedEventArgs e) => _scanPage.OpenInExcel();
    private void ImportReport_Click(object sender, RoutedEventArgs e) { ShowScanPage(); _scanPage.ImportReport(); }

    private void Demo_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsScanning) return;
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Multi-Net Scanner demo office.mnscan");
        using (var src = typeof(App).Assembly.GetManifestResourceStream("MultiNetScanner.demo-office.mnscan")!)
        using (var dst = System.IO.File.Create(path)) src.CopyTo(dst);
        ShowScanPage();
        var keepTargets = _vm.Targets; // the demo's made-up networks shouldn't replace the user's list
        _scanPage.OpenScan(path);
        _vm.Targets = keepTargets;
        _vm.Status = "Showing a made-up office network. Press Scan to scan your own networks again.";
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
    private void Clear_Click(object sender, RoutedEventArgs e) { if (_vm.IsIdle) { _vm.Clear(); _vm.Status = "Cleared."; } }

    private void DetailsMenu_Click(object sender, RoutedEventArgs e)
    {
        Settings.ShowDetails = DetailsMenu.IsChecked;
        _scanPage.ShowDetails(Settings.ShowDetails);
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string theme })
        {
            Settings.Theme = theme;
            App.ApplyTheme(theme);
            CheckTheme();
            Settings.Save();
        }
    }

    private void CheckTheme()
    {
        ThemeSystem.IsChecked = Settings.Theme is not ("Light" or "Dark");
        ThemeLight.IsChecked = Settings.Theme == "Light";
        ThemeDark.IsChecked = Settings.Theme == "Dark";
    }

    private void Link_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string suffix }) OpenUrl(App.RepoUrl + suffix);
    }

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    private void GettingStarted_Click(object sender, RoutedEventArgs e) => InfoDialog.Show(this, "Getting started", """
        1.  Pick what to scan. Press "My networks" to add the networks this PC is on, or type any mix of
            ranges, one per line:
              192.168.1.0/24        10.0.0.1-10.0.3.254      172.16.5.*
              192.168.1.10-50       printer.local            10.1.0.0 255.255.0.0
            Every line is scanned at the same time.

        2.  Choose a profile. Fast skips the slow checks, Standard is a good default, Deep checks 141 ports
            and pings 3 times so you can see packet loss.

        3.  Press Scan (F5). Devices appear as they're found. Stop with Esc, or pause and carry on later.

        4.  Click a device to see everything that was found, then open it in a browser, its shared folders,
            Remote Desktop, SSH and more. Right-click for Wake-on-LAN, rescan, copy, comments and remote
            restart/shutdown.

        5.  Use the chips above the list to show only cameras, printers, phones and so on. "New" shows devices
            this PC hasn't seen on the network before.

        6.  Export to Excel (CSV), an HTML report, JSON, XML or plain text, or save the whole scan to open later.

        The Lookup page finds the maker of any MAC address with no internet needed.
        Tools has Wake-on-LAN by MAC and the history of every device ever seen.
        Settings has every scan option, including scan agents and CPU cores.
        """);

    private void CliHelp_Click(object sender, RoutedEventArgs e) => InfoDialog.Show(this, "Command-line options", Cli.Help, mono: true);

    private void About_Click(object sender, RoutedEventArgs e)
    {
        var v = typeof(App).Assembly.GetName().Version;
        var db = OuiDatabase.Shared;
        InfoDialog.Show(this, "About", $"""
            {App.AppName}  {v?.ToString(3)}

            Finds every device on any number of networks at once, and tells you what each one is.

            MAC database: {db.Count:N0} maker blocks, built {db.BuiltUtc:yyyy-MM-dd}
            Sources: {db.Sources}
            ({db.Origin})

            Free and open source under the MIT license.
            MAC data: IEEE Registration Authority, Wireshark manuf (GPL-2.0, data only) and maclookup.app.
            {App.RepoUrl}
            """);
    }

    // ── Window state ──────────────────────────────────────────────────────────

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_vm.IsScanning) _vm.Stop();
        Settings.Maximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal) { Settings.WindowWidth = Width; Settings.WindowHeight = Height; }
        Settings.Save();
        base.OnClosing(e);
    }
}
