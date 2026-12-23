using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using static MultiNetScanner.Services.SettingsStore;

namespace MultiNetScanner.Services;

/// <summary>
/// At startup: a file the app made earlier (settings, device history, downloaded MAC database) is gone. Ask whether to
/// browse for it or go on without it, instead of quietly starting over.
/// </summary>
public static class MissingFiles
{
    /// <summary>Settings first (everything else depends on them), then the rest.</summary>
    public static void CheckSettings()
    {
        foreach (var m in SettingsStore.MissingFiles().Where(m => m.Kind == FileKind.Settings)) Resolve(m.Folder, m.Prefix, m.Kind);
    }

    public static void CheckOthers(bool historyOn)
    {
        foreach (var m in SettingsStore.MissingFiles().Where(m => m.Kind != FileKind.Settings))
        {
            // History that's switched off isn't worth a question: forget it quietly.
            if (m.Kind == FileKind.DeviceHistory && !historyOn) { Forget(m.Folder, m.Prefix); continue; }
            Resolve(m.Folder, m.Prefix, m.Kind);
        }
    }

    private static (string What, string Blank, string Text) Wording(string folder, string prefix, FileKind kind, string? problem)
    {
        var (what, blank, effect) = kind switch
        {
            FileKind.Settings => ("settings file", "Continue with blank settings",
                "Blank settings start over with the defaults: scan plans, favorites, columns and report designs are empty."),
            FileKind.DeviceHistory => ("device history file", "Continue with a blank history",
                "A blank history starts over: every device counts as new on the next scan."),
            _ => ("downloaded MAC database", "Continue with the built-in database",
                "The app goes back to the MAC database built into it, which is a little older."),
        };
        var text = $"The {what} is missing. It may have been deleted, moved or renamed.\n\n" +
                   $"Expected:  {prefix}{(kind == FileKind.MacDatabase ? "_<version>" : "")}{Extension(kind)}\n" +
                   $"Folder:  {folder}\n\n" +
                   (problem != null ? problem + "\n\n" : "") +
                   $"Browse for the file to keep using it, or go on without it. {effect}";
        return (what, blank, text);
    }

    private static void Resolve(string folder, string prefix, FileKind kind)
    {
        string? problem = null;
        while (true)
        {
            var (what, blank, text) = Wording(folder, prefix, kind, problem);
            bool browse = false;
            Prompt(folder, prefix, kind, problem, b => browse = b).ShowDialog();
            if (!browse)
            {
                StartBlank(folder, prefix, kind);
                return;
            }
            var pick = new OpenFileDialog
            {
                Title = $"Find the {what}",
                Filter = kind == FileKind.MacDatabase ? "MAC database (*.db)|*.db|All files (*.*)|*.*" : "Settings and history (*.json)|*.json|All files (*.*)|*.*",
                InitialDirectory = Directory.Exists(folder) ? folder : null,
            };
            if (pick.ShowDialog() != true) { problem = null; continue; }
            problem = Restore(pick.FileName, folder, prefix, kind);
            if (problem == null) return;
        }
    }

    /// <summary>
    /// The question window: "Browse for the file…" (reports true) or go on without it (false, also when closed).
    /// Public so the screenshot harness can draw it.
    /// </summary>
    public static Window Prompt(string folder, string prefix, FileKind kind, string? problem, Action<bool> answer)
    {
        var (_, blank, text) = Wording(folder, prefix, kind, problem);
        var w = new Window
        {
            Title = $"{App.AppName}: file missing", Width = 540, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowInTaskbar = true,
        };
        w.SetResourceReference(Control.BackgroundProperty, "ApplicationBackgroundBrush");
        w.SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
        var browse = new Button { Content = "Browse for the file…", Padding = new Thickness(14, 6, 14, 6), IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        var go = new Button { Content = blank, Padding = new Thickness(14, 6, 14, 6), IsCancel = true };
        browse.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
        browse.Click += (_, _) => { answer(true); w.Close(); };
        go.Click += (_, _) => { answer(false); w.Close(); };
        w.Content = new StackPanel
        {
            Margin = new Thickness(24),
            Children =
            {
                new TextBlock { Text = "A file is missing", FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) },
                new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 20) },
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { browse, go } },
            },
        };
        return w;
    }
}
