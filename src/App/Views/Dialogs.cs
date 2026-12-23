using System.Windows;
using System.Windows.Controls;

namespace MultiNetScanner.Views;

/// <summary>Small dialogs built in code so they pick up the Fluent theme without extra XAML files.</summary>
internal static class DialogUi
{
    public static Window MakeWindow(Window? owner, string title, double width)
    {
        var w = new Window
        {
            Title = title,
            Width = width,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            ShowInTaskbar = false,
            Owner = owner,
        };
        w.SetResourceReference(Control.BackgroundProperty, "ApplicationBackgroundBrush");
        w.SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
        return w;
    }

    public static Button Primary(string text, bool isDefault = true)
    {
        var b = new Button { Content = text, IsDefault = isDefault, MinWidth = 96, Margin = new Thickness(8, 0, 0, 0) };
        b.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
        return b;
    }

    public static Button Secondary(string text, bool isCancel = false) =>
        new() { Content = text, IsCancel = isCancel, MinWidth = 96, Margin = new Thickness(8, 0, 0, 0) };

    public static TextBlock Text(string text, double size = 14, bool bold = false) => new()
    {
        Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
    };

    public static StackPanel Buttons(params Button[] buttons)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        foreach (var b in buttons) p.Children.Add(b);
        return p;
    }
}

public static class InputDialog
{
    public static string? Ask(Window? owner, string title, string prompt, string initial = "", string okText = "OK")
    {
        var w = DialogUi.MakeWindow(owner, title, 440);
        var box = new TextBox { Text = initial, Margin = new Thickness(0, 12, 0, 0) };
        var ok = DialogUi.Primary(okText);
        ok.Click += (_, _) => { if (box.Text.Trim().Length > 0) w.DialogResult = true; };
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(DialogUi.Text(prompt, 13));
        root.Children.Add(box);
        root.Children.Add(DialogUi.Buttons(ok, DialogUi.Secondary("Cancel", true)));
        w.Content = root;
        w.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return w.ShowDialog() == true ? box.Text.Trim() : null;
    }
}

/// <summary>Asks the user to pick one of a few choices. Returns its index, or null when cancelled.</summary>
public static class ChoiceDialog
{
    public static int? Ask(Window? owner, string title, string prompt, params (string Label, string Hint)[] choices)
    {
        var w = DialogUi.MakeWindow(owner, title, 460);
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(DialogUi.Text(prompt, 13));
        var radios = new List<RadioButton>();
        foreach (var (label, hint) in choices)
        {
            var r = new RadioButton { Content = label, GroupName = "choice", Margin = new Thickness(0, 12, 0, 0), IsChecked = radios.Count == 0 };
            radios.Add(r);
            root.Children.Add(r);
            var h = DialogUi.Text(hint, 12);
            h.Margin = new Thickness(28, 2, 0, 0);
            h.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            root.Children.Add(h);
        }
        var ok = DialogUi.Primary("Continue");
        ok.Click += (_, _) => w.DialogResult = true;
        root.Children.Add(DialogUi.Buttons(ok, DialogUi.Secondary("Cancel", true)));
        w.Content = root;
        return w.ShowDialog() == true ? radios.FindIndex(r => r.IsChecked == true) : null;
    }
}

/// <summary>Confirms a remote shutdown or restart, with a delay, a message and a "force" option.</summary>
public static class PowerDialog
{
    public sealed record Choice(int DelaySeconds, bool Force, string Message);

    public static Choice? Ask(Window? owner, IReadOnlyList<HostResult> hosts, bool restart)
    {
        var verb = restart ? "Restart" : "Shut down";
        var w = DialogUi.MakeWindow(owner, $"{verb} remotely", 480);
        var names = string.Join(", ", hosts.Take(6).Select(h => string.IsNullOrEmpty(h.Name) ? h.Ip : $"{h.Name} ({h.Ip})")) + (hosts.Count > 6 ? $" and {hosts.Count - 6} more" : "");
        var delay = new ComboBox { ItemsSource = new[] { "Now", "30 seconds", "1 minute", "5 minutes", "15 minutes" }, SelectedIndex = 2, Margin = new Thickness(0, 6, 0, 0) };
        var msg = new TextBox { Text = restart ? "This PC will restart for maintenance." : "This PC will shut down for maintenance.", Margin = new Thickness(0, 6, 0, 0) };
        var force = new CheckBox { Content = "Close apps without asking (unsaved work is lost)", Margin = new Thickness(0, 12, 0, 0) };
        var ok = DialogUi.Primary(verb);
        ok.SetResourceReference(Control.BackgroundProperty, "DangerBrush");
        ok.Click += (_, _) => w.DialogResult = true;
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(DialogUi.Text($"{verb} {names}?", 14, true));
        root.Children.Add(DialogUi.Text("Works on Windows PCs where you have admin rights. Users see the message and a countdown.", 12));
        root.Children.Add(new TextBlock { Text = "When", Margin = new Thickness(0, 14, 0, 0) });
        root.Children.Add(delay);
        root.Children.Add(new TextBlock { Text = "Message shown to the user", Margin = new Thickness(0, 10, 0, 0) });
        root.Children.Add(msg);
        root.Children.Add(force);
        root.Children.Add(DialogUi.Buttons(ok, DialogUi.Secondary("Cancel", true)));
        w.Content = root;
        if (w.ShowDialog() != true) return null;
        int seconds = delay.SelectedIndex switch { 0 => 0, 1 => 30, 2 => 60, 3 => 300, _ => 900 };
        return new Choice(seconds, force.IsChecked == true, msg.Text);
    }
}

