using System.Windows;
using System.Windows.Threading;

namespace MultiNetScanner;

public partial class App : Application
{
    public const string AppName = "D.Orlo's Multi-Net Scanner";
    public const string RepoUrl = "https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner";

    protected override void OnStartup(StartupEventArgs e)
    {
        // "Update from the internet" keeps its newer MAC database here, as it always has.
        OuiDatabase.UserDbPath = System.IO.Path.Combine(Services.AppSettings.Folder, "oui.db");
        // Command-line mode: scan, write a file, exit (no window).
        if (Services.Cli.IsCliRequest(e.Args))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int code = Services.Cli.Run(e.Args);
            Shutdown(code);
            return;
        }
        DispatcherUnhandledException += OnUnhandledException;
        ApplyTheme(Services.AppSettings.Current.Theme);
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
