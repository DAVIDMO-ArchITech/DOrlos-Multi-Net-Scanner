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
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(MainWindow, $"Something went wrong:\n\n{e.Exception.Message}", AppName,
                        MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
