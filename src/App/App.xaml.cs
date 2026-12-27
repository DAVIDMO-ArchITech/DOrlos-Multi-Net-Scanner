using System.Windows;
using System.Windows.Threading;

namespace MultiNetScanner;

public partial class App : Application
{
    public const string AppName = "D.Orlo's Multi-Net Scanner";
    public const string RepoUrl = "https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner";

    protected override void OnStartup(StartupEventArgs e)
    {
        // The app is in English, and WPF shows en-US formats whatever the Windows language: files, reports and the
        // command line use the same, so a German or French PC doesn't write "1,5" or a time with no AM/PM in an English report.
        var english = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = english;
        System.Globalization.CultureInfo.CurrentCulture = english;
        Services.SettingsStore.RenameOldFiles();
        // "Download updated companion database" keeps its file here; the newest one is used.
        OuiDatabase.UserDbPath = Services.SettingsStore.CompanionMacDb;
        _ = Services.ReportDesigns.Current; // PDF exports use the design picked in the report designer
        // Command-line mode: scan, write a file, exit (no window).
        if (Services.Cli.IsCliRequest(e.Args))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int code = Services.Cli.Run(e.Args);
            Shutdown(code);
            return;
        }
        DispatcherUnhandledException += OnUnhandledException;
        // A file the app made earlier is gone: ask before starting over. Keep the app alive while those questions show.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        ApplyTheme("System");
        Services.MissingFiles.CheckSettings();
        ApplyTheme(Services.AppSettings.Current.Theme);
        Services.MissingFiles.CheckOthers(Services.AppSettings.Current.TrackNewDevices);
        OuiDatabase.UserDbPath = Services.SettingsStore.CompanionMacDb;
        ShutdownMode = ShutdownMode.OnLastWindowClose;
        base.OnStartup(e);
        new MainWindow().Show();
    }

    public static void ApplyTheme(string theme)
    {
        Current.ThemeMode = theme switch
        {
            "Light" => ThemeMode.Light,
            "Dark" => ThemeMode.Dark,
            _ => ThemeMode.System,
        };
        _theme = theme;
        bool dark = theme == "Dark" || theme != "Light" && SystemIsDark();
        foreach (var (key, color) in DeepDark)
        {
            if (dark) Current.Resources[key] = Frozen(color);
            else Current.Resources.Remove(key);
        }
        _dark = dark;
        foreach (Window w in Current.Windows) Chrome(w);
        if (!_watching)
        {
            // Every window as it opens: dialogs, the Report Creator, the main window.
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((o, _) => { if (o is Window w) Chrome(w); }));
            // Follow Windows switching between light and dark while the app runs (System theme only).
            _watching = true;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, e) =>
            {
                if (e.Category == Microsoft.Win32.UserPreferenceCategory.General && _theme is not ("Light" or "Dark"))
                    Current.Dispatcher.BeginInvoke(() => ApplyTheme(_theme));
            };
        }
    }

    private static string _theme = "System";
    private static bool _dark;

    /// <summary>
    /// Fluent windows are see-through, with Windows' backdrop showing behind the menu bar, the left menu and the tabs,
    /// and Windows draws the title bar: in the deep dark both are painted near-black too. Light mode gets them back.
    /// </summary>
    private static void Chrome(Window w)
    {
        if (_dark) w.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "ApplicationBackgroundBrush");
        else w.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
        var hwnd = new System.Windows.Interop.WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero) return;
        // COLORREF is 0x00BBGGRR; DWMWA_COLOR_DEFAULT puts Windows' own colour back.
        int caption = _dark ? 0x000C0C0C : unchecked((int)0xFFFFFFFF);
        try
        {
            _ = DwmSetWindowAttribute(hwnd, DwmCaptionColor, ref caption, sizeof(int));
            _ = DwmSetWindowAttribute(hwnd, DwmBorderColor, ref caption, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    private const int DwmBorderColor = 34, DwmCaptionColor = 35;   // Windows 11 22000 and later; ignored before

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    private static bool _watching;

    // A deeper, richer dark than Fluent's: near-black chrome, a dark page and darker cards, so the cyan accent and the
    // white text stand out instead of sitting on mid-grey. The translucent fills (controls, rows, hovers) are white at
    // a low opacity, so they darken with these by themselves. Light mode keeps Fluent's colours.
    private static readonly (string Key, string Color)[] DeepDark =
    [
        ("ApplicationBackgroundBrush", "#0C0C0C"),          // window, menu bar, left menu
        ("SolidBackgroundFillColorBaseBrush", "#0C0C0C"),
        ("LayerFillColorDefaultBrush", "#141414"),          // the page and the status bar
        ("CardBackgroundFillColorDefaultBrush", "#1F1F1F"), // cards: the scan box, the details panel
    ];

    private static System.Windows.Media.SolidColorBrush Frozen(string hex)
    {
        var b = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    private static bool SystemIsDark()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return true; }
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(MainWindow, $"Something went wrong:\n\n{e.Exception.Message}", AppName,
                        MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
