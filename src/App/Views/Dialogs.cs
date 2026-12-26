using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;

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
/// The column chooser, shown as a flyout beside the button that opened it. The usual columns start ticked and the
/// rest unticked. One button, Confirm; clicking anywhere else also closes it. Either way the choice is kept for next
/// time (as long as at least one column is ticked).
/// </summary>
public static class ColumnPicker
{
    /// <summary>The columns exports use: the last choice, or the usual ones.</summary>
    public static List<string> Current
    {
        get
        {
            var saved = Services.AppSettings.Current.ExportColumns?.Where(c => Exporter.ColumnNames.Contains(c)).ToList();
            return saved is { Count: > 0 } ? saved : Exporter.DefaultColumns.ToList();
        }
    }

    /// <summary>Opens the flyout. <paramref name="confirmed"/> runs only when Confirm is pressed.</summary>
    public static Popup Show(UIElement anchor, int deviceCount, Action<List<string>>? confirmed = null, PlacementMode placement = PlacementMode.Bottom)
    {
        var settings = Services.AppSettings.Current;
        var defaults = new HashSet<string>(Exporter.DefaultColumns);
        var chosen = new HashSet<string>(Current);

        var root = new StackPanel { Width = 640 };
        root.Children.Add(DialogUi.Text($"Columns for {deviceCount} device{(deviceCount == 1 ? "" : "s")}", 15, true));
        var hint = DialogUi.Text("", 12);
        hint.Margin = new Thickness(0, 4, 0, 10);
        hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        root.Children.Add(hint);

        var boxes = new List<CheckBox>();
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
        foreach (var name in Exporter.ColumnNames)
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
        root.Children.Add(new ScrollViewer { Content = grid, MaxHeight = 460, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var confirm = DialogUi.Primary("Confirm", isDefault: false);
        void Count()
        {
            int n = boxes.Count(b => b.IsChecked == true);
            confirm.IsEnabled = n > 0;
            hint.Text = n == 0 ? "Tick at least one column." : $"{n} column{(n == 1 ? "" : "s")} ticked. Columns marked “usual” are the ones ticked by default. Your choice is remembered.";
        }
        foreach (var b in boxes) { b.Checked += (_, _) => Count(); b.Unchecked += (_, _) => Count(); }
        Button Set(string text, Func<string, bool> tick)
        {
            var b = DialogUi.Secondary(text);
            b.Margin = new Thickness(0, 0, 8, 0);
            b.Click += (_, _) => { foreach (var x in boxes) x.IsChecked = tick((string)x.Tag); };
            return b;
        }
        var bottom = new DockPanel { Margin = new Thickness(0, 16, 0, 0), LastChildFill = false };
        DockPanel.SetDock(confirm, Dock.Right);
        bottom.Children.Add(confirm);
        foreach (var b in new[] { Set("Usual columns", defaults.Contains), Set("All", _ => true), Set("None", _ => false) }) bottom.Children.Add(b);
        root.Children.Add(bottom);
        Count();

        var card = new Border { Child = root, Padding = new Thickness(20), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(12),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.35 } };
        card.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        card.SetResourceReference(TextElement.ForegroundProperty, "TextFillColorPrimaryBrush");

        var popup = new Popup
        {
            Child = card, PlacementTarget = anchor, Placement = placement, StaysOpen = false, AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade, Focusable = true,
        };
        bool done = false;
        void Keep()
        {
            var picked = boxes.Where(b => b.IsChecked == true).Select(b => (string)b.Tag).ToList();
            if (picked.Count == 0) return;
            settings.ExportColumns = picked;
            settings.Save();
        }
        confirm.Click += (_, _) =>
        {
            done = true;
            Keep();
            popup.IsOpen = false;
            confirmed?.Invoke(Current);
        };
        popup.Closed += (_, _) => { if (!done) Keep(); };
        card.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) { popup.IsOpen = false; e.Handled = true; } };
        popup.Opened += (_, _) => boxes.FirstOrDefault()?.Focus();
        popup.IsOpen = true;
        return popup;
    }
}

/// <summary>
/// Export's question: which kinds of file. Pick as many as you like (click a choice to tick it, click again to
/// untick it); Export Options opens the column chooser for the table formats.
/// </summary>
/// <summary>What the Export Options window was asked for.</summary>
/// <param name="OpenInExcel">Open the devices in Excel right away (a temporary workbook, no Save dialog) instead of saving files.</param>
/// <param name="ExcelSheets">How a workbook spreads the devices: "One", "Subnet" or "Plan".</param>
public sealed record ExportChoice(List<ExportFormat> Formats, bool OpenInExcel, string ExcelSheets);

