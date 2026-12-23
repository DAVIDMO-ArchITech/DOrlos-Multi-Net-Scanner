using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using MultiNetScanner.Core;
using MultiNetScanner.Services;

namespace MultiNetScanner.Views;

/// <summary>
/// The report designer: pick a design, change its title, logo and colour, put the pieces in order (drag or arrows),
/// set what each chart shows, and see the PDF update beside it. Designs are saved with the settings.
/// Changing a built-in design makes your own copy first, so the built-ins always stay as they are.
/// </summary>
public sealed class ReportDesigner : Window
{
    private readonly IReadOnlyList<HostResult> _hosts;
    private readonly string _scanTitle;
    private readonly ReportDesigns _store = ReportDesigns.Current;
    private ReportDesign _design;

    private readonly ComboBox _designs = new() { MinWidth = 220 };
    private readonly StackPanel _settings = new();
    private readonly ListBox _pieces = new() { MinHeight = 200, MaxHeight = 420, AllowDrop = true };
    private readonly StackPanel _props = new();
    private readonly StackPanel _pages = new();
    private readonly TextBlock _status = new() { Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private bool _loading;
    private int _renderId;

    public static void Open(Window? owner, IReadOnlyList<HostResult> hosts, string scanTitle) =>
        new ReportDesigner(owner, hosts, scanTitle).ShowDialog();

    private ReportDesigner(Window? owner, IReadOnlyList<HostResult> hosts, string scanTitle)
    {
        _hosts = hosts; _scanTitle = scanTitle;
        _design = _store.Active;
        Title = "Report designer";
        Owner = owner;
        Width = 1320; Height = 860; MinWidth = 1000; MinHeight = 600;
        WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "ApplicationBackgroundBrush");
        SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        _debounce.Tick += (_, _) => { _debounce.Stop(); _ = RenderPreview(); };

        var root = new Grid { Margin = new Thickness(20) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left: the design, its settings, its pieces.
        var left = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        left.Children.Add(PageKit.Label("Design"));
        _designs.SelectionChanged += (_, _) =>
        {
            if (_loading || _designs.SelectedItem is not ComboBoxItem { Tag: ReportDesign d }) return;
            _design = d; _store.Selected = d.Name; _store.Save(); LoadDesign();
        };
        left.Children.Add(_designs);
        left.Children.Add(Wrap(
            Small("New", NewDesign), Small("Duplicate", () => Adopt(_design.Clone(), _design.Name + " copy")), Small("Rename", Rename),
            Small("Delete", Delete), Small("Import…", Import), Small("Export…", ExportDesign)));
        left.Children.Add(PageKit.Muted("PDF exports use the design picked here. Built-in designs stay as they are: changing one saves your own copy."));
        left.Children.Add(Section("Pieces, top to bottom (drag to move)", _pieces));
        left.Children.Add(Wrap(Small("↑", () => Move(-1)), Small("↓", () => Move(1)), Small("Add…", AddPiece), Small("Remove", RemovePiece)));
        left.Children.Add(Section("Title, logo and colour", _settings));
        var leftScroll = new ScrollViewer { Content = left, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetColumn(leftScroll, 0); root.Children.Add(leftScroll);

        // Middle: the selected piece.
        var mid = new ScrollViewer { Content = Section("Selected piece", _props), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 16, 0) };
        Grid.SetColumn(mid, 1); root.Children.Add(mid);

        // Right: preview and Create PDF.
        var right = new DockPanel();
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var create = DialogUi.Primary("Create PDF…", isDefault: false);
        create.Click += (_, _) => CreatePdf();
        DockPanel.SetDock(create, Dock.Right); top.Children.Add(create);
        top.Children.Add(new TextBlock { Text = "Preview", FontSize = 18, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        DockPanel.SetDock(top, Dock.Top); right.Children.Add(top);
        DockPanel.SetDock(_status, Dock.Top); right.Children.Add(_status);
        var previewBack = new Border { Background = new SolidColorBrush(Color.FromRgb(0x80, 0x80, 0x80)) { Opacity = 0.18 }, CornerRadius = new CornerRadius(6),
            Child = new ScrollViewer { Content = _pages, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16) } };
        right.Children.Add(previewBack);
        Grid.SetColumn(right, 2); root.Children.Add(right);
        Content = root;

        WirePieces();
        RefreshDesigns();
        LoadDesign();
    }

    // ── Designs ──────────────────────────────────────────────────────────────

    private void RefreshDesigns()
    {
        _loading = true;
        _designs.Items.Clear();
        foreach (var d in _store.All)
        {
            var item = new ComboBoxItem { Content = d.BuiltIn ? $"{d.Name} (built in)" : d.Name, Tag = d };
            _designs.Items.Add(item);
            if (d.Name == _design.Name) _designs.SelectedItem = item;
        }
        _loading = false;
    }

    private void LoadDesign()
    {
        BuildSettings();
        RefreshPieces(0);
        Queue();
    }

    /// <summary>Makes the design editable: a built-in one becomes your own copy first.</summary>
    private ReportDesign Editable()
    {
        if (!_design.BuiltIn) return _design;
        var copy = _design.Clone();
        copy.Name = _design.Name + " (my copy)";
        _design = _store.Add(copy);
        RefreshDesigns();
        _status.Text = $"Saved as your own design, \"{_design.Name}\". The built-in one is unchanged.";
        return _design;
    }

    private void Change(Action<ReportDesign> edit, bool refreshPieces = false)
    {
        if (_loading) return;
        edit(Editable());
        _store.Save();
        if (refreshPieces) RefreshPieces(_pieces.SelectedIndex, rebuildProps: false);
        Queue();
    }

    private void Adopt(ReportDesign d, string name)
    {
        d.Name = name;
        _design = _store.Add(d);
        RefreshDesigns();
        LoadDesign();
    }

    private void NewDesign()
    {
        var d = ReportDesign.Summary().Clone();
        d.Blocks.Insert(0, new ReportBlock { Kind = BlockKind.Heading, Title = "Our network" });
        Adopt(d, "My report");
    }

    private void Rename()
    {
        var d = Editable();
        if (InputDialog.Ask(this, "Rename design", "Name", d.Name) is not { Length: > 0 } name || name == d.Name) return;
        d.Name = _store.FreeName(name.Trim());
        _store.Selected = d.Name;
        _store.Save();
        RefreshDesigns();
    }

    private void Delete()
    {
        if (_design.BuiltIn) { _status.Text = "Built-in designs can't be deleted."; return; }
        if (MessageBox.Show(this, $"Delete the design \"{_design.Name}\"?", Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _store.Mine.Remove(_design);
        _design = ReportDesign.Full();
        _store.Selected = _design.Name;
        _store.Save();
        RefreshDesigns();
        LoadDesign();
    }

    private void Import()
    {
        var pick = new OpenFileDialog { Filter = $"Report design (*.{ReportDesigns.Extension})|*.{ReportDesigns.Extension}" };
        if (pick.ShowDialog(this) != true) return;
        try
        {
            if (ReportDesign.FromJson(File.ReadAllText(pick.FileName)) is { } d) Adopt(d, d.Name);
            else _status.Text = "That file isn't a report design.";
        }
        catch (IOException ex) { _status.Text = ex.Message; }
    }

    private void ExportDesign()
    {
        var save = new SaveFileDialog { Filter = $"Report design (*.{ReportDesigns.Extension})|*.{ReportDesigns.Extension}", FileName = SafeName(_design.Name) };
        if (save.ShowDialog(this) != true) return;
        var copy = _design.Clone();
        File.WriteAllText(save.FileName, copy.ToJson());
        _status.Text = $"Saved {Path.GetFileName(save.FileName)}. Import it on another PC to use the same design.";
    }

    // ── Report settings ──────────────────────────────────────────────────────

    private void BuildSettings()
    {
        _loading = true;
        _settings.Children.Clear();
        var d = _design;
        _settings.Children.Add(Field("Title (empty: the scan's name)", d.Title, v => Change(x => x.Title = v)));
        _settings.Children.Add(Field("Subtitle", d.Subtitle, v => Change(x => x.Subtitle = v)));
        _settings.Children.Add(Field("Company", d.Company, v => Change(x => x.Company = v)));
        _settings.Children.Add(Field("Prepared by", d.PreparedBy, v => Change(x => x.PreparedBy = v)));

        _settings.Children.Add(PageKit.Label("Logo"));
        var logo = new Image { Height = 36, MaxWidth = 140, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 10, 0) };
        if (d.Logo is { } bytes) logo.Source = Bitmap(bytes);
        var logoRow = Wrap(Small(d.Logo == null ? "Choose…" : "Change…", ChooseLogo));
        logoRow.Children.Insert(0, logo);
        if (d.Logo != null) logoRow.Children.Add(Small("Remove", () => { Change(x => x.LogoBase64 = null); BuildSettings(); }));
        _settings.Children.Add(logoRow);

        _settings.Children.Add(PageKit.Label("Colour"));
        var swatches = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        foreach (var hex in Charts.Series.Take(7).Append("#3b3b3b"))
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var b = new Button
            {
                Width = 28, Height = 28, Margin = new Thickness(0, 0, 6, 6), Background = new SolidColorBrush(color), ToolTip = hex,
                BorderThickness = new Thickness(string.Equals(hex, d.Accent, StringComparison.OrdinalIgnoreCase) ? 3 : 0),
            };
            b.SetResourceReference(BorderBrushProperty, "TextFillColorPrimaryBrush");
            b.Click += (_, _) => { Change(x => x.Accent = hex); BuildSettings(); };
            swatches.Children.Add(b);
        }
        _settings.Children.Add(swatches);

        var paper = new ComboBox { Width = 140, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
        paper.Items.Add("Letter"); paper.Items.Add("A4");
        paper.SelectedIndex = d.A4 ? 1 : 0;
        paper.SelectionChanged += (_, _) => Change(x => x.A4 = paper.SelectedIndex == 1);
        _settings.Children.Add(PageKit.Label("Paper"));
        _settings.Children.Add(paper);
        _settings.Children.Add(Check("Cover page", d.Cover, v => Change(x => x.Cover = v)));
        _loading = false;
    }

    private void ChooseLogo()
    {
        var pick = new OpenFileDialog { Filter = "Pictures (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
        if (pick.ShowDialog(this) != true) return;
        var info = new FileInfo(pick.FileName);
        if (info.Length > 1024 * 1024) { _status.Text = "That picture is over 1 MB. Pick a smaller one (a logo of a few hundred pixels is plenty)."; return; }
        var bytes = File.ReadAllBytes(pick.FileName);
        if (Bitmap(bytes) == null) { _status.Text = "That file isn't a picture the report can use."; return; }
        Change(x => x.LogoBase64 = Convert.ToBase64String(bytes));
        BuildSettings();
    }

    // ── Pieces ───────────────────────────────────────────────────────────────

    private void RefreshPieces(int select, bool rebuildProps = true)
    {
        _loading = true;
        _pieces.Items.Clear();
        foreach (var b in _design.Blocks)
        {
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = b.KindName + (b.Half ? "  ·  half width" : ""), FontWeight = FontWeights.SemiBold });
            if (b.Summary is { Length: > 0 } s) text.Children.Add(PageKit.Muted(s));
            var row = new DockPanel();
            var icon = PieceIcon(b.Kind, b.Chart);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            row.Children.Add(text);
            _pieces.Items.Add(new ListBoxItem { Content = row, Tag = b, Padding = new Thickness(8, 6, 8, 6) });
        }
        _pieces.SelectedIndex = _design.Blocks.Count == 0 ? -1 : Math.Clamp(select, 0, _design.Blocks.Count - 1);
        _loading = false;
        if (rebuildProps) BuildProps();
    }

    /// <summary>A glyph per kind of piece (and per chart style), so the list reads at a glance.</summary>
    internal static string PieceGlyph(BlockKind kind, ChartKind chart) => kind switch
    {
        BlockKind.Heading => "\uE8D2",
        BlockKind.Text => "\uE70F",
        BlockKind.Numbers => "\uE8EF",
        BlockKind.Chart => chart switch { ChartKind.Donut => "\uEB05", ChartKind.Bars => "\uE9D2", ChartKind.Meters => "\uEC4A", _ => "\uE80A" },
        BlockKind.AddressMap => "\uF0E2",
        BlockKind.Connections => "\uE968",
        BlockKind.WorthALook => "\uE7BA",
        BlockKind.Devices => "\uE8FD",
        BlockKind.About => "\uE946",
        _ => "\uE7C3",
    };

    private static Border PieceIcon(BlockKind kind, ChartKind chart)
    {
        var glyph = new TextBlock { Text = PieceGlyph(kind, chart), FontSize = 15, Foreground = System.Windows.Media.Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        glyph.SetResourceReference(StyleProperty, "Icon");
        glyph.Foreground = System.Windows.Media.Brushes.White;
        var box = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 10, 0), Child = glyph,
            VerticalAlignment = VerticalAlignment.Center };
        box.SetResourceReference(Border.BackgroundProperty, "BrandBrush");
        return box;
    }

    private ReportBlock? Selected => _pieces.SelectedIndex is var i && i >= 0 && i < _design.Blocks.Count ? _design.Blocks[i] : null;

    private void Move(int by)
    {
        int i = _pieces.SelectedIndex, j = i + by;
        if (i < 0 || j < 0 || j >= _design.Blocks.Count) return;
        Change(d => { var b = d.Blocks[i]; d.Blocks.RemoveAt(i); d.Blocks.Insert(j, b); });
        RefreshPieces(j);
    }

    private void AddPiece()
    {
        var menu = new ContextMenu();
        void Item(string text, Func<ReportBlock> make) =>
            menu.Items.Add(new MenuItem { Header = text, Icon = new TextBlock { Text = PieceGlyph(make().Kind, make().Chart) }.Also(t => t.SetResourceReference(StyleProperty, "Icon")) }.Also(m => m.Click += (_, _) =>
            {
                int at = Math.Max(0, _pieces.SelectedIndex + 1);
                Change(d => d.Blocks.Insert(Math.Min(at, d.Blocks.Count), make()));
                RefreshPieces(at);
            }));
        Item("Chart", () => ReportBlock.Chart_(DataSource.DeviceTypes, ChartKind.Donut, "Device types"));
        Item("Heading", () => new ReportBlock { Kind = BlockKind.Heading, Title = "New section" });
        Item("Text", () => new ReportBlock { Kind = BlockKind.Text, Title = "Notes", Text = "Write anything here." });
        Item("Headline numbers", () => new ReportBlock { Kind = BlockKind.Numbers, Title = "At a glance" });
        Item("Address map", () => new ReportBlock { Kind = BlockKind.AddressMap, Title = "Address map" });
        Item("How it's connected", () => new ReportBlock { Kind = BlockKind.Connections, Title = "How it's connected" });
        Item("Worth a look", () => new ReportBlock { Kind = BlockKind.WorthALook, Title = "Worth a look" });
        Item("Device list", () => new ReportBlock { Kind = BlockKind.Devices, Title = "Devices" });
        Item("About this report", () => new ReportBlock { Kind = BlockKind.About, Title = "About this report" });
        Item("Page break", () => new ReportBlock { Kind = BlockKind.PageBreak });
        menu.PlacementTarget = this; menu.IsOpen = true;
    }

    private void RemovePiece()
    {
        int i = _pieces.SelectedIndex;
        if (i < 0) return;
        Change(d => d.Blocks.RemoveAt(i));
        RefreshPieces(i);
    }

    /// <summary>Drag a piece up or down the list to move it.</summary>
    private void WirePieces()
    {
        Point start = default;
        _pieces.SelectionChanged += (_, _) => { if (!_loading) BuildProps(); };
        _pieces.PreviewMouseLeftButtonDown += (_, e) => start = e.GetPosition(_pieces);
        _pieces.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || _pieces.SelectedIndex < 0) return;
            var d = e.GetPosition(_pieces) - start;
            if (Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            DragDrop.DoDragDrop(_pieces, _pieces.SelectedIndex, DragDropEffects.Move);
        };
        _pieces.Drop += (_, e) =>
        {
            if (e.Data.GetData(typeof(int)) is not int from) return;
            var over = ItemsControl.ContainerFromElement(_pieces, (DependencyObject)e.OriginalSource) as ListBoxItem;
            int to = over != null ? _pieces.Items.IndexOf(over) : _design.Blocks.Count - 1;
            if (to < 0 || to == from) return;
            Change(x => { var b = x.Blocks[from]; x.Blocks.RemoveAt(from); x.Blocks.Insert(to, b); });
            RefreshPieces(to);
        };
    }

