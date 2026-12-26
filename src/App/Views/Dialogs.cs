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

        var root = new StackPanel { Width = 780 };   // wide enough for "App Intelligence Detection  default" on one line
        root.Children.Add(DialogUi.Text($"Columns for {deviceCount} device{(deviceCount == 1 ? "" : "s")}", 15, true));
        // Default / All / None sit above the hint (plain buttons: a tint read as "this one is on").
        var presets = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        root.Children.Add(presets);
        var hint = DialogUi.Text("", 12);
        hint.Margin = new Thickness(0, 10, 0, 10);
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
                var tag = new System.Windows.Documents.Run("  default") { FontSize = 11 };
                tag.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
                label.Inlines.Add(tag);
            }
            var cb = new CheckBox { Content = label, Tag = name, IsChecked = chosen.Contains(name), Margin = new Thickness(0, 0, 8, 2), MinHeight = 30 };
            boxes.Add(cb);
            grid.Children.Add(cb);
        }
        root.Children.Add(new ScrollViewer { Content = grid, MaxHeight = 460, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var confirm = DialogUi.Primary("Confirm", isDefault: false);
        var presetButtons = new List<(Button Button, Func<string, bool> Tick)>();
        var accent = Application.Current.TryFindResource("AccentBrush") as System.Windows.Media.Brush;
        void Count()
        {
            int n = boxes.Count(b => b.IsChecked == true);
            // The preset whose columns are exactly the ticked ones gets an accent outline; none is outlined for a custom mix.
            foreach (var (button, tick) in presetButtons)
            {
                bool match = boxes.All(x => (x.IsChecked == true) == tick((string)x.Tag));
                if (match && accent != null) { button.BorderBrush = accent; button.BorderThickness = new Thickness(2); }
                else { button.ClearValue(Control.BorderBrushProperty); button.ClearValue(Control.BorderThicknessProperty); }
                button.ToolTip = match ? "The ticked columns are exactly this set" : null;
            }
            confirm.IsEnabled = n > 0;
            // The count in the accent, like the numbers in the main window's summary line.
            RichText.SetHighlighted(hint, (n == 0 ? "No columns ticked: tick at least one." : $"{n} column{(n == 1 ? "" : "s")} ticked")
                + "\nCheck or uncheck the data columns you want to include in or leave out of your reports and exports."
                + "\nYour data column selections are remembered between sessions.");
        }
        foreach (var b in boxes) { b.Checked += (_, _) => Count(); b.Unchecked += (_, _) => Count(); }
        Button Set(string text, Func<string, bool> tick)
        {
            var b = DialogUi.Secondary(text);
            b.Margin = new Thickness(0, 0, 8, 0);
            b.Click += (_, _) => { foreach (var x in boxes) x.IsChecked = tick((string)x.Tag); };
            presetButtons.Add((b, tick));
            return b;
        }
        var bottom = new DockPanel { Margin = new Thickness(0, 16, 0, 0), LastChildFill = false };
        // Cancel, Confirm (Cancel on the left, as in Export Options)
        var cancel = DialogUi.Secondary("Cancel");
        DockPanel.SetDock(confirm, Dock.Right);
        DockPanel.SetDock(cancel, Dock.Right);
        bottom.Children.Add(confirm);
        bottom.Children.Add(cancel);
        foreach (var b in new[] { Set("Default", defaults.Contains), Set("All", _ => true), Set("None", _ => false) }) presets.Children.Add(b);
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
        // Cancel and Escape drop the changes; clicking away keeps them, as before.
        cancel.Click += (_, _) => { done = true; popup.IsOpen = false; };
        popup.Closed += (_, _) => { if (!done) Keep(); };
        card.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) { done = true; popup.IsOpen = false; e.Handled = true; } };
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
/// <param name="EditReport">"Edit this Report Now" was pressed: open the Report Creator instead of exporting.</param>
public sealed record ExportChoice(List<ExportFormat> Formats, bool OpenInExcel, string ExcelSheets, bool EditReport = false);

