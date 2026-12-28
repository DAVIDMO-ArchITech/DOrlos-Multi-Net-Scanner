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
    private readonly ScanWorkspace _ws = new();
    /// <summary>One Scan page per scan plan (tab), made the first time the tab is opened.</summary>
    private readonly Dictionary<ScanViewModel, ScanPage> _pages = new();
    private LookupPage? _lookupPage;
    private ToolsPage? _toolsPage;
    private SettingsPage? _settingsPage;
    private AppSettings Settings => AppSettings.Current;

    /// <summary>The scan plan whose tab is open.</summary>
    private ScanViewModel _vm => _ws.Current;
    private ScanPage _scanPage => PageFor(_ws.Current);

    private ScanPage PageFor(ScanViewModel vm)
    {
        if (!_pages.TryGetValue(vm, out var page)) _pages[vm] = page = new ScanPage(vm);
        return page;
    }

    /// <summary>Every scan plan reports to the taskbar, even one whose tab was never opened ("Start every scan plan tab with this one").</summary>
    private readonly HashSet<ScanViewModel> _hooked = new();
    private void HookTabs()
    {
        foreach (var vm in _ws.Tabs.Where(t => _hooked.Add(t)))
        {
            vm.PropertyChanged += Vm_PropertyChanged;
            vm.ScanFinished += () => { if (!IsActive && !_ws.AnyScanning) FlashTaskbar(); };
        }
        foreach (var gone in _hooked.Where(t => !_ws.Tabs.Contains(t)).ToList())
        {
            gone.PropertyChanged -= Vm_PropertyChanged;
            _hooked.Remove(gone);
            _pages.Remove(gone);
        }
    }

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _ws;
        PageHost.Content = _scanPage;
        HookTabs();
        _ws.Tabs.CollectionChanged += (_, _) => HookTabs();
        _ws.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(ScanWorkspace.Current)) return;
            var page = _scanPage;
            page.ApplyColumnVisibility();
            if (NavScan.IsChecked == true) PageHost.Content = page;
            else NavScan.IsChecked = true;
            UpdateTaskbar();
        };
        _ws.TabsReplaced += () =>
        {
            HookTabs();
            PageHost.Content = _scanPage;
            NavScan.IsChecked = true;
        };

        Width = Settings.WindowWidth; Height = Settings.WindowHeight;
        if (Settings.Maximized) WindowState = WindowState.Maximized;
        CheckTheme();
        UpdateDbInfo();


        InputBindings.Add(new KeyBinding(new RelayCommand(() => _scanPage.OpenScan()), Key.O, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayCommand(() => _scanPage.SaveScan()), Key.S, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayCommand(() => _scanPage.Export()), Key.E, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayCommand(() => _scanPage.OpenInExcel()), Key.E, ModifierKeys.Control | ModifierKeys.Shift));
        InputBindings.Add(new KeyBinding(new RelayCommand(() => { NavLookup.IsChecked = true; }), Key.L, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayCommand(() => { ShowScanPage(); _scanPage.Report(); }), Key.P, ModifierKeys.Control));
        PreviewMouseLeftButtonDown += (_, e) => { if (PageHost.Content is ScanPage page) page.DeselectIfClear(e.OriginalSource as DependencyObject); };

        // A .mnscan file passed on the command line (e.g. double-clicked) opens straight away.
        var file = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(a => a.EndsWith(".mnscan", StringComparison.OrdinalIgnoreCase));
        if (file != null) Loaded += (_, _) => _scanPage.OpenScan(file);
    }

    public void UpdateDbInfo()
    {
        try
        {
            var db = OuiDatabase.Shared;
            DbInfo.Text = $"MAC database: {db.Count:N0} blocks · {db.MakerCount:N0} makers · {db.BuiltUtc:MMM yyyy}";
            DbInfo.ToolTip = $"{db.Origin}\nBuilt {db.BuiltUtc:yyyy-MM-dd} from {db.Sources}\nSHA-256 {db.Sha256}";
        }
        catch (Exception ex) { DbInfo.Text = "MAC database unavailable"; DbInfo.ToolTip = ex.Message; }
    }

    private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ScanViewModel.IsScanning):
                // Starting a scan makes room for the results: the menu slides away until its arrow is pressed.
                if (sender is ScanViewModel { IsScanning: true }) SetNav(false);
                UpdateTaskbar();
                break;
            case nameof(ScanViewModel.Progress):
            case nameof(ScanViewModel.IsPaused):
                UpdateTaskbar();
                break;
        }
    }

    /// <summary>The taskbar shows every running scan plan together: the average of their progress.</summary>
    private void UpdateTaskbar()
    {
        var running = _ws.Tabs.Where(t => t.IsScanning).ToList();
        Taskbar.ProgressState = running.Count == 0 ? TaskbarItemProgressState.None
            : running.All(t => t.IsPaused) ? TaskbarItemProgressState.Paused : TaskbarItemProgressState.Normal;
        Taskbar.ProgressValue = running.Count == 0 ? 0 : running.Average(t => t.Progress);
    }

    // ── Scan plan tabs ────────────────────────────────────────────────────────

    private void Tab_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ScanViewModel vm })
        {
            if (e.ClickCount == 2) { Rename(vm); return; }
            _ws.Current = vm;
            if (NavScan.IsChecked != true) NavScan.IsChecked = true;
        }
    }

    private void AddTab_Click(object sender, MouseButtonEventArgs e) => InterfaceSelector(sender as FrameworkElement ?? TabStrip);
    private void AddPlan_Click(object sender, RoutedEventArgs e) => InterfaceSelector(TabStrip);

    /// <summary>
    /// The Interface Selector: a plain list of this PC's adapters with an icon for each kind. Picking one adds a tab for
    /// it and closes the list; clicking away adds nothing.
    /// </summary>
    internal ContextMenu InterfaceSelector(FrameworkElement anchor)
    {
        var nets = LocalNetworks.Get();
        var adapters = nets.GroupBy(n => n.AdapterName, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        var menu = new ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var a in adapters)
        {
            var icon = new TextBlock { Text = LocalNetworks.Glyph(LocalNetworks.Kind(a)), FontSize = 15 };
            icon.SetResourceReference(StyleProperty, "Icon");
            var detail = new TextBlock { Text = $"{a.AdapterName} · {IpUtil.ToText(a.Address)}/{a.Prefix}", FontSize = 11 };
            detail.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            var header = new StackPanel { Children = { new TextBlock { Text = LocalNetworks.ShortName(a, adapters) }, detail } };
            var item = new MenuItem { Header = header, Icon = icon, Tag = a.AdapterName, ToolTip = a.Description, Padding = new Thickness(8, 6, 8, 6) };
            item.Click += (_, _) => { _ws.AddTab(a.AdapterName); if (NavScan.IsChecked != true) NavScan.IsChecked = true; };
            menu.Items.Add(item);
        }
        if (adapters.Count == 0) menu.Items.Add(new MenuItem { Header = "No connected network adapters", IsEnabled = false });
        menu.IsOpen = true;
        return menu;
    }

    private void CloseTab_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement { DataContext: ScanViewModel vm }) Close(vm);
    }

    private void ClosePlan_Click(object sender, RoutedEventArgs e) => Close(_vm);
    private void RenamePlan_Click(object sender, RoutedEventArgs e) => Rename(_vm);

    private void Close(ScanViewModel vm)
    {
        if (vm.IsFirst) { _vm.Status = "The first scan plan stays open. Close the others, or rename this one."; return; }
        if (vm.IsScanning) { _vm.Status = $"{vm.Name} is scanning. Stop it first, then close it."; return; }
        if (vm.HasResults && MessageBox.Show(this, $"Close {vm.Name}? Its results will be cleared (save or export them first if you need them).",
                App.AppName, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        _ws.CloseTab(vm);
    }

    private void Rename(ScanViewModel vm)
    {
        var name = InputDialog.Ask(this, "Rename scan plan", "Name for this scan plan:", vm.Name, "Rename");
        if (name != null) vm.Name = name;
    }

    private void OpenBook_Click(object sender, RoutedEventArgs e)
    {
        if (_ws.AnyScanning) { _vm.Status = "Stop the running scans, then open a Settings PlanBook."; return; }
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Open a Settings PlanBook", Filter = $"Settings PlanBook (*{SettingsPlanBook.Extension})|*{SettingsPlanBook.Extension}|All files|*.*",
            InitialDirectory = System.IO.Directory.Exists(Settings.LastFolder) ? Settings.LastFolder : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != true) return;
        if (_ws.Tabs.Any(t => t.HasResults) && MessageBox.Show(this, "Opening a Settings PlanBook replaces your settings and scan plans, and clears the plans' results. Device comments and history are kept. Continue?",
                App.AppName, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        try
        {
            _ws.OpenBook(dlg.FileName);
            Settings.LastFolder = System.IO.Path.GetDirectoryName(dlg.FileName) ?? "";
            App.ApplyTheme(Settings.Theme);
            CheckTheme();
            foreach (var page in _pages.Values) page.ApplyColumnVisibility();
            _vm.Status = $"Opened the Settings PlanBook {System.IO.Path.GetFileName(dlg.FileName)}: {_ws.Tabs.Count} scan plan{(_ws.Tabs.Count == 1 ? "" : "s")}.";
        }
        catch (Exception ex) { MessageBox.Show(this, $"Couldn't open that Settings PlanBook:\n\n{ex.Message}", App.AppName, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void SaveBook_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save the Settings PlanBook", Filter = $"Settings PlanBook (*{SettingsPlanBook.Extension})|*{SettingsPlanBook.Extension}",
            FileName = SettingsPlanBook.DefaultFileName,
            InitialDirectory = System.IO.Directory.Exists(Settings.LastFolder) ? Settings.LastFolder : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            _ws.SaveBook(dlg.FileName);
            Settings.LastFolder = System.IO.Path.GetDirectoryName(dlg.FileName) ?? "";
            _vm.Status = $"Saved the Settings PlanBook ({_ws.Tabs.Count} scan plan{(_ws.Tabs.Count == 1 ? "" : "s")}) to {dlg.FileName}. SNMP communities and passwords aren't saved in it.";
        }
        catch (Exception ex) { MessageBox.Show(this, $"Couldn't save:\n\n{ex.Message}", App.AppName, MessageBoxButton.OK, MessageBoxImage.Warning); }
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
        TabStrip.Visibility = tag == "scan" ? Visibility.Visible : Visibility.Collapsed;
        PageHost.Content = tag switch
        {
            "lookup" => _lookupPage ??= new LookupPage(this),
            "tools" => (_toolsPage ??= new ToolsPage(_ws)).Refreshed(),
            "settings" => (_settingsPage ??= new SettingsPage(_ws)).Refreshed(),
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
        _scanPage.OpenScan(path, restoreTargets: false); // the demo's made-up networks shouldn't replace the user's list
        _vm.Status = "Showing a made-up office network. Press Scan to scan your own networks again.";
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
    private void Clear_Click(object sender, RoutedEventArgs e) { if (_vm.IsIdle) { _vm.Clear(); _vm.Status = "Cleared."; } }

    private void Report_Click(object sender, RoutedEventArgs e) { ShowScanPage(); _scanPage.Report(); }
    private void NavReport_Click(object sender, RoutedEventArgs e) { NavReport.IsChecked = false; ShowScanPage(); _scanPage.Report(); }

    // ── Left menu: open until a scan starts, then hidden until its arrow is pressed ──

    private bool _navOpen = true;
    private const double NavWidth = 200;

    private void NavToggle_Click(object sender, RoutedEventArgs e) => SetNav(!_navOpen);
    private void NavMenu_Click(object sender, RoutedEventArgs e) => SetNav(NavMenu.IsChecked);

    public void SetNav(bool open)
    {
        NavMenu.IsChecked = open;
        if (open == _navOpen) return;
        _navOpen = open;
        // The arrow points the way the menu will move when clicked.
        NavToggleGlyph.Text = open ? "\uE76B" : "\uE76C";
        NavToggle.ToolTip = open ? "Hide the menu" : "Show the menu";
        var anim = new System.Windows.Media.Animation.DoubleAnimation(open ? NavWidth : 0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut },
        };
        NavPane.BeginAnimation(WidthProperty, anim);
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
            MAC data: IEEE Registration Authority, Wireshark manuf (GPL-2.0, data only) and runZero mac-tracker (MIT).
            {App.RepoUrl}
            """);
    }

    // ── Window state ──────────────────────────────────────────────────────────

    protected override void OnClosing(CancelEventArgs e)
    {
        _ws.StopAll();
        Settings.Maximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal) { Settings.WindowWidth = Width; Settings.WindowHeight = Height; }
        Settings.Save();
        base.OnClosing(e);
    }
}