    private void BuildProps()
    {
        _props.Children.Clear();
        if (Selected is not { } b) { _props.Children.Add(PageKit.Muted("Pick a piece on the left.")); return; }
        _loading = true;
        _props.Children.Add(new TextBlock { Text = b.KindName, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });
        void Edit(Action<ReportBlock> edit, bool list = true) => Change(d => edit(d.Blocks[_pieces.SelectedIndex]), refreshPieces: list);

        if (b.Kind != BlockKind.PageBreak) _props.Children.Add(Field("Title", b.Title, v => Edit(x => x.Title = v)));
        if (b.Kind == BlockKind.Text) _props.Children.Add(Field("Text", b.Text, v => Edit(x => x.Text = v, list: false), multiline: true));
        if (b.Kind == BlockKind.Chart)
        {
            _props.Children.Add(PageKit.Label("Shows"));
            _props.Children.Add(Combo(Enum.GetValues<DataSource>(), b.Source, Names.Source, v => Edit(x => x.Source = v)));
            _props.Children.Add(PageKit.Label("As"));
            _props.Children.Add(Combo(Enum.GetValues<ChartKind>(), b.Chart, Names.Chart, v => Edit(x => x.Chart = v)));
            _props.Children.Add(PageKit.Muted("Donuts suit a few parts; bars and tables suit long lists; meters suit levels such as supplies and addresses used."));
            _props.Children.Add(PageKit.Label("How many to show"));
            _props.Children.Add(Combo(new[] { 5, 8, 10, 15, 20 }, b.Top, n => n.ToString(), v => Edit(x => x.Top = v)));
        }
        if (b.Kind is BlockKind.Chart or BlockKind.Text or BlockKind.Heading)
            _props.Children.Add(Check("Half width (two in a row sit side by side)", b.Half, v => Edit(x => x.Half = v)));
        if (b.Kind == BlockKind.Devices)
            _props.Children.Add(Check("Show why each device is what we think (evidence)", b.Evidence, v => Edit(x => x.Evidence = v)));
        _loading = false;
    }