/// <summary>
/// Export Options: Text, CSV and PDF as three large choices up front, every other format folded under "More formats",
/// the columns for the column-based formats, and "Open in Excel now" (what Workbook Export did).
/// </summary>
public static class ExportFormatDialog
{
    private static readonly (ExportFormat Format, string Name, string Ext, string Hint, string Glyph, string Brush)[] Main =
    [
        (ExportFormat.Text, "Text", ".txt", "Every detail of every device, one block each.", "\uE8A5", "AccentBrush"),
        (ExportFormat.Csv, "CSV", ".csv", "The columns you pick, for spreadsheets and other tools.", "\uE80A", "SuccessBrush"),
        (ExportFormat.Pdf, "PDF", ".pdf", "Charts, address map and device list, with your Report Creator design.", "\uEA90", "DangerBrush"),
    ];

    private static readonly (string Group, (ExportFormat Format, string Name, string Hint)[] Items)[] More =
    [
        ("Documents", [
            (ExportFormat.Excel, "Excel workbook (.xlsx)", "Devices, Summary and Open ports sheets, with filters on every column."),
            (ExportFormat.Word, "Word document (.docx)", "A table of the columns you pick, on landscape pages, ready to edit."),
            (ExportFormat.Html, "Web page (.html)", "Opens in any browser; easy to email or put on a share."),
            (ExportFormat.RawText, "Raw text (.txt)", "One line per device: IP, MAC, maker, type, name, model, ports."),
        ]),
        ("Data and other scanners", [
            (ExportFormat.Tsv, "Tab-separated (.tsv)", "Pastes cleanly into spreadsheets."),
            (ExportFormat.Xml, "XML (.xml)", "One element per device, for scripts and other programs."),
            (ExportFormat.Json, "JSON (.json)", "Everything found, for scripts and other programs."),
            (ExportFormat.IpList, "IP list (.txt)", "One address per line: feeds Nmap (-iL) and Angry IP Scanner's IP list file."),
            (ExportFormat.IpPortList, "IP:port list (.txt)", "One open port per line, for tools that take host:port."),
        ]),
    ];

    private static readonly (string Key, string Name)[] SheetChoices =
        [("One", "All devices on one sheet"), ("Subnet", "A sheet per subnet"), ("Plan", "A sheet per scan plan tab")];

    /// <summary>The short name added to a file when two chosen formats share an extension.</summary>
    public static string ShortName(ExportFormat f) => f switch
    {
        ExportFormat.Text => "details", ExportFormat.RawText => "raw", ExportFormat.IpList => "IP list", ExportFormat.IpPortList => "IP-port list",
        _ => f.ToString(),
    };