/// <summary>
/// Export Options: three columns, Plain Text, Spreadsheet and Reports, each a large card over its formats. A card ticks
/// its column's usual format (plain text, CSV, PDF), or clears the column when something in it is ticked. Also the
/// columns for the column-based formats.
/// </summary>
public static class ExportFormatDialog
{
    private sealed record Kind(string Name, string Exts, string Glyph, string Brush, ExportFormat Usual, (ExportFormat Format, string Name, string Hint)[] Items);

    private static readonly Kind[] Kinds =
    [
        new("Plain Text", ".txt", "\uE8A5", "AccentBrush", ExportFormat.Text, [
            (ExportFormat.Text, "Plain text (.txt)", "Every detail of every device, one block each."),
            (ExportFormat.RawText, "Raw text (.txt)", "One line per device: IP, MAC, maker, type, name, model, ports."),
            (ExportFormat.IpList, "IP list (.txt)", "One address per line: feeds Nmap (-iL) and Angry IP Scanner's IP list file."),
            (ExportFormat.IpPortList, "IP:port list (.txt)", "One open port per line, for tools that take host:port."),
        ]),
        new("Spreadsheet", ".xlsx  .csv  .tsv  .json  .xml", "\uE80A", "SuccessBrush", ExportFormat.Csv, [
            (ExportFormat.Excel, "Excel workbook (.xlsx)", "Devices, Summary and Open ports sheets, with filters on every column."),
            (ExportFormat.Csv, "CSV (.csv)", "The columns you pick, for spreadsheets and other tools."),
            (ExportFormat.Tsv, "Tab-separated (.tsv)", "Pastes cleanly into spreadsheets."),
            (ExportFormat.Json, "JSON (.json)", "Everything found, for scripts and other programs."),
            (ExportFormat.Xml, "XML (.xml)", "One element per device, for scripts and other programs."),
        ]),
        new("Reports", ".pdf  .docx  .html", "\uEA90", "DangerBrush", ExportFormat.Pdf, [
            (ExportFormat.Pdf, "PDF report (.pdf)", "Charts, address map and device list, with your Report Creator design."),
            (ExportFormat.Word, "Word document (.docx)", "The columns you pick, on landscape pages, ready to edit."),
            (ExportFormat.Html, "HTML report (.html)", "One page with search, categories and every detail; opens in any browser."),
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

    /// <summary>The ticked formats of the columns switched on, in the order shown, or null when cancelled.</summary>
    /// <param name="reportsOnly">The Report Creator's Export Now: only the Reports column (PDF, Word, HTML), no Excel shortcut
    /// or report buttons, and it doesn't change what the main Export Options remembers.</param>
    public static ExportChoice? Ask(Window? owner, int deviceCount, bool reportsOnly = false)
    {
        var kinds = reportsOnly ? Kinds.Where(k => k.Usual == ExportFormat.Pdf).ToArray() : Kinds;
        var settings = Services.AppSettings.Current;
        var last = (settings.LastExportChoice ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => Enum.TryParse<ExportFormat>(x, out var f) ? f : (ExportFormat?)null).Where(f => f != null).Select(f => f!.Value).ToHashSet();
        if (reportsOnly) last = [ExportFormat.Pdf];
        if (last.Count == 0) last.Add(ExportFormat.Text);                  // first time: Plain Text only
        var w = DialogUi.MakeWindow(owner, reportsOnly ? "Export Now" : "Export Options", reportsOnly ? 580 : 1060);
        var root = new StackPanel { Margin = new Thickness(26, 22, 26, 24) };
        var head = DialogUi.Text($"Exporting {deviceCount} Device{(deviceCount == 1 ? "" : "s")}", 24, true);
        head.FontWeight = FontWeights.Bold;
        root.Children.Add(head);

        var ok = DialogUi.Primary("Export");
        var colsNote = DialogUi.Text("", 12);
        colsNote.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        var picks = new List<(Func<bool> On, ExportFormat Format)>();
        void Changed()
        {
            int n = picks.Count(x => x.On());
            ok.IsEnabled = n > 0;
            ok.Content = n > 1 ? $"Export ({n} formats)" : "Export";
            colsNote.Text = reportsOnly ? $"{ColumnPicker.Current.Count} columns chosen, for Word and HTML. The PDF uses this design."
                                        : $"{ColumnPicker.Current.Count} columns chosen, for CSV, Excel, Word, HTML, TSV and XML.";
        }

        // ── The data: which columns go in ──
        var dataRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
        var columnsButton = DialogUi.Primary("Data Output Selection Tool", isDefault: false);
        columnsButton.Margin = new Thickness(32, 0, 0, 0);
        columnsButton.FontSize = 15;
        columnsButton.Padding = new Thickness(20, 8, 20, 8);
        columnsButton.VerticalAlignment = VerticalAlignment.Center;
        columnsButton.ToolTip = "Choose the columns for CSV, Excel, Word, HTML, TSV and XML";
        columnsButton.Click += (_, _) => ColumnPicker.Show(columnsButton, deviceCount, _ => Changed(), PlacementMode.Bottom).Closed += (_, _) => Changed();
        var dataText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        dataText.Children.Add(DialogUi.Text("Select the data you want to export", 14, true));
        dataText.Children.Add(colsNote);
        dataRow.Children.Add(dataText);
        dataRow.Children.Add(columnsButton);
        root.Children.Add(dataRow);
        var formatsText = DialogUi.Text("Select your preferred output formats below, multiple selections are permitted", 14, true);
        formatsText.Margin = new Thickness(0, 18, 0, 0);
        root.Children.Add(formatsText);

        var sheets = new ComboBox { Margin = new Thickness(26, 6, 0, 2), HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 220,
            ToolTip = "How the workbook spreads the devices. (Not by VLAN: one port can carry more than one VLAN.)" };
        foreach (var (key, label) in SheetChoices) sheets.Items.Add(new ComboBoxItem { Content = label, Tag = key });
        sheets.SelectedIndex = Math.Max(0, Array.FindIndex(SheetChoices, c => c.Key == settings.ExcelSheets));
        bool editReport = false;

        // ── A column per output type: the card switches it on; its options are greyed out while it's off ──
        var grid = new UniformGrid { Columns = kinds.Length, Margin = new Thickness(0, 12, 0, 0) };
        foreach (var kind in kinds)
        {
            var column = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
            var icon = new TextBlock { Text = kind.Glyph, FontSize = 26, Margin = new Thickness(0, 0, 0, 8) };
            icon.SetResourceReference(FrameworkElement.StyleProperty, "Icon");
            icon.SetResourceReference(TextBlock.ForegroundProperty, kind.Brush);
            var title = new TextBlock { Text = kind.Name, FontSize = 20, FontWeight = FontWeights.SemiBold };
            var exts = new TextBlock { Text = kind.Exts, FontSize = 13, FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"), Margin = new Thickness(0, 4, 0, 0) };
            exts.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            var card = new ToggleButton { Content = new StackPanel { Children = { icon, title, exts } }, MinHeight = 118 };
            card.SetResourceReference(FrameworkElement.StyleProperty, "Tile");
            if (reportsOnly) { card.IsHitTestVisible = false; card.Focusable = false; }
            column.Children.Add(card);
            var options = new StackPanel();
            column.Children.Add(options);

            var boxes = new List<CheckBox>();
            bool syncing = false;
            void Sync()
            {
                if (syncing) return;
                options.IsEnabled = card.IsChecked == true;
                options.Opacity = card.IsChecked == true ? 1 : 0.45;
                Changed();
            }
            foreach (var (format, name, hint) in kind.Items)
            {
                var box = new CheckBox { Content = name, IsChecked = last.Contains(format), Margin = new Thickness(2, 12, 0, 0), FontWeight = FontWeights.SemiBold };
                box.Checked += (_, _) => Sync();
                // Unticking the last one switches the column off.
                box.Unchecked += (_, _) => { if (!reportsOnly && boxes.All(b => b.IsChecked != true)) card.IsChecked = false; Sync(); };
                boxes.Add(box);
                picks.Add((() => card.IsChecked == true && box.IsChecked == true, format));
                options.Children.Add(box);
                var h = DialogUi.Text(hint, 12);
                h.Margin = new Thickness(28, 0, 0, 0);
                h.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
                h.MouseLeftButtonDown += (_, _) => box.IsChecked = box.IsChecked != true;
                options.Children.Add(h);
                if (format == ExportFormat.Excel) options.Children.Add(sheets);
            }
            var usual = boxes[Array.FindIndex(kind.Items, i => i.Format == kind.Usual)];
            card.Click += (_, _) =>
            {
                // Switched on with nothing ticked: tick its usual format (plain text, CSV, PDF).
                if (card.IsChecked == true && boxes.All(b => b.IsChecked != true)) { syncing = true; usual.IsChecked = true; syncing = false; }
                Sync();
            };
            card.IsChecked = reportsOnly || boxes.Any(b => b.IsChecked == true);
            if (card.IsChecked != true) { syncing = true; usual.IsChecked = true; syncing = false; }   // ready when switched on

            if (kind.Usual == ExportFormat.Pdf && !reportsOnly)
            {
                // The PDF's design: load one saved as a file, or open the Report Creator on these results.
                var design = DialogUi.Text("", 12);
                design.Margin = new Thickness(2, 16, 0, 6);
                design.TextWrapping = TextWrapping.Wrap;
                design.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
                void ShowDesign() => design.Text = $"PDF design: {Services.ReportDesigns.Current.Active.Name}";
                ShowDesign();
                options.Children.Add(design);
                var load = DialogUi.Secondary("Load a Saved Report Template…");
                load.HorizontalAlignment = HorizontalAlignment.Stretch;
                load.Margin = new Thickness(0, 0, 0, 8);
                load.ToolTip = $"Open a report design saved as a .{Services.ReportDesigns.Extension} file; the PDF uses it from now on";
                load.Click += (_, _) =>
                {
                    var pick = new Microsoft.Win32.OpenFileDialog { Title = "Load a saved report template", Filter = $"Report design (*.{Services.ReportDesigns.Extension})|*.{Services.ReportDesigns.Extension}" };
                    if (pick.ShowDialog(w) != true) return;
                    try
                    {
                        if (ReportDesign.FromJson(System.IO.File.ReadAllText(pick.FileName)) is { } d) { Services.ReportDesigns.Current.Add(d); ShowDesign(); }
                        else MessageBox.Show(w, "That file isn't a report design.", w.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    catch (System.IO.IOException ex) { MessageBox.Show(w, ex.Message, w.Title, MessageBoxButton.OK, MessageBoxImage.Warning); }
                };
                options.Children.Add(load);
                var edit = DialogUi.Secondary("Edit this Report Now");
                edit.HorizontalAlignment = HorizontalAlignment.Stretch;
                edit.Margin = new Thickness(0);
                edit.ToolTip = "Open the Report Creator on these devices to change the report before saving it";
                edit.Click += (_, _) => { editReport = true; w.DialogResult = true; };
                options.Children.Add(edit);
            }
            Sync();
            grid.Children.Add(column);
        }
        root.Children.Add(grid);

        // ── Cancel, Export ── (opening straight in Excel is Ctrl+Shift+E on the results)
        ok.Click += (_, _) => w.DialogResult = true;
        var buttons = DialogUi.Buttons(DialogUi.Secondary("Cancel", true), ok);
        buttons.Margin = new Thickness(0, 22, 0, 0);
        root.Children.Add(buttons);
        Changed();
        w.Content = root;
        if (w.ShowDialog() != true) return null;
        var sheetKey = (sheets.SelectedItem as ComboBoxItem)?.Tag as string ?? "One";
        settings.ExcelSheets = sheetKey;
        if (editReport) { settings.Save(); return new ExportChoice([], false, sheetKey, EditReport: true); }
        var picked = picks.Where(x => x.On()).Select(x => x.Format).ToList();
        if (picked.Count == 0) return null;
        if (!reportsOnly) settings.LastExportChoice = string.Join(",", picked);
        settings.Save();
        return new ExportChoice(picked, false, sheetKey);
    }
}