    // ── Preview and PDF ──────────────────────────────────────────────────────

    private void Queue() { _debounce.Stop(); _debounce.Start(); }

    private async Task RenderPreview()
    {
        int id = ++_renderId;
        var design = _design.Clone();
        _status.Text = _hosts.Count == 0 ? "No scan results yet: the preview shows an empty report. Run a scan to see your devices in it." : "Updating the preview…";
        try
        {
            var pdf = await Task.Run(() => ScanReport.Render(_hosts, _scanTitle, design));
            var pages = await PdfPages(pdf, 760, 16);
            if (id != _renderId) return;
            _pages.Children.Clear();
            foreach (var p in pages)
                _pages.Children.Add(new Border
                {
                    // Fits the preview column; never wider than the page's own picture.
                    Child = new Image { Source = p, Stretch = Stretch.Uniform, MaxWidth = p.PixelWidth }, Margin = new Thickness(0, 0, 0, 16), Background = Brushes.White,
                    Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 1, Opacity = 0.25 },
                });
            if (_hosts.Count > 0) _status.Text = $"{pages.Count} page{(pages.Count == 1 ? "" : "s")} shown. Changes are saved as you go.";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { if (id == _renderId) _status.Text = $"Couldn't draw the preview: {ex.Message}"; }
    }