    /// <summary>The ticked formats (Text, CSV, PDF first, then the rest in the order shown), or null when cancelled.</summary>
    public static ExportChoice? Ask(Window? owner, int deviceCount)
    {
        var settings = Services.AppSettings.Current;
        var last = (settings.LastExportFormat ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => Enum.TryParse<ExportFormat>(x, out var f) ? f : (ExportFormat?)null).Where(f => f != null).Select(f => f!.Value).ToHashSet();
        if (last.Count == 0) last.Add(ExportFormat.Csv);
        var w = DialogUi.MakeWindow(owner, "Export Options", 760);
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(DialogUi.Text($"Export {deviceCount} device{(deviceCount == 1 ? "" : "s")}", 16, true));
        var sub = DialogUi.Text("Pick one or more. Click a choice again to untick it.", 12);
        sub.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        root.Children.Add(sub);

        var ok = DialogUi.Primary("Export");
        var colsNote = DialogUi.Text("", 12);
        colsNote.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        var picks = new List<(Func<bool> On, ExportFormat Format)>();
        void Changed()
        {
            int n = picks.Count(x => x.On());
            ok.IsEnabled = n > 0;
            ok.Content = n > 1 ? $"Export ({n} formats)" : "Export";
            colsNote.Text = $"{ColumnPicker.Current.Count} columns for CSV, Excel, Word, web page, TSV and XML.";
        }

        // ── The three main formats ──
        var tiles = new UniformGrid { Columns = 3, Margin = new Thickness(0, 14, 0, 0) };
        foreach (var (format, name, ext, hint, glyph, brush) in Main)
        {
            var icon = new TextBlock { Text = glyph, FontSize = 26, Margin = new Thickness(0, 0, 0, 8) };
            icon.SetResourceReference(FrameworkElement.StyleProperty, "Icon");
            icon.SetResourceReference(TextBlock.ForegroundProperty, brush);
            var title = new TextBlock { FontSize = 20, FontWeight = FontWeights.SemiBold };
            title.Inlines.Add(new Run(name));
            var e = new Run("  " + ext) { FontSize = 13, FontWeight = FontWeights.Normal };
            e.SetResourceReference(TextElement.ForegroundProperty, "TextFillColorSecondaryBrush");
            title.Inlines.Add(e);
            var h = new TextBlock { Text = hint, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
            h.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            var t = new ToggleButton { Content = new StackPanel { Children = { icon, title, h } }, IsChecked = last.Contains(format), Margin = new Thickness(0, 0, 10, 0), MinHeight = 150 };
            t.SetResourceReference(FrameworkElement.StyleProperty, "Tile");
            t.Checked += (_, _) => Changed(); t.Unchecked += (_, _) => Changed();
            picks.Add((() => t.IsChecked == true, format));
            tiles.Children.Add(t);
        }
        root.Children.Add(tiles);

        // ── Everything else, folded away ──
        var cols = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        cols.ColumnDefinitions.Add(new ColumnDefinition());
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        cols.ColumnDefinitions.Add(new ColumnDefinition());
        var left = new StackPanel(); var right = new StackPanel();
        Grid.SetColumn(right, 2);
        cols.Children.Add(left); cols.Children.Add(right);
        var sheets = new ComboBox { Margin = new Thickness(28, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 230,
            ToolTip = "How the workbook spreads the devices. (Not by VLAN: one port can carry more than one VLAN.)" };
        foreach (var (key, label) in SheetChoices) sheets.Items.Add(new ComboBoxItem { Content = label, Tag = key });
        sheets.SelectedIndex = Math.Max(0, Array.FindIndex(SheetChoices, c => c.Key == settings.ExcelSheets));
        foreach (var (group, items) in More)
        {
            var panel = group == "Documents" ? left : right;
            var head = DialogUi.Text(group.ToUpperInvariant(), 11, true);
            head.Margin = new Thickness(0, 12, 0, 2);
            head.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
            panel.Children.Add(head);
            foreach (var (format, name, hint) in items)
            {
                // A bubble that toggles: each has its own group, and a click on a ticked one unticks it.
                var r = new RadioButton { Content = name, GroupName = "format-" + format, IsChecked = last.Contains(format), Margin = new Thickness(0, 6, 0, 0), FontWeight = FontWeights.SemiBold };
                r.PreviewMouseLeftButtonDown += (_, e) => { if (r.IsChecked == true) { r.IsChecked = false; e.Handled = true; Changed(); } };
                r.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Space && r.IsChecked == true) { r.IsChecked = false; e.Handled = true; Changed(); } };
                r.Checked += (_, _) => Changed();
                picks.Add((() => r.IsChecked == true, format));
                panel.Children.Add(r);
                var h = DialogUi.Text(hint, 12);
                h.Margin = new Thickness(28, 0, 0, 0);
                h.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
                h.MouseLeftButtonDown += (_, _) => { r.IsChecked = r.IsChecked != true; Changed(); };
                panel.Children.Add(h);
                if (format == ExportFormat.Excel) panel.Children.Add(sheets);
            }
        }
        var more = new Expander { Header = "More formats: Excel, Word, web page, raw text, TSV, XML, JSON, IP lists", Content = cols, Margin = new Thickness(0, 16, 0, 0),
            IsExpanded = last.Any(f => More.Any(g => g.Items.Any(i => i.Format == f))) };
        root.Children.Add(more);

        // ── Columns, Open in Excel now, Export ──
        var columnsButton = DialogUi.Secondary("Columns…");
        columnsButton.ToolTip = "Choose the columns for CSV, Excel, Word, web page, TSV and XML";
        columnsButton.Click += (_, _) => ColumnPicker.Show(columnsButton, deviceCount, _ => Changed(), PlacementMode.Top).Closed += (_, _) => Changed();
        bool openInExcel = false;
        var excelNow = DialogUi.Secondary("Open in Excel now");
        excelNow.ToolTip = "Open the devices in Excel straight away as a formatted workbook, with no Save dialog (Ctrl+Shift+E). Use Save As in Excel to keep it.";
        excelNow.Click += (_, _) => { openInExcel = true; w.DialogResult = true; };
        ok.Click += (_, _) => w.DialogResult = true;
        var bottom = new DockPanel { Margin = new Thickness(0, 20, 0, 0) };
        var buttons = DialogUi.Buttons(columnsButton, excelNow, ok, DialogUi.Secondary("Cancel", true));
        buttons.Margin = new Thickness(0);
        DockPanel.SetDock(buttons, Dock.Right);
        bottom.Children.Add(buttons);
        colsNote.VerticalAlignment = VerticalAlignment.Center;
        colsNote.TextWrapping = TextWrapping.Wrap;
        colsNote.Margin = new Thickness(0, 0, 12, 0);
        bottom.Children.Add(colsNote);
        root.Children.Add(bottom);
        Changed();
        w.Content = root;
        if (w.ShowDialog() != true) return null;
        var sheetKey = (sheets.SelectedItem as ComboBoxItem)?.Tag as string ?? "One";
        settings.ExcelSheets = sheetKey;
        var picked = picks.Where(x => x.On()).Select(x => x.Format).ToList();
        if (openInExcel) { settings.Save(); return new ExportChoice([ExportFormat.Excel], true, sheetKey); }
        if (picked.Count == 0) return null;
        settings.LastExportFormat = string.Join(",", picked);
        settings.Save();
        return new ExportChoice(picked, false, sheetKey);
    }
}