public static class InfoDialog
{
    public static void Show(Window? owner, string title, string text, bool mono = false)
    {
        var w = DialogUi.MakeWindow(owner, title, mono ? 760 : 640);
        var box = new TextBox
        {
            Text = text.Trim(), IsReadOnly = true, TextWrapping = mono ? TextWrapping.NoWrap : TextWrapping.Wrap, BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent, MaxHeight = 560,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new System.Windows.Media.FontFamily(mono ? "Cascadia Mono, Consolas" : "Segoe UI Variable Text, Segoe UI"),
            FontSize = mono ? 12.5 : 13.5,
        };
        var ok = DialogUi.Primary("Close");
        ok.IsCancel = true;
        ok.Click += (_, _) => w.Close();
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(DialogUi.Text(title, 20, true));
        box.Margin = new Thickness(0, 12, 0, 0);
        root.Children.Add(box);
        root.Children.Add(DialogUi.Buttons(ok));
        w.Content = root;
        w.ShowDialog();
    }
}

/// <summary>
/// Asks which columns go into an Excel, CSV or other column export. The usual columns start ticked and the rest
/// unticked; the choice is remembered for next time.
/// </summary>
public static class ColumnPicker
{
    public static List<string>? Ask(Window? owner, string verb, int deviceCount)
    {
        var settings = Services.AppSettings.Current;
        var all = Exporter.ColumnNames;
        var defaults = new HashSet<string>(Exporter.DefaultColumns);
        var chosen = new HashSet<string>(settings.ExportColumns is { Count: > 0 } saved ? saved : Exporter.DefaultColumns);

        var w = DialogUi.MakeWindow(owner, $"{verb}: choose columns", 640);
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(DialogUi.Text($"Which columns should go in? {deviceCount} device{(deviceCount == 1 ? "" : "s")}.", 14, true));
        var hint = DialogUi.Text("Ticked: included. Columns marked “usual” are the ones ticked by default. Your choice is remembered next time.", 12);
        hint.Margin = new Thickness(0, 4, 0, 10);
        hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        root.Children.Add(hint);

        var boxes = new List<CheckBox>();
        var grid = new UniformGrid3();
        foreach (var name in all)
        {
            var label = new TextBlock();
            label.Inlines.Add(new System.Windows.Documents.Run(name));
            if (defaults.Contains(name))
            {
                var tag = new System.Windows.Documents.Run("  usual") { FontSize = 11 };
                tag.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
                label.Inlines.Add(tag);
            }
            var cb = new CheckBox { Content = label, Tag = name, IsChecked = chosen.Contains(name), Margin = new Thickness(0, 0, 8, 2), MinHeight = 30 };
            boxes.Add(cb);
            grid.Children.Add(cb);
        }
        root.Children.Add(new ScrollViewer { Content = grid, MaxHeight = 500, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var ok = DialogUi.Primary(verb);
        void Count() { int n = boxes.Count(b => b.IsChecked == true); ok.IsEnabled = n > 0; ok.Content = $"{verb} ({n} column{(n == 1 ? "" : "s")})"; }
        foreach (var b in boxes) { b.Checked += (_, _) => Count(); b.Unchecked += (_, _) => Count(); }
        Button Set(string text, Func<string, bool> tick)
        {
            var b = DialogUi.Secondary(text);
            b.Margin = new Thickness(0, 0, 8, 0);
            b.Click += (_, _) => { foreach (var x in boxes) x.IsChecked = tick((string)x.Tag); };
            return b;
        }
        var quick = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        quick.Children.Add(Set("Usual columns", defaults.Contains));
        quick.Children.Add(Set("All", _ => true));
        quick.Children.Add(Set("None", _ => false));
        root.Children.Add(quick);

        ok.Click += (_, _) => w.DialogResult = true;
        root.Children.Add(DialogUi.Buttons(ok, DialogUi.Secondary("Cancel", true)));
        Count();
        w.Content = root;
        if (w.ShowDialog() != true) return null;
        var picked = boxes.Where(b => b.IsChecked == true).Select(b => (string)b.Tag).ToList();
        settings.ExportColumns = picked;
        settings.Save();
        return picked;
    }

    /// <summary>Lays the check boxes out three to a row.</summary>
    private sealed class UniformGrid3 : System.Windows.Controls.Primitives.UniformGrid
    {
        public UniformGrid3() { Columns = 3; }
    }
}

/// <summary>Export's first question: which kind of file. Grouped, with a line on what each is good for.</summary>
public static class ExportFormatDialog
{
    private static readonly (string Group, (ExportFormat Format, string Name, string Hint)[] Items)[] Groups =
    [
        ("Documents", [
            (ExportFormat.Pdf, "PDF report", "Charts, address map and device list, laid out with the design picked in Report Creator."),
            (ExportFormat.Word, "Word document (.docx)", "A table of the columns you pick, on landscape pages, ready to edit."),
            (ExportFormat.Excel, "Excel workbook (.xlsx)", "Devices, Summary and Open ports sheets, with filters on every column."),
            (ExportFormat.Html, "Web page (.html)", "Opens in any browser; easy to email or put on a share."),
        ]),
        ("Text", [
            (ExportFormat.Text, "Plain text (.txt)", "Every detail of every device, one block per device."),
            (ExportFormat.RawText, "Raw text (.txt)", "One line per device: IP, MAC, maker, type, name, model, ports."),
        ]),
        ("Data and other scanners", [
            (ExportFormat.Csv, "CSV (.csv)", "For spreadsheets and other tools. Angry IP Scanner and Advanced IP Scanner also export CSV, and this app imports theirs."),
            (ExportFormat.Tsv, "Tab-separated (.tsv)", "Pastes cleanly into spreadsheets."),
            (ExportFormat.Xml, "XML (.xml)", "One element per device, for scripts and other programs."),
            (ExportFormat.Json, "JSON (.json)", "Everything found, for scripts and other programs."),
            (ExportFormat.IpList, "IP list (.txt)", "One address per line: feeds Nmap (-iL) and Angry IP Scanner's IP list file."),
            (ExportFormat.IpPortList, "IP:port list (.txt)", "One open port per line, for tools that take host:port."),
        ]),
    ];

    public static ExportFormat? Ask(Window? owner, int deviceCount)
    {
        var settings = Services.AppSettings.Current;
        var last = Enum.TryParse<ExportFormat>(settings.LastExportFormat, out var l) ? l : ExportFormat.Excel;
        var w = DialogUi.MakeWindow(owner, "Export", 720);
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(DialogUi.Text($"Export {deviceCount} device{(deviceCount == 1 ? "" : "s")} as…", 16, true));
        var radios = new List<(RadioButton Radio, ExportFormat Format)>();
        var columns = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        columns.ColumnDefinitions.Add(new ColumnDefinition());
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        columns.ColumnDefinitions.Add(new ColumnDefinition());
        var left = new StackPanel(); var right = new StackPanel();
        Grid.SetColumn(right, 2);
        columns.Children.Add(left); columns.Children.Add(right);
        foreach (var (group, items) in Groups)
        {
            var panel = group == "Data and other scanners" ? right : left;
            var head = DialogUi.Text(group.ToUpperInvariant(), 11, true);
            head.Margin = new Thickness(0, 14, 0, 2);
            head.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
            panel.Children.Add(head);
            foreach (var (format, name, hint) in items)
            {
                var r = new RadioButton { Content = name, GroupName = "format", IsChecked = format == last, Margin = new Thickness(0, 6, 0, 0), FontWeight = FontWeights.SemiBold };
                radios.Add((r, format));
                panel.Children.Add(r);
                var h = DialogUi.Text(hint, 12);
                h.Margin = new Thickness(28, 0, 0, 0);
                h.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
                panel.Children.Add(h);
            }
        }
        root.Children.Add(columns);
        var ok = DialogUi.Primary("Continue");
        ok.Click += (_, _) => w.DialogResult = true;
        foreach (var (r, _) in radios) r.MouseDoubleClick += (_, _) => w.DialogResult = true;
        root.Children.Add(DialogUi.Buttons(ok, DialogUi.Secondary("Cancel", true)));
        w.Content = root;
        if (w.ShowDialog() != true) return null;
        var picked = radios.First(x => x.Radio.IsChecked == true).Format;
        settings.LastExportFormat = picked.ToString();
        settings.Save();
        return picked;
    }
}
