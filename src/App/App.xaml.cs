using System.Windows;
using System.Windows.Threading;

namespace MultiNetScanner;

public partial class App : Application
{
    public const string AppName = "D.Orlo's Multi-Net Scanner";
    public const string RepoUrl = "https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner";

    protected override void OnStartup(StartupEventArgs e)
    {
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
        if (!_watching)
        {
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