    /// <summary>Draws PDF pages to pictures with Windows' own PDF reader.</summary>
    private static async Task<List<BitmapSource>> PdfPages(byte[] pdf, uint width, int max)
    {
        var list = new List<BitmapSource>();
        using var input = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        await input.WriteAsync(pdf.AsBuffer());
        input.Seek(0);
        var doc = await Windows.Data.Pdf.PdfDocument.LoadFromStreamAsync(input);
        for (uint i = 0; i < Math.Min(doc.PageCount, (uint)max); i++)
        {
            using var page = doc.GetPage(i);
            using var output = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            await page.RenderToStreamAsync(output, new Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = width });
            var ms = new MemoryStream();
            await output.AsStreamForRead().CopyToAsync(ms);
            ms.Position = 0;
            var bmp = new BitmapImage();
            bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = ms; bmp.EndInit(); bmp.Freeze();
            list.Add(bmp);
        }
        return list;
    }

    private void CreatePdf()
    {
        var save = new SaveFileDialog { Filter = "PDF report (*.pdf)|*.pdf", FileName = SafeName($"{_scanTitle} report") + ".pdf" };
        if (save.ShowDialog(this) != true) return;
        SaveAndClose(save.FileName, openAfter: true);
    }

    /// <summary>Writes the PDF; when it's saved, the designer closes (its job is done) and the PDF opens.
    /// On an error it stays open so nothing is lost.</summary>
    internal bool SaveAndClose(string path, bool openAfter)
    {
        try { ScanReport.Write(path, _hosts, _scanTitle, _design); }
        catch (Exception ex) { _status.Text = $"Couldn't save the PDF: {ex.Message}"; return false; }
        Close();
        if (!openAfter) return true;
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(Owner, $"The PDF was saved to:\n{path}\n\nWindows couldn't open it ({ex.Message}). Is a PDF viewer installed?",
                App.AppName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        return true;
    }

    // ── Small parts ──────────────────────────────────────────────────────────

    private static BitmapImage? Bitmap(byte[] bytes)
    {
        try
        {
            var b = new BitmapImage();
            b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(bytes); b.EndInit(); b.Freeze();
            return b;
        }
        catch (Exception e) when (e is NotSupportedException or FileFormatException or InvalidOperationException) { return null; }
    }

    private static string SafeName(string name) => string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

    private static Border Section(string title, UIElement body) => new()
    {
        Margin = new Thickness(0, 14, 0, 0),
        Child = new StackPanel { Children = { new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) }, body } },
    };

    private static WrapPanel Wrap(params UIElement[] items)
    {
        var w = new WrapPanel { Margin = new Thickness(0, 8, 0, 4) };
        foreach (var i in items) w.Children.Add(i);
        return w;
    }

    private static Button Small(string text, Action click)
    {
        var b = new Button { Content = text, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(10, 4, 10, 4) };
        b.Click += (_, _) => click();
        return b;
    }

    private static StackPanel Field(string label, string value, Action<string> changed, bool multiline = false)
    {
        var box = new TextBox
        {
            Text = value, Margin = new Thickness(0, 0, 0, 8), AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinHeight = multiline ? 120 : 0, VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
        };
        box.TextChanged += (_, _) => changed(box.Text);
        return new StackPanel { Children = { PageKit.Label(label), box } };
    }

    private static CheckBox Check(string text, bool value, Action<bool> changed)
    {
        var c = new CheckBox { Content = text, IsChecked = value, Margin = new Thickness(0, 4, 0, 8) };
        c.Click += (_, _) => changed(c.IsChecked == true);
        return c;
    }

    private static ComboBox Combo<T>(IEnumerable<T> values, T current, Func<T, string> name, Action<T> changed)
    {
        var c = new ComboBox { Margin = new Thickness(0, 0, 0, 8), MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var v in values)
        {
            var item = new ComboBoxItem { Content = name(v), Tag = v };
            c.Items.Add(item);
            if (EqualityComparer<T>.Default.Equals(v, current)) c.SelectedItem = item;
        }
        c.SelectionChanged += (_, _) => { if (c.SelectedItem is ComboBoxItem { Tag: T v }) changed(v); };
        return c;
    }
}

internal static class FluentExtensions
{
    public static T Also<T>(this T value, Action<T> act) { act(value); return value; }
}
