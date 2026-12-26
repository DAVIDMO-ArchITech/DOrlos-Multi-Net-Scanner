using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;
using System.Windows.Threading;
using Microsoft.Win32;
using MultiNetScanner.Core;
using MultiNetScanner.Services;

namespace MultiNetScanner.Views;

/// <summary>
/// Report Creator. The report itself is where you work: click anything on a page to select it (a box goes round it)
/// and its settings show at the top left; double-click text to type over it in place; drag a widget from the bottom
/// left onto a page to add it, or drag a piece already on the page to move it. Dropped beside a text or chart piece,
/// a widget sits next to it and the text moves over to make room. Changes are saved as you go, with undo.
/// The preview is the real PDF: each part carries an invisible tag while previewing, read back to know what sits where.
/// </summary>
public sealed partial class ReportDesigner : Window
{
    private const uint RasterWidth = 900;
    private const string MoveFormat = "mns-report-move", WidgetFormat = "mns-report-widget";

    private IReadOnlyList<HostResult> _hosts;
    private string _scanTitle;

    /// <summary>
    /// Where the report's devices can come from besides the scan it opened with. <paramref name="Load"/> opens a saved
    /// scan in the app (replacing the current tab's results) and returns its devices; it throws when it can't.
    /// <paramref name="Replaces"/> says what loading would replace, for the warning.
    /// </summary>
    public sealed record ScanSource(Func<string> Replaces, Func<string, (IReadOnlyList<HostResult> Hosts, string Title)> Load, string Folder);

    private readonly ScanSource? _source;
    private readonly (IReadOnlyList<HostResult> Hosts, string Title) _opened;
    private bool _loadedIntoApp;
    private string? _picked;
    private RadioButton? _fromLive, _fromSaved;
    private StackPanel? _savedRow;
    private TextBlock? _pickedName;
    private Button? _loadButton;
    private readonly ReportDesigns _store = ReportDesigns.Current;
    private ReportDesign _design;

    private readonly ComboBox _designs = new() { MinWidth = 230, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _props = new();
    private readonly ScrollViewer _propsScroll;
    private readonly StackPanel _pages = new();
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 16, 0) };
    private readonly Button _undoButton, _redoButton;
    private readonly ComboBox _zoom = new() { Width = 110, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Zoom (Ctrl+mouse wheel)" };
    private static readonly (string Name, double Scale)[] Zooms = [("Fit width", 0), ("50%", 0.5), ("75%", 0.75), ("100%", 1), ("125%", 1.25), ("150%", 1.5), ("200%", 2)];
    /// <summary>Page width on screen at 100%: a Letter page is 8.5 inches.</summary>
    private const double ScreenPageWidth = 816;
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(450) };

    // Where everything landed in the last render.
    private List<PdfLinks.Page> _pageSizes = [];
    private List<PdfPart> _parts = [];
    private readonly List<Canvas> _overlays = [];

    private string? _selected, _hover;
    private (DropPlan Plan, int Page)? _drop;
    private int? _dragFrom;
    private Point _dragStart;
    private TextBox? _inline;
    private bool _loading;
    private int _renderId;

    private readonly List<string> _undo = [], _redo = [];
    private string? _snapKey;
    private DateTime _snapAt;

    public static void Open(Window? owner, IReadOnlyList<HostResult> hosts, string scanTitle, ScanSource? source = null) =>
        new ReportDesigner(owner, hosts, scanTitle, source).ShowDialog();

    private ReportDesigner(Window? owner, IReadOnlyList<HostResult> hosts, string scanTitle, ScanSource? source = null)
    {
        _hosts = hosts; _scanTitle = scanTitle;
        _source = source; _opened = (hosts, scanTitle);
        _design = _store.Active;
        Title = "Report Creator";
        Owner = owner;
        Width = 1420; Height = 920; MinWidth = 1080; MinHeight = 640;
        WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "ApplicationBackgroundBrush");
        SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        _debounce.Tick += (_, _) => { _debounce.Stop(); _ = RenderPreview(); };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());

        // ── Top bar: the design, undo/redo, report settings, Create PDF ──
        var bar = new DockPanel { Margin = new Thickness(16, 12, 16, 10) };
        var create = DialogUi.Primary("Export Now", isDefault: false);
        create.ToolTip = "Save this report as PDF (with this design), Word or HTML";
        create.Click += (_, _) => ExportNow();
        DockPanel.SetDock(create, Dock.Right);
        bar.Children.Add(create);
        foreach (var (name, _) in Zooms) _zoom.Items.Add(name);
        _zoom.SelectedIndex = 3;
        _zoom.SelectionChanged += (_, _) => ApplyZoom();
        var zoomRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 12, 0) };
        zoomRow.Children.Add(IconButton("\uE71F", "Zoom out", _ => _zoom.SelectedIndex = Math.Max(1, _zoom.SelectedIndex - 1)));
        zoomRow.Children.Add(_zoom);
        zoomRow.Children.Add(IconButton("\uE8A3", "Zoom in", _ => _zoom.SelectedIndex = Math.Min(Zooms.Length - 1, Math.Max(1, _zoom.SelectedIndex + 1))));
        DockPanel.SetDock(zoomRow, Dock.Right);
        bar.Children.Add(zoomRow);
        var leftBar = new StackPanel { Orientation = Orientation.Horizontal };
        leftBar.Children.Add(new TextBlock { Text = "Design", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        _designs.SelectionChanged += (_, _) =>
        {
            if (_loading || _designs.SelectedItem is not ComboBoxItem { Tag: ReportDesign d }) return;
            _design = d; _store.Selected = d.Name; _store.Save();
            _undo.Clear(); _redo.Clear();
            Select(null);
            Queue(now: true);
        };
        leftBar.Children.Add(_designs);
        leftBar.Children.Add(IconButton("\uE712", "Design: new, duplicate, rename, delete, import, export", b => DesignMenu(b)));
        leftBar.Children.Add(new Border { Width = 1, Margin = new Thickness(8, 6, 8, 6) }.Also(x => x.SetResourceReference(Border.BackgroundProperty, "DividerStrokeColorDefaultBrush")));
        _undoButton = IconButton("\uE7A7", "Undo (Ctrl+Z)", _ => Undo());
        _redoButton = IconButton("\uE7A6", "Redo (Ctrl+Y)", _ => Redo());
        leftBar.Children.Add(_undoButton);
        leftBar.Children.Add(_redoButton);
        leftBar.Children.Add(IconButton("\uE713", "Report settings: paper, font, colour, cover page", _ => Select("page"), "Report settings"));
        DockPanel.SetDock(leftBar, Dock.Left);
        bar.Children.Add(leftBar);
        _status.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        bar.Children.Add(_status);
        root.Children.Add(bar);

        // ── Body: edit panel over widgets on the left, the report on the right ──
        var body = new Grid { Margin = new Thickness(16, 0, 16, 16) };
        Grid.SetRow(body, 1);
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(350) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        body.ColumnDefinitions.Add(new ColumnDefinition());

        var left = new Grid();
        left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.15, GridUnitType.Star), MinHeight = 160 });
        left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
        left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 160 });
        _propsScroll = new ScrollViewer { Content = _props, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16, 14, 16, 14) };
        left.Children.Add(Panel(_propsScroll));
        var splitter = new GridSplitter { Height = 12, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent, ResizeDirection = GridResizeDirection.Rows, ToolTip = "Drag to resize" };
        Grid.SetRow(splitter, 1);
        left.Children.Add(splitter);
        var palette = Panel(BuildPalette());
        Grid.SetRow(palette, 2);
        left.Children.Add(palette);
        body.Children.Add(left);

        _scroll = new ScrollViewer { Content = _pages, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(24, 20, 24, 8) };
        _scroll.PreviewMouseWheel += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            int i = Math.Max(1, _zoom.SelectedIndex) + (e.Delta > 0 ? 1 : -1);
            _zoom.SelectedIndex = Math.Clamp(i, 1, Zooms.Length - 1);
            e.Handled = true;
        };
        var previewBack = new Border { CornerRadius = new CornerRadius(8), Child = _scroll, ClipToBounds = true };
        previewBack.SetResourceReference(Border.BackgroundProperty, "SubtleFillColorSecondaryBrush");
        previewBack.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource == previewBack || e.OriginalSource == _scroll || e.OriginalSource == _pages) Select(null); };
        // Above the report: where its devices come from (the live scan, or a saved scan loaded into the app).
        var right = new DockPanel();
        if (_source != null)
        {
            var from = SourceBar();
            DockPanel.SetDock(from, Dock.Top);
            right.Children.Add(from);
        }
        right.Children.Add(previewBack);
        Grid.SetColumn(right, 2);
        body.Children.Add(right);
        root.Children.Add(body);
        Content = root;

        PreviewKeyDown += OnKey;
        RefreshDesigns();
        Select(null);
        UpdateUndo();
        Queue(now: true);
    }

    private static Border Panel(UIElement child)
    {
        var b = new Border { Child = child, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) };
        b.SetResourceReference(Border.BackgroundProperty, "CardBackgroundFillColorDefaultBrush");
        b.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        return b;
    }

    // ── Widgets ──────────────────────────────────────────────────────────────

    private sealed record Widget(string Name, string Glyph, string Hint, Func<ReportBlock> Make);

    private static readonly Widget[] Widgets =
    [
        new("Pie chart", "\uEB05", "Splits the devices into parts: kinds, makers, operating systems…",
            () => ReportBlock.Chart_(DataSource.DeviceTypes, ChartKind.Donut, "What's on the network", half: false)),
        new("Bar chart", "\uE9D2", "Bars sized by a number: how long each device took to answer, open ports, or counts per group.",
            () => ReportBlock.Chart_(DataSource.PingTime, ChartKind.Bars, "Time each device took to answer", half: false)),
        new("Gauges", "\uEC4A", "Half-circle dials, all one size: how full each network is, printer supplies…",
            () => ReportBlock.Chart_(DataSource.SubnetUsage, ChartKind.Gauge, "How full each network is", half: false)),
        new("Table", "\uE80A", "A small table of counts and shares.",
            () => ReportBlock.Chart_(DataSource.Makers, ChartKind.Table, "Makers", half: false)),
        new("Heading", "\uE8D2", "A section title, with optional text under it.", () => new ReportBlock { Kind = BlockKind.Heading, Title = "New section" }),
        new("Text", "\uE8E4", "Your own words: a summary, notes, next steps.",
            () => new ReportBlock { Kind = BlockKind.Text, Text = "Write anything here. Double-click this text on the page to type over it." }),
        new("Headline numbers", "\uE8EF", "Five counts in a row: live devices, identified, exact models, new, findings.", () => new ReportBlock { Kind = BlockKind.Numbers }),
        new("Address map", "\uF0E2", "Every address of each /24, showing which answered.", () => new ReportBlock { Kind = BlockKind.AddressMap, Title = "Address map" }),
        new("Network map", "\uE968", "Routers, switches and the kinds of devices behind each.", () => new ReportBlock { Kind = BlockKind.Connections, Title = "How it's connected" }),
        new("Worth a look", "\uE7BA", "Things the scan noticed on the way, such as Telnet left open.", () => new ReportBlock { Kind = BlockKind.WorthALook, Title = "Worth a look" }),
        new("Device list", "\uE8FD", "Every device: a short table, or a card each with its details.", () => new ReportBlock { Kind = BlockKind.Devices, Title = "Device inventory" }),
        new("About", "\uE946", "One paragraph on how the report was made.", () => new ReportBlock { Kind = BlockKind.About, Title = "About this report" }),
        new("How it works", "\uE9F5", "The ways devices were asked and the size of the MAC, device and port databases behind the answers.", () => new ReportBlock { Kind = BlockKind.Engine, Title = "How this scan works" }),
        new("Review notes", "\uE8BD", "The settings worth checking, said in a sentence or two, with the page they're on.", () => new ReportBlock { Kind = BlockKind.Review, Title = "Review notes" }),
        new("Open ports spread", "\uE9D9", "One bar splitting the devices by how many ports they have open: none, one, a few, many.", () => new ReportBlock { Kind = BlockKind.PortSpread, Title = "Open ports across the network" }),
        new("Most open ports", "\uE8CB", "The devices with the most open ports, each linked to its row in the device list.", () => new ReportBlock { Kind = BlockKind.TopDevices, Title = "Devices with the most open ports", Top = 5 }),
        new("Page break", "\uE7C3", "Starts a new page here.", () => new ReportBlock { Kind = BlockKind.PageBreak }),
    ];

    private UIElement BuildPalette()
    {
        var stack = new StackPanel { Margin = new Thickness(14, 12, 14, 12) };
        stack.Children.Add(new TextBlock { Text = "Widgets", FontSize = 15, FontWeight = FontWeights.SemiBold });
        stack.Children.Add(PageKit.Muted("Drag one onto the report. Drop it beside a chart or text to sit next to it, or click it to add it after what's selected."));
        var wrap = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        foreach (var w in Widgets) wrap.Children.Add(Tile(w));
        stack.Children.Add(wrap);
        return new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private Border Tile(Widget w)
    {
        var glyph = new TextBlock { Text = w.Glyph, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center };
        glyph.SetResourceReference(StyleProperty, "Icon");
        glyph.FontSize = 20;
        glyph.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
        var label = new TextBlock { Text = w.Name, FontSize = 11.5, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        var tile = new Border
        {
            Width = 96, Height = 78, Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1),
            Padding = new Thickness(4, 10, 4, 4), Cursor = Cursors.Hand, ToolTip = $"{w.Name}: {w.Hint}",
            Child = new StackPanel { Children = { glyph, label } }, Tag = w,
        };
        tile.SetResourceReference(Border.BackgroundProperty, "SubtleFillColorSecondaryBrush");
        tile.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        tile.MouseEnter += (_, _) => tile.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        tile.MouseLeave += (_, _) => tile.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        Point start = default;
        bool down = false;
        tile.MouseLeftButtonDown += (_, e) => { start = e.GetPosition(tile); down = true; tile.CaptureMouse(); e.Handled = true; };
        tile.MouseMove += (_, e) =>
        {
            if (!down || e.LeftButton != MouseButtonState.Pressed) return;
            var d = e.GetPosition(tile) - start;
            if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            down = false;
            tile.ReleaseMouseCapture();
            DragDrop.DoDragDrop(tile, new DataObject(WidgetFormat, w.Name), DragDropEffects.Copy);
            ClearDrop();
        };
        tile.MouseLeftButtonUp += (_, _) =>
        {
            if (!down) return;
            down = false;
            tile.ReleaseMouseCapture();
            AddWidget(w);
        };
        return tile;
    }

    /// <summary>A click on a widget: adds it after the selected piece (or at the end) and selects it.</summary>
    private void AddWidget(Widget w)
    {
        int at = BlockIndex(_selected) is int i ? Math.Max(i, ScanReport.Partner(_design.Blocks, i)) + 1 : _design.Blocks.Count;
        var block = w.Make();
        Change(d => { d.Blocks.Insert(Math.Min(at, d.Blocks.Count), block); Tidy(d.Blocks); }, structural: true);
        Select($"b{_design.Blocks.IndexOf(block)}", scrollTo: true);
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

    private void DesignMenu(Button anchor)
    {
        var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
        void Item(string text, string glyph, Action act)
        {
            var icon = new TextBlock { Text = glyph };
            icon.SetResourceReference(StyleProperty, "Icon");
            var m = new MenuItem { Header = text, Icon = icon };
            m.Click += (_, _) => act();
            menu.Items.Add(m);
        }
        Item("New blank report", "\uE710", NewDesign);
        Item("Duplicate this design", "\uE8C8", () => Adopt(_design.Clone(), _design.Name + " copy"));
        Item("Rename…", "\uE8AC", Rename);
        Item("Delete", "\uE74D", Delete);
        menu.Items.Add(new Separator());
        Item("Import a design (.mnreport)…", "\uE8E5", Import);
        Item("Export this design…", "\uEDE1", ExportDesign);
        menu.IsOpen = true;
    }

    /// <summary>Makes the design editable: a built-in one becomes your own copy first.</summary>
    private ReportDesign Editable()
    {
        if (!_design.BuiltIn) return _design;
        var copy = _design.Clone();
        copy.Name = _design.Name + " (my copy)";
        _design = _store.Add(copy);
        RefreshDesigns();
        Say($"Saved as your own design, \"{_design.Name}\". The built-in one stays as it was.");
        return _design;
    }

    /// <summary>
    /// Every edit goes through here: snapshot for undo (typing in one field is one step), make the design editable,
    /// edit, save, redraw.
    /// </summary>
    private void Change(Action<ReportDesign> edit, string? key = null, bool structural = false)
    {
        if (_loading) return;
        var now = DateTime.UtcNow;
        if (structural || key == null || key != _snapKey || now - _snapAt > TimeSpan.FromSeconds(2))
        {
            _undo.Add(_design.ToJson());
            if (_undo.Count > 100) _undo.RemoveAt(0);
        }
        _snapKey = structural ? null : key;
        _snapAt = now;
        _redo.Clear();
        edit(Editable());
        _store.Save();
        UpdateUndo();
        Queue(now: structural);
    }

    private void Undo() => Step(_undo, _redo, "Undone.");
    private void Redo() => Step(_redo, _undo, "Redone.");

    private void Step(List<string> from, List<string> to, string said)
    {
        if (from.Count == 0) return;
        var target = ReportDesign.FromJson(from[^1]);
        from.RemoveAt(from.Count - 1);
        if (target == null) return;
        to.Add(_design.ToJson());
        Editable().CopyFrom(target);
        _store.Save();
        _snapKey = null;
        UpdateUndo();
        if (BlockIndex(_selected) is int i && i >= _design.Blocks.Count) _selected = null;
        BuildProps();
        Say(said);
        Queue(now: true);
    }

    private void UpdateUndo()
    {
        _undoButton.IsEnabled = _undo.Count > 0;
        _redoButton.IsEnabled = _redo.Count > 0;
    }

    private void Adopt(ReportDesign d, string name)
    {
        d.Name = name;
        _design = _store.Add(d);
        _undo.Clear(); _redo.Clear(); UpdateUndo();
        RefreshDesigns();
        Select(null);
        Queue(now: true);
    }

    private void NewDesign()
    {
        var d = new ReportDesign { Name = "My report", Blocks = [new ReportBlock { Kind = BlockKind.Heading, Title = "At a glance" }, new ReportBlock { Kind = BlockKind.Numbers }] };
        Adopt(d, "My report");
        Say("A new report with a cover, a heading and the headline numbers. Drag widgets onto it.");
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
        if (_design.BuiltIn) { Say("Built-in designs can't be deleted."); return; }
        if (MessageBox.Show(this, $"Delete the design \"{_design.Name}\"?", Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _store.Mine.Remove(_design);
        _design = ReportDesign.Standard();
        _store.Selected = _design.Name;
        _store.Save();
        _undo.Clear(); _redo.Clear(); UpdateUndo();
        RefreshDesigns();
        Select(null);
        Queue(now: true);
    }

    private void Import()
    {
        var pick = new OpenFileDialog { Filter = $"Report design (*.{ReportDesigns.Extension})|*.{ReportDesigns.Extension}" };
        if (pick.ShowDialog(this) != true) return;
        try
        {
            if (ReportDesign.FromJson(File.ReadAllText(pick.FileName)) is { } d) Adopt(d, d.Name);
            else Say("That file isn't a report design.");
        }
        catch (IOException ex) { Say(ex.Message); }
    }

    private void ExportDesign()
    {
        var save = new SaveFileDialog { Filter = $"Report design (*.{ReportDesigns.Extension})|*.{ReportDesigns.Extension}", FileName = SafeName(_design.Name) };
        if (save.ShowDialog(this) != true) return;
        File.WriteAllText(save.FileName, _design.Clone().ToJson());
        Say($"Saved {Path.GetFileName(save.FileName)}. Import it on another PC to use the same design.");
    }

    // ── Selection and the edit panel ─────────────────────────────────────────

    [GeneratedRegex(@"^b(\d+)(?:\.(\w+))?$")] private static partial Regex BlockId();

    private static int? BlockIndex(string? id) => id != null && BlockId().Match(id) is { Success: true } m ? int.Parse(m.Groups[1].Value) : null;
    private static string? SubPart(string? id) => id != null && BlockId().Match(id) is { Success: true } m && m.Groups[2].Success ? m.Groups[2].Value : null;

    private ReportBlock? SelectedBlock => BlockIndex(_selected) is int i && i < _design.Blocks.Count ? _design.Blocks[i] : null;

    private void Select(string? id, bool scrollTo = false)
    {
        EndInline(commit: true);
        // The lead text of a built-in piece (address map, device list…) is fixed: select the piece instead.
        if (BlockIndex(id) is int i && i < _design.Blocks.Count && SubPart(id) == "text" && _design.Blocks[i].Kind is not (BlockKind.Text or BlockKind.Heading)) id = $"b{i}";
        _selected = id;
        if (scrollTo) _pendingScroll = id;
        BuildProps();
        DrawOverlays();
    }

    private string? _pendingScroll;
    /// <summary>How long the last preview took (for tests).</summary>
    internal string Timing { get; private set; } = "";

    private void BuildProps()
    {
        _loading = true;
        _props.Children.Clear();
        try
        {
            var d = _design;
            switch (_selected)
            {
                case null:
                    Header("\uE8B0", "Click anything in the report to edit it", "A box goes round what you picked and its settings show here. Double-click text on the page to type over it.");
                    Add(PageKit.Muted("Add more with the widgets below: drag one onto the page, or click it."));
                    Add(Small("Report settings", () => Select("page")).Also(b => b.Margin = new Thickness(0, 12, 0, 0)));
                    DeviceListChoice();
                    break;
                case "page":
                    Header("\uE713", "Report settings", "Paper, font and colour for the whole report.");
                    ReportSettings();
                    break;
                case "cover":
                    Header("\uE8A1", "Cover page", "The first page. Click its logo, name or text to change them.");
                    Add(Check("Show a cover page", d.Cover, v => Change(x => x.Cover = v, structural: true)));
                    Add(PageKit.Label("Colour"));
                    Add(Swatches(d.Accent, v => Change(x => x.Accent = v, "accent"), includeUsual: false));
                    break;
                case "cover.logo":
                    Header("\uEB9F", "Logo", "Shown on the cover and at the top of every page.");
                    LogoEditor();
                    break;
                case "cover.brand":
                    Header("\uE8D2", "Product name", "The big name under the logo.");
                    Add(Field("Name (empty: leave it out)", d.Brand, v => Change(x => x.Brand = v, "brand"), focus: false));
                    Add(Small("Use D.Orlo's Multi-Net Scanner", () => { Change(x => x.Brand = ReportDesign.DefaultBrand, structural: true); BuildProps(); }));
                    break;
                case "cover.title":
                    Header("\uE8D2", "Report title", "Empty uses the scan's name.");
                    Add(Field("Title", d.Title, v => Change(x => x.Title = v, "title"), placeholder: _scanTitle));
                    break;
                case "cover.subtitle":
                    Header("\uE8D2", "Line above the title", "Shown in capitals.");
                    Add(Field("Text", d.Subtitle, v => Change(x => x.Subtitle = v, "subtitle")));
                    break;
                case "cover.by":
                case "header":
                case "footer":
                    Header("\uE77B", _selected == "cover.by" ? "Date, company and author" : "Page header and footer",
                        "Shown on the cover and on every page. The date is the day the PDF is made.");
                    Add(Field("Company", d.Company, v => Change(x => x.Company = v, "company")));
                    Add(Field("Prepared by", d.PreparedBy, v => Change(x => x.PreparedBy = v, "by")));
                    break;
                case "cover.numbers":
                    Header("\uE8EF", "Scan numbers", "Counted from the scan: devices found, identified, exact models, open ports and facts gathered.");
                    break;
                case "cover.text":
                    Header("\uE8E4", "Cover text", "The paragraph on the cover. Empty leaves it out.");
                    Add(Field("Text", d.CoverText, v => Change(x => x.CoverText = v, "covertext"), multiline: true));
                    Add(Small("Put back the usual text", () => { Change(x => x.CoverText = ReportDesign.DefaultCoverText, structural: true); BuildProps(); }));
                    break;
                case "empty":
                    Header("\uE710", "An empty report", "Drag a widget from below onto the page to start.");
                    break;
                default:
                    if (SelectedBlock is { } b) BlockProps(b, BlockIndex(_selected)!.Value);
                    else Header("\uE8B0", "Click anything in the report to edit it", "");
                    break;
            }
        }
        finally { _loading = false; }
    }

    private void Add(UIElement e) => _props.Children.Add(e);

    private void Header(string glyph, string title, string hint)
    {
        var icon = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top };
        icon.SetResourceReference(Border.BackgroundProperty, "BrandBrush");
        var g = new TextBlock { Text = glyph, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        g.SetResourceReference(StyleProperty, "Icon");
        g.Foreground = Brushes.White; g.FontSize = 16;
        icon.Child = g;
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        if (hint.Length > 0) text.Children.Add(PageKit.Muted(hint));
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(text);
        Add(row);
    }

    private static string Describe(BlockKind k) => k switch
    {
        BlockKind.Heading => "A section title, with optional text under it.",
        BlockKind.Text => "Your own words: a summary, notes, next steps.",
        BlockKind.Numbers => "Headline counts: how full the networks are, new devices, open ports and review notes (Modern); live, identified, exact models, new and findings (Classic).",
        BlockKind.Chart => "A chart of one thing the scan found. Pick what it shows and how it's drawn.",
        BlockKind.AddressMap => "Every address of each /24, showing which answered and what kind of device each is.",
        BlockKind.Connections => "Routers, switches and the kinds of devices behind each.",
        BlockKind.WorthALook => "Things the scan noticed on the way, such as Telnet left open. Not a security audit.",
        BlockKind.Devices => "Every device: a short table, or a card each with its details.",
        BlockKind.About => "One paragraph on how the report was made.",
        BlockKind.Engine => "The ways devices were asked, and the size of the MAC, device and port databases behind the answers.",
        BlockKind.PageBreak => "Starts a new page here.",
        BlockKind.Review => "The settings worth checking, said in a sentence or two, with the page they're on.",
        BlockKind.PortSpread => "How many devices have no open ports, one, a few or many, as one bar across the network.",
        BlockKind.TopDevices => "The devices with the most open ports, each linked to its row in the device list.",
        _ => "",
    };

    private string WidgetName(ReportBlock b) => b.Kind == BlockKind.Chart
        ? b.Chart switch { ChartKind.Donut => "Pie chart", ChartKind.Bars => "Bar chart", ChartKind.Gauge => "Gauges", ChartKind.Table => "Table", _ => "Level bars" }
        : b.Kind switch { BlockKind.Connections => "Network map", BlockKind.About => "About", _ => b.KindName };

    private void BlockProps(ReportBlock b, int index)
    {
        Header(PieceGlyph(b.Kind, b.Chart), WidgetName(b), Describe(b.Kind));
        void Edit(Action<ReportBlock> edit, string? key = null, bool structural = false) =>
            Change(d => edit(d.Blocks[index]), key == null ? null : $"b{index}.{key}", structural);

        // What the piece says.
        if (b.Kind is not (BlockKind.PageBreak or BlockKind.Numbers))
            Add(Field(b.Kind == BlockKind.Text ? "Title (optional)" : "Title", b.Title, v => Edit(x => x.Title = v, "title"),
                focus: SubPart(_selected) == "title", placeholder: b.Kind == BlockKind.Chart ? Names.Source(b.Source) : ""));
        if (b.Kind is BlockKind.Text or BlockKind.Heading)
            Add(Field(b.Kind == BlockKind.Text ? "Text" : "Text under the heading (optional)", b.Text, v => Edit(x => x.Text = v, "text"),
                multiline: true, focus: SubPart(_selected) == "text"));

        // What a chart shows and how.
        if (b.Kind == BlockKind.Chart)
        {
            Add(PageKit.Label("Shows"));
            var shows = new ComboBox { Margin = new Thickness(0, 0, 0, 10), HorizontalAlignment = HorizontalAlignment.Stretch };
            foreach (var (group, items) in new (string, DataSource[])[]
            {
                ("Counts of devices", [DataSource.DeviceTypes, DataSource.Makers, DataSource.OperatingSystems, DataSource.Services, DataSource.FoundBy, DataSource.ChecksAnswered, DataSource.IdentificationDepth, DataSource.NewVsKnown, DataSource.Confidence]),
                ("Levels", [DataSource.SubnetUsage, DataSource.PrinterSupplies]),
                ("A number for each device", [DataSource.PingTime, DataSource.OpenPortsPerDevice, DataSource.FactsPerDevice]),
            })
            {
                shows.Items.Add(new ComboBoxItem { Content = group.ToUpperInvariant(), IsEnabled = false, FontSize = 11, FontWeight = FontWeights.SemiBold });
                foreach (var s in items)
                {
                    var item = new ComboBoxItem { Content = Names.Source(s), Tag = s, Padding = new Thickness(18, 4, 8, 4) };
                    shows.Items.Add(item);
                    if (s == b.Source) shows.SelectedItem = item;
                }
            }
            shows.SelectionChanged += (_, _) =>
            {
                if (shows.SelectedItem is not ComboBoxItem { Tag: DataSource s }) return;
                Edit(x =>
                {
                    // A title still naming the old source follows the new one.
                    if (x.Title.Length == 0 || x.Title == Names.Source(x.Source)) x.Title = Names.Source(s);
                    x.Source = s;
                }, structural: true);
                BuildProps();
            };
            Add(shows);
            Add(PageKit.Label("Drawn as"));
            var kinds = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var k in new[] { ChartKind.Donut, ChartKind.Bars, ChartKind.Gauge, ChartKind.Meters, ChartKind.Table })
            {
                var t = new ToggleButton { IsChecked = b.Chart == k, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(8, 6, 8, 6), ToolTip = Names.Chart(k), Width = 58 };
                var g = new TextBlock { Text = PieceGlyph(BlockKind.Chart, k), HorizontalAlignment = HorizontalAlignment.Center };
                g.SetResourceReference(StyleProperty, "Icon");
                t.Content = new StackPanel { Children = { g, new TextBlock { Text = k switch { ChartKind.Donut => "Pie", ChartKind.Meters => "Levels", _ => Names.Chart(k) }, FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) } } };
                t.Click += (_, _) => { Edit(x => x.Chart = k, structural: true); BuildProps(); };
                kinds.Children.Add(t);
            }
            Add(kinds);
            Add(PageKit.Muted(b.Source is DataSource.PingTime or DataSource.OpenPortsPerDevice or DataSource.FactsPerDevice
                ? "One bar per device, each as long as its share of the largest value."
                : b.Chart == ChartKind.Gauge ? "Every gauge is the same size; they wrap onto more rows as needed."
                : "Pies suit a few parts; bars and tables suit long lists; gauges and level bars suit levels."));
            Add(PageKit.Label("How many to show").Also(l => l.Margin = new Thickness(0, 10, 0, 4)));
            Add(Combo(new[] { 5, 8, 10, 15, 20, 30 }, b.Top, n => n.ToString(), v => Edit(x => x.Top = v, structural: true)));
        }

        // How the text looks.
        if (b.Kind is BlockKind.Text or BlockKind.Heading or BlockKind.Chart)
        {
            Add(Section(b.Kind == BlockKind.Chart ? "Title style" : "Text style"));
            TextStyle(b, Edit);
        }

        // Width: side by side or a row of its own.
        if (ScanReport.Halfable(b))
        {
            Add(Section("Width"));
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            bool paired = ScanReport.Partner(_design.Blocks, index) >= 0;
            var full = new ToggleButton { Content = "Full width", IsChecked = !paired, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 6, 0) };
            var half = new ToggleButton { Content = "Half, beside the next one", IsChecked = paired, Padding = new Thickness(12, 5, 12, 5) };
            full.Click += (_, _) =>
            {
                Edit(x => x.Half = false, structural: true);
                if (ScanReport.Partner(_design.Blocks, index) is var p && p >= 0) _design.Blocks[p].Half = false;
                Tidy(_design.Blocks); _store.Save(); BuildProps();
            };
            half.Click += (_, _) =>
            {
                Change(d =>
                {
                    d.Blocks[index].Half = true;
                    if (index + 1 < d.Blocks.Count && ScanReport.Halfable(d.Blocks[index + 1])) d.Blocks[index + 1].Half = true;
                    Tidy(d.Blocks);
                }, structural: true);
                if (!_design.Blocks[index].Half) Say("The next piece can't sit beside this one (only charts, headings and text can). Drag a chart or text next to it instead.");
                BuildProps();
            };
            row.Children.Add(full); row.Children.Add(half);
            Add(row);
            Add(PageKit.Muted("Or drag it by the edge of another chart or text on the page to sit beside it.").Also(m => m.Margin = new Thickness(0, 6, 0, 0)));
        }

        if (b.Kind == BlockKind.Devices)
        {
            Add(Check("Short table, one row per device", b.Compact, v => { Edit(x => x.Compact = v, structural: true); BuildProps(); }));
            if (!b.Compact)
                Add(Check("Show why each device is what we think (evidence)", b.Evidence, v => Edit(x => x.Evidence = v, structural: true)));
        }

        // Move, copy, remove.
        Add(Section("Arrange"));
        var actions = new WrapPanel();
        actions.Children.Add(Small("\u2191 Up", () => MoveSelected(-1)).Also(x => x.ToolTip = "Move up (Alt+Up)"));
        actions.Children.Add(Small("\u2193 Down", () => MoveSelected(1)).Also(x => x.ToolTip = "Move down (Alt+Down)"));
        actions.Children.Add(Small("Duplicate", DuplicateSelected).Also(x => x.ToolTip = "Ctrl+D"));
        actions.Children.Add(Small("Remove", RemoveSelected).Also(x => x.ToolTip = "Delete"));
        Add(actions);
    }

    private void TextStyle(ReportBlock b, Action<Action<ReportBlock>, string?, bool> edit)
    {
        var d = _design;
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
        var font = new ComboBox();
        foreach (var f in ReportDesign.Fonts)
        {
            var item = new ComboBoxItem { Content = f, Tag = f, FontFamily = new FontFamily(f) };
            font.Items.Add(item);
            if (f == d.Font) font.SelectedItem = item;
        }
        font.ToolTip = "Font for the whole report";
        font.SelectionChanged += (_, _) => { if (font.SelectedItem is ComboBoxItem { Tag: string f }) Change(x => x.Font = f, structural: true); };
        var size = new ComboBox { ToolTip = "Size in points" };
        foreach (var s in new double[] { 0, 8, 9, 10, 11, 12, 14, 16, 18, 20, 24, 28, 32 })
        {
            var item = new ComboBoxItem { Content = s == 0 ? "Usual" : $"{s:0} pt", Tag = s };
            size.Items.Add(item);
            if (Math.Abs(s - b.Size) < 0.01) size.SelectedItem = item;
        }
        size.SelectionChanged += (_, _) => { if (size.SelectedItem is ComboBoxItem { Tag: double s }) edit(x => x.Size = s, null, true); };
        Grid.SetColumn(size, 2);
        grid.Children.Add(font); grid.Children.Add(size);
        Add(PageKit.Label("Font (whole report) and size"));
        Add(grid);

        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var bold = new ToggleButton { Content = new TextBlock { Text = "B", FontWeight = FontWeights.Bold }, IsChecked = b.Bold, Width = 36, ToolTip = "Bold", Margin = new Thickness(0, 0, 10, 0) };
        bold.Click += (_, _) => edit(x => x.Bold = bold.IsChecked == true, null, true);
        row.Children.Add(bold);
        foreach (var (align, glyph, tip) in new[] { (TextAlign.Left, "\uE8E4", "Left"), (TextAlign.Center, "\uE8E3", "Centre"), (TextAlign.Right, "\uE8E2", "Right") })
        {
            var g = new TextBlock { Text = glyph };
            g.SetResourceReference(StyleProperty, "Icon");
            var t = new ToggleButton { Content = g, IsChecked = b.Align == align, Width = 36, ToolTip = tip, Margin = new Thickness(0, 0, 4, 0) };
            t.Click += (_, _) => { edit(x => x.Align = align, null, true); BuildProps(); };
            row.Children.Add(t);
        }
        Add(row);
        Add(PageKit.Label("Colour"));
        Add(Swatches(b.Color, v => edit(x => x.Color = v, null, true), includeUsual: true));
    }

    private WrapPanel Swatches(string current, Action<string> picked, bool includeUsual)
    {
        var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        var colours = (includeUsual ? new[] { "" } : []).Concat(Charts.Series.Take(7)).Concat(["#191919", "#666666", "#3b3b3b"]).Distinct();
        foreach (var hex in colours)
        {
            bool on = string.Equals(hex, current, StringComparison.OrdinalIgnoreCase);
            var b = new Button
            {
                Width = 28, Height = 28, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(0), ToolTip = hex.Length == 0 ? "Usual colour" : hex,
                BorderThickness = new Thickness(on ? 3 : 1),
                Background = hex.Length == 0 ? Brushes.Transparent : new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
            };
            if (hex.Length == 0) b.Content = new TextBlock { Text = "A", FontWeight = FontWeights.SemiBold };
            b.SetResourceReference(BorderBrushProperty, on ? "TextFillColorPrimaryBrush" : "ControlStrokeColorDefaultBrush");
            b.Click += (_, _) => { picked(hex); BuildProps(); };
            wrap.Children.Add(b);
        }
        return wrap;
    }

    private void ReportSettings()
    {
        var d = _design;
        Add(PageKit.Label("Look"));
        var look = new ComboBox { Width = 200, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10),
            ToolTip = "Modern: a navy band on page one, big page titles, a paged device list. Classic: a cover page and cards." };
        look.Items.Add("Modern"); look.Items.Add("Classic");
        look.SelectedIndex = d.Style == ReportStyle.Modern ? 0 : 1;
        look.SelectionChanged += (_, _) => Change(x => x.Style = look.SelectedIndex == 0 ? ReportStyle.Modern : ReportStyle.Classic, structural: true);
        Add(look);
        Add(PageKit.Label("Paper"));
        var paper = new ComboBox { Width = 160, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
        paper.Items.Add("Letter"); paper.Items.Add("A4");
        paper.SelectedIndex = d.A4 ? 1 : 0;
        paper.SelectionChanged += (_, _) => Change(x => x.A4 = paper.SelectedIndex == 1, structural: true);
        Add(paper);
        Add(PageKit.Label("Font"));
        var font = new ComboBox { Width = 200, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
        foreach (var f in ReportDesign.Fonts)
        {
            var item = new ComboBoxItem { Content = f, Tag = f, FontFamily = new FontFamily(f) };
            font.Items.Add(item);
            if (f == d.Font) font.SelectedItem = item;
        }
        font.SelectionChanged += (_, _) => { if (font.SelectedItem is ComboBoxItem { Tag: string f }) Change(x => x.Font = f, structural: true); };
        Add(font);
        Add(PageKit.Label("Colour (headings, cover stripe)"));
        Add(Swatches(d.Accent, v => Change(x => x.Accent = v, structural: true), includeUsual: false));
        Add(Check("Cover page", d.Cover, v => Change(x => x.Cover = v, structural: true)));
        DeviceListChoice();
        Add(Section("Logo"));
        LogoEditor();
        Add(Section("Header and footer"));
        Add(Field("Company", d.Company, v => Change(x => x.Company = v, "company")));
        Add(Field("Prepared by", d.PreparedBy, v => Change(x => x.PreparedBy = v, "by")));
    }

    /// <summary>The list of every device: off (keeps a report on a big network short), a short table, or a card each.</summary>
    private void DeviceListChoice()
    {
        Add(Section("Device list"));
        var list = _design.Blocks.FirstOrDefault(x => x.Kind == BlockKind.Devices);
        var pick = new ComboBox { Width = 240, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 4), ToolTip = "The list of every device near the end of the report" };
        foreach (var s in DeviceListChoices) pick.Items.Add(s);
        pick.SelectedIndex = list == null ? 0 : list.Compact ? 1 : list.Evidence ? 3 : 2;
        pick.SelectionChanged += (_, _) =>
        {
            int i = pick.SelectedIndex;
            Change(x => SetDeviceList(x, i), structural: true);
            Select(null);
        };
        Add(pick);
        Add(PageKit.Muted("Off keeps a report on a big network short; the short table is one line per device."));
    }

    internal static readonly string[] DeviceListChoices = ["Off", "Short table, one row each", "A card per device", "A card per device, with evidence"];

    /// <summary>0 off, 1 short table, 2 cards, 3 cards with evidence. Turning it on again adds it at the end.</summary>
    internal static void SetDeviceList(ReportDesign d, int choice)
    {
        if (choice <= 0) { d.Blocks.RemoveAll(x => x.Kind == BlockKind.Devices); return; }
        if (!d.Blocks.Any(x => x.Kind == BlockKind.Devices))
        {
            int at = d.Blocks.FindIndex(x => x.Kind == BlockKind.About);
            d.Blocks.Insert(at >= 0 ? at : d.Blocks.Count, new ReportBlock { Kind = BlockKind.Devices, Title = "Devices" });
        }
        foreach (var b in d.Blocks.Where(x => x.Kind == BlockKind.Devices)) { b.Compact = choice == 1; b.Evidence = choice == 3; }
    }

    private void LogoEditor()
    {
        var d = _design;
        var shown = d.ShownLogo;
        var pic = new Image { Height = 64, MaxWidth = 180, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
        if (shown != null) pic.Source = Bitmap(shown);
        Add(shown != null ? pic : PageKit.Muted("No logo."));
        Add(PageKit.Muted(d.NoLogo ? "The report has no logo." : d.Logo != null ? "Your own picture." : "D.Orlo's logo (pick your own to replace it)."));
        var row = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        row.Children.Add(Small("Choose a picture…", ChooseLogo));
        if (d.Logo != null || d.NoLogo) row.Children.Add(Small("Use D.Orlo's logo", () => { Change(x => { x.LogoBase64 = null; x.NoLogo = false; }, structural: true); BuildProps(); }));
        if (!d.NoLogo) row.Children.Add(Small("No logo", () => { Change(x => x.NoLogo = true, structural: true); Select(_selected == "cover.logo" ? "cover" : _selected); }));
        Add(row);
    }

    private void ChooseLogo()
    {
        var pick = new OpenFileDialog { Filter = "Pictures (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
        if (pick.ShowDialog(this) != true) return;
        var info = new FileInfo(pick.FileName);
        if (info.Length > 1024 * 1024) { Say("That picture is over 1 MB. Pick a smaller one (a logo of a few hundred pixels is plenty)."); return; }
        var bytes = File.ReadAllBytes(pick.FileName);
        if (Bitmap(bytes) == null) { Say("That file isn't a picture the report can use."); return; }
        Change(x => { x.LogoBase64 = Convert.ToBase64String(bytes); x.NoLogo = false; }, structural: true);
        BuildProps();
    }

    // ── Arranging ────────────────────────────────────────────────────────────

    private void MoveSelected(int by)
    {
        if (BlockIndex(_selected) is not int i) return;
        int j = i + by;
        if (j < 0 || j >= _design.Blocks.Count) return;
        Change(d => { var b = d.Blocks[i]; d.Blocks.RemoveAt(i); d.Blocks.Insert(j, b); Tidy(d.Blocks); }, structural: true);
        Select($"b{j}", scrollTo: true);
    }

    private void DuplicateSelected()
    {
        if (BlockIndex(_selected) is not int i || i >= _design.Blocks.Count) return;
        var copy = _design.Blocks[i].Clone();
        copy.Half = false;
        int at = Math.Max(i, ScanReport.Partner(_design.Blocks, i)) + 1;
        Change(d => { d.Blocks.Insert(at, copy); Tidy(d.Blocks); }, structural: true);
        Select($"b{_design.Blocks.IndexOf(copy)}", scrollTo: true);
    }

    private void RemoveSelected()
    {
        if (BlockIndex(_selected) is not int i || i >= _design.Blocks.Count) return;
        var name = WidgetName(_design.Blocks[i]);
        Change(d => { d.Blocks.RemoveAt(i); Tidy(d.Blocks); }, structural: true);
        Select(null);
        Say($"Removed the {name.ToLowerInvariant()}. Ctrl+Z brings it back.");
    }

    /// <summary>A half-width piece with nothing beside it goes back to full width, so the page never has gaps.</summary>
    private static void Tidy(List<ReportBlock> blocks)
    {
        for (int i = 0; i < blocks.Count; i++)
            if (blocks[i].Half && (!ScanReport.Halfable(blocks[i]) || ScanReport.Partner(blocks, i) < 0)) blocks[i].Half = false;
    }

    // ── Dragging onto the page ───────────────────────────────────────────────

    /// <summary>Where a drop lands: insert at an index, or beside a piece (which then shares the row).</summary>
    private sealed record DropPlan(int Insert, int Beside, bool Left, Rect Marker, bool Box, string Label);

    private DropPlan? PlanDrop(int page, Point pt, ReportBlock incoming, int? moving)
    {
        var blocks = _design.Blocks;
        var size = page < _pageSizes.Count ? _pageSizes[page] : new PdfLinks.Page(612, 792);
        var rows = _parts.Where(p => p.Page == page && SubPart(p.Id) == null && BlockIndex(p.Id) is int i && i < blocks.Count)
            .Select(p => (Index: BlockIndex(p.Id)!.Value, R: new Rect(p.X, p.Y, p.Width, Math.Max(p.Height, 2)))).ToList();
        double x0 = 36, w = size.Width - 72;
        if (rows.Count == 0)
        {
            bool cover = _parts.Any(p => p.Page == page && p.Id == "cover");
            if (cover) return new DropPlan(0, -1, false, new Rect(24, size.Height - 120, size.Width - 48, 80), true, "Adds it at the start of the report, on the next page");
            return new DropPlan(blocks.Count, -1, false, new Rect(x0, 70, w, 160), true, "Adds it to the report");
        }
        var over = rows.Where(r => r.R.Contains(pt)).OrderBy(r => r.R.Width * r.R.Height).Select(r => (int?)rows.IndexOf(r)).FirstOrDefault();
        if (over is int o)
        {
            var (idx, rect) = rows[o];
            var target = blocks[idx];
            bool besideOk = ScanReport.Halfable(incoming) && ScanReport.Halfable(target) && ScanReport.Partner(blocks, idx) < 0 && moving != idx;
            double fx = (pt.X - rect.X) / Math.Max(1, rect.Width);
            if (besideOk && fx < 0.3)
                return new DropPlan(idx, idx, true, new Rect(rect.X, rect.Y, rect.Width / 2 - 6, rect.Height), true, "Sits on the left; this moves over");
            if (besideOk && fx > 0.7)
                return new DropPlan(idx + 1, idx, false, new Rect(rect.X + rect.Width / 2 + 6, rect.Y, rect.Width / 2 - 6, rect.Height), true, "Sits on the right; this moves over");
            bool before = pt.Y < rect.Y + rect.Height / 2;
            int partner = ScanReport.Partner(blocks, idx);
            var rowRects = rows.Where(r => r.Index == idx || r.Index == partner).Select(r => r.R).ToList();
            double top = rowRects.Min(r => r.Top), bottom = rowRects.Max(r => r.Bottom);
            int at = partner >= 0 ? (before ? Math.Min(idx, partner) : Math.Max(idx, partner) + 1) : before ? idx : idx + 1;
            return new DropPlan(at, -1, false, new Rect(x0, before ? top - 7 : bottom + 4, w, 3), false, "");
        }
        var below = rows.Where(r => r.R.Top >= pt.Y).OrderBy(r => r.R.Top).ToList();
        if (below.Count > 0)
        {
            int idx = below[0].Index, partner = ScanReport.Partner(blocks, idx);
            return new DropPlan(partner >= 0 ? Math.Min(idx, partner) : idx, -1, false, new Rect(x0, below[0].R.Top - 7, w, 3), false, "");
        }
        var last = rows.OrderByDescending(r => r.R.Bottom).First();
        int lp = ScanReport.Partner(blocks, last.Index);
        return new DropPlan(Math.Max(last.Index, lp) + 1, -1, false, new Rect(x0, last.R.Bottom + 4, w, 3), false, "");
    }

    private (ReportBlock Block, int? From)? Dragged(IDataObject data)
    {
        if (data.GetDataPresent(MoveFormat) && data.GetData(MoveFormat) is int from && from < _design.Blocks.Count) return (_design.Blocks[from], from);
        if (data.GetDataPresent(WidgetFormat) && data.GetData(WidgetFormat) is string name && Widgets.FirstOrDefault(w => w.Name == name) is { } widget) return (widget.Make(), null);
        return null;
    }

    private void ApplyDrop(DropPlan plan, ReportBlock incoming, int? from)
    {
        if (from is int f && (plan.Insert == f || plan.Insert == f + 1) && plan.Beside < 0 && ScanReport.Partner(_design.Blocks, f) < 0) return; // dropped where it was
        Change(d =>
        {
            var blocks = d.Blocks;
            var moving = from is int fi ? blocks[fi] : incoming;
            int insert = plan.Insert, beside = plan.Beside;
            if (from is int f2)
            {
                blocks.RemoveAt(f2);
                if (insert > f2) insert--;
                if (beside > f2) beside--;
            }
            if (beside >= 0)
            {
                blocks[beside].Half = true;
                moving.Half = true;
                insert = plan.Left ? beside : beside + 1;
            }
            else moving.Half = false; // a row of its own is full width
            blocks.Insert(Math.Clamp(insert, 0, blocks.Count), moving);
            Tidy(blocks);
            incoming = moving;
        }, structural: true);
        Select($"b{_design.Blocks.IndexOf(incoming)}");
        Say(plan.Beside >= 0 ? "Placed side by side. Drag it into a gap between rows to give it a row of its own." : "");
    }

    private void ClearDrop()
    {
        if (_drop == null) return;
        _drop = null;
        DrawOverlays();
    }

    // ── The page and its overlay ─────────────────────────────────────────────

    private void WireCanvas(Canvas c, int page)
    {
        c.MouseMove += (_, e) =>
        {
            var pt = e.GetPosition(c);
            if (_dragFrom is int from && e.LeftButton == MouseButtonState.Pressed)
            {
                if ((pt - _dragStart).Length > 6)
                {
                    _dragFrom = null;
                    Say("Drop it between rows, or beside a chart or text.");
                    DragDrop.DoDragDrop(c, new DataObject(MoveFormat, from), DragDropEffects.Move);
                    ClearDrop();
                }
                return;
            }
            var hit = HitTest(page, pt);
            if (hit != _hover) { _hover = hit; DrawOverlays(); }
            c.Cursor = hit == null ? Cursors.Arrow : BlockIndex(hit) != null && hit == _selected ? Cursors.SizeAll : Cursors.Hand;
        };
        c.MouseLeave += (_, _) => { if (_hover != null) { _hover = null; DrawOverlays(); } };
        c.MouseLeftButtonDown += (_, e) =>
        {
            var pt = e.GetPosition(c);
            var hit = HitTest(page, pt);
            if (e.ClickCount == 2 && hit != null) { Select(hit); BeginInline(hit); e.Handled = true; return; }
            if (hit != _selected) Select(hit);
            _dragFrom = BlockIndex(hit);
            _dragStart = pt;
            Focus();
            e.Handled = true;
        };
        c.MouseLeftButtonUp += (_, _) => _dragFrom = null;
        c.AllowDrop = true;
        c.DragOver += (_, e) =>
        {
            e.Handled = true;
            if (Dragged(e.Data) is not { } d) { e.Effects = DragDropEffects.None; return; }
            var plan = PlanDrop(page, e.GetPosition(c), d.Block, d.From);
            e.Effects = plan == null ? DragDropEffects.None : d.From != null ? DragDropEffects.Move : DragDropEffects.Copy;
            if (plan != _drop?.Plan) { _drop = plan == null ? null : (plan, page); DrawOverlays(); }
            AutoScroll(e.GetPosition(_scroll));
        };
        c.DragLeave += (_, _) => ClearDrop();
        c.Drop += (_, e) =>
        {
            e.Handled = true;
            var d = Dragged(e.Data);
            var plan = d == null ? null : PlanDrop(page, e.GetPosition(c), d.Value.Block, d.Value.From);
            _drop = null;
            if (d != null && plan != null) ApplyDrop(plan, d.Value.Block, d.Value.From);
            else DrawOverlays();
        };
    }

    /// <summary>Scrolls the report while dragging near its top or bottom edge.</summary>
    private void AutoScroll(Point p)
    {
        const double edge = 50;
        if (p.Y < edge) _scroll.ScrollToVerticalOffset(_scroll.VerticalOffset - 18);
        else if (p.Y > _scroll.ViewportHeight - edge) _scroll.ScrollToVerticalOffset(_scroll.VerticalOffset + 18);
    }

    /// <summary>The smallest tagged part under the pointer.</summary>
    private string? HitTest(int page, Point pt) =>
        _parts.Where(p => p.Page == page && Grow(p).Contains(pt.X, pt.Y)).OrderBy(p => Math.Round(Grow(p).Area)).ThenByDescending(p => p.Id.Length).FirstOrDefault()?.Id;

    /// <summary>Page breaks are a point tall on the page: give them something to click.</summary>
    private PdfPart Grow(PdfPart p) => p.Height < 4 ? p with { Y = p.Y - 6, Height = 12 } : p;

    private void DrawOverlays()
    {
        for (int page = 0; page < _overlays.Count; page++)
        {
            var c = _overlays[page];
            c.Children.Clear();
            // Page breaks always show where they are.
            foreach (var p in _parts.Where(p => p.Page == page && SubPart(p.Id) == null && BlockIndex(p.Id) is int i && i < _design.Blocks.Count && _design.Blocks[i].Kind == BlockKind.PageBreak))
            {
                var line = new Line { X1 = p.X, X2 = p.X + p.Width, Y1 = p.Y, Y2 = p.Y, StrokeThickness = 1, StrokeDashArray = [4, 3], Stroke = Accent(0.8) };
                c.Children.Add(line);
                Chip(c, "Page break", p.X + p.Width / 2 - 30, p.Y - 8, Accent(0.85));
            }
            if (_selected != null && BlockIndex(_selected) is int bi && SubPart(_selected) != null)
                foreach (var p in _parts.Where(p => p.Page == page && p.Id == $"b{bi}")) Box(c, Grow(p), Accent(0.45), 1, dashed: true);
            if (_hover != null && _hover != _selected)
                foreach (var p in _parts.Where(p => p.Page == page && p.Id == _hover)) Box(c, Grow(p), Accent(0.75), 1.2, dashed: true);
            if (_selected != null)
            {
                var mine = _parts.Where(p => p.Page == page && p.Id == _selected).ToList();
                foreach (var p in mine) Box(c, Grow(p), Accent(1), 2, dashed: false);
                if (mine.Count > 0 && _parts.First(p => p.Id == _selected).Page == page)
                {
                    var first = Grow(mine[0]);
                    Chip(c, PartName(_selected), first.X, Math.Max(0, first.Y - 17), Accent(1));
                    if (BlockIndex(_selected) is int si && SubPart(_selected) == null) Toolbar(c, first, si);
                }
            }
            if (_drop is { } drop && drop.Page == page)
            {
                var m = drop.Plan.Marker;
                var r = new Rectangle { Width = m.Width, Height = m.Height, RadiusX = 3, RadiusY = 3, Fill = drop.Plan.Box ? Accent(0.18) : Accent(1), Stroke = drop.Plan.Box ? Accent(1) : null, StrokeThickness = 1.5, StrokeDashArray = drop.Plan.Box ? [4, 2] : null, IsHitTestVisible = false };
                Canvas.SetLeft(r, m.X); Canvas.SetTop(r, m.Y);
                c.Children.Add(r);
                if (drop.Plan.Label.Length > 0) Chip(c, drop.Plan.Label, m.X + 6, m.Y + 6, Accent(1));
            }
        }
        if (_pendingScroll != null && _parts.FirstOrDefault(p => p.Id == _pendingScroll) is { } target && target.Page < _overlays.Count)
        {
            _pendingScroll = null;
            var canvas = _overlays[target.Page];
            Dispatcher.BeginInvoke(() =>
            {
                _pages.UpdateLayout();
                if (!canvas.IsDescendantOf(_pages)) return;
                var top = canvas.TransformToAncestor(_pages).Transform(new Point(target.X, target.Y)).Y;
                var bottom = canvas.TransformToAncestor(_pages).Transform(new Point(target.X, target.Y + target.Height)).Y;
                // Only scroll when it's out of sight: above the view, or below it.
                if (top < _scroll.VerticalOffset || bottom > _scroll.VerticalOffset + _scroll.ViewportHeight)
                    _scroll.ScrollToVerticalOffset(Math.Max(0, top - 60));
            }, DispatcherPriority.Background);
        }
    }

    private string PartName(string id) => id switch
    {
        "cover" => "Cover page", "cover.logo" => "Logo", "cover.brand" => "Product name", "cover.title" => "Report title",
        "cover.subtitle" => "Line above the title", "cover.by" => "Date, company, author", "cover.numbers" => "Scan numbers",
        "cover.text" => "Cover text", "header" => "Page header", "footer" => "Page footer", "empty" => "Empty report",
        _ when SelectedBlockFor(id) is { } b => SubPart(id) switch { "title" => WidgetName(b) + " · title", "text" => WidgetName(b) + " · text", _ => WidgetName(b) },
        _ => id,
    };

    private ReportBlock? SelectedBlockFor(string id) => BlockIndex(id) is int i && i < _design.Blocks.Count ? _design.Blocks[i] : null;

    private Brush Accent(double opacity)
    {
        var c = (TryFindResource("AccentBrush") as SolidColorBrush)?.Color ?? Color.FromRgb(0x25, 0x7d, 0xe0);
        return new SolidColorBrush(Color.FromArgb((byte)(opacity * 255), c.R, c.G, c.B));
    }

    private static void Box(Canvas c, PdfPart p, Brush stroke, double thickness, bool dashed)
    {
        var r = new Rectangle
        {
            Width = p.Width + 6, Height = p.Height + 6, Stroke = stroke, StrokeThickness = thickness, RadiusX = 4, RadiusY = 4,
            StrokeDashArray = dashed ? [3, 2] : null, IsHitTestVisible = false,
        };
        Canvas.SetLeft(r, p.X - 3); Canvas.SetTop(r, p.Y - 3);
        c.Children.Add(r);
    }

    private static void Chip(Canvas c, string text, double x, double y, Brush back)
    {
        var chip = new Border
        {
            Background = back, CornerRadius = new CornerRadius(3), Padding = new Thickness(5, 1, 5, 1), IsHitTestVisible = false,
            Child = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 8.5, FontWeight = FontWeights.SemiBold, FontFamily = new FontFamily("Segoe UI") },
        };
        Canvas.SetLeft(chip, x); Canvas.SetTop(chip, y);
        c.Children.Add(chip);
    }

    /// <summary>Small buttons on the selected piece: up, down, duplicate, remove.</summary>
    private void Toolbar(Canvas c, PdfPart p, int index)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        void B(string glyph, string tip, Action act)
        {
            var g = new TextBlock { Text = glyph, FontSize = 9, Foreground = Brushes.White, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets") };
            var b = new Button { Content = g, Width = 18, Height = 16, Padding = new Thickness(0), Margin = new Thickness(1, 0, 0, 0), ToolTip = tip, Background = Accent(1), BorderThickness = new Thickness(0), Cursor = Cursors.Hand };
            b.Template = ChipButton();
            b.Click += (_, _) => act();
            bar.Children.Add(b);
        }
        if (index > 0) B("\uE70E", "Move up", () => MoveSelected(-1));
        if (index < _design.Blocks.Count - 1) B("\uE70D", "Move down", () => MoveSelected(1));
        B("\uE8C8", "Duplicate", DuplicateSelected);
        B("\uE74D", "Remove", RemoveSelected);
        bar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(bar, p.X + p.Width + 3 - bar.DesiredSize.Width);
        Canvas.SetTop(bar, Math.Max(0, p.Y - 17));
        c.Children.Add(bar);
    }

    private static ControlTemplate? _chipButton;
    private static ControlTemplate ChipButton()
    {
        if (_chipButton != null) return _chipButton;
        var t = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(content);
        t.VisualTree = border;
        return _chipButton = t;
    }

    // ── Typing over text on the page ─────────────────────────────────────────

    private bool TextTarget(string id, out Func<string> get, out Action<string> set, out bool multiline)
    {
        var d = _design;
        multiline = false;
        (get, set) = id switch
        {
            "cover.brand" => (() => d.Brand, v => Change(x => x.Brand = v, "brand")),
            "cover.title" => (() => d.Title.Length > 0 ? d.Title : _scanTitle, v => Change(x => x.Title = v == _scanTitle ? "" : v, "title")),
            "cover.subtitle" => (() => d.Subtitle, v => Change(x => x.Subtitle = v, "subtitle")),
            "cover.text" => (() => d.CoverText, v => Change(x => x.CoverText = v, "covertext")),
            _ => ((Func<string>, Action<string>))(null!, null!),
        };
        if (id == "cover.text") multiline = true;
        if (get != null) return true;
        if (BlockIndex(id) is int i && i < d.Blocks.Count)
        {
            var b = d.Blocks[i];
            if (SubPart(id) == "title" && b.Kind is not (BlockKind.PageBreak or BlockKind.Numbers))
            {
                get = () => b.Title.Length > 0 ? b.Title : b.Kind == BlockKind.Chart ? Names.Source(b.Source) : "";
                set = v => Change(x => x.Blocks[i].Title = v, $"b{i}.title");
                return true;
            }
            if (SubPart(id) == "text" && b.Kind is BlockKind.Text or BlockKind.Heading)
            {
                multiline = true;
                get = () => b.Text;
                set = v => Change(x => x.Blocks[i].Text = v, $"b{i}.text");
                return true;
            }
        }
        return false;
    }

    private void BeginInline(string id)
    {
        EndInline(commit: true);
        if (!TextTarget(id, out var get, out var set, out var multiline)) return;
        var part = _parts.FirstOrDefault(p => p.Id == id);
        if (part == null || part.Page >= _overlays.Count) return;
        var c = _overlays[part.Page];
        double size = multiline ? 10 : Math.Clamp(part.Height * 0.62, 8, 30);
        var box = new TextBox
        {
            Text = get(), AcceptsReturn = multiline, TextWrapping = TextWrapping.Wrap, FontSize = size, Width = Math.Max(part.Width + 8, 160),
            MinHeight = part.Height + 8, Padding = new Thickness(2), Background = new SolidColorBrush(Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF)),
            Foreground = Brushes.Black, CaretBrush = Brushes.Black, BorderThickness = new Thickness(2), BorderBrush = Accent(1),
            ToolTip = multiline ? "Ctrl+Enter or click away to finish; Esc to cancel" : "Enter or click away to finish; Esc to cancel",
        };
        box.Style = null;
        Canvas.SetLeft(box, part.X - 4); Canvas.SetTop(box, part.Y - 4);
        string original = box.Text;
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { box.Text = original; EndInline(commit: false); e.Handled = true; }
            else if (e.Key == Key.Enter && (!multiline || Keyboard.Modifiers == ModifierKeys.Control)) { EndInline(commit: true); e.Handled = true; }
        };
        bool focused = false;
        box.GotKeyboardFocus += (_, _) => focused = true;
        box.LostKeyboardFocus += (_, _) => { if (focused) EndInline(commit: true); };
        box.Tag = (set, original);
        _inline = box;
        c.Children.Add(box);
        box.Focus();
        box.SelectAll();
        Say(multiline ? "Type over it. Ctrl+Enter or click away to finish, Esc to cancel." : "Type over it. Enter or click away to finish, Esc to cancel.");
    }

    private void EndInline(bool commit)
    {
        if (_inline is not { } box) return;
        _inline = null;
        var (set, original) = ((Action<string>, string))box.Tag;
        if (box.Parent is Canvas c) c.Children.Remove(box);
        if (commit && box.Text != original)
        {
            set(box.Text);
            _snapKey = null;
            Queue(now: true);
            BuildProps();
        }
        Say("");
    }

    // ── Keys ─────────────────────────────────────────────────────────────────

    private void OnKey(object sender, KeyEventArgs e)
    {
        bool typing = Keyboard.FocusedElement is TextBox or ComboBox;
        var mods = Keyboard.Modifiers;
        if (mods == ModifierKeys.Control && e.Key == Key.Z && !typing) { Undo(); e.Handled = true; }
        else if (((mods == ModifierKeys.Control && e.Key == Key.Y) || (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.Z)) && !typing) { Redo(); e.Handled = true; }
        else if (typing) return;
        else if (e.Key == Key.Delete && BlockIndex(_selected) != null) { RemoveSelected(); e.Handled = true; }
        else if (mods == ModifierKeys.Control && e.Key == Key.D) { DuplicateSelected(); e.Handled = true; }
        else if (mods == ModifierKeys.Alt && e.SystemKey is Key.Up or Key.Down) { MoveSelected(e.SystemKey == Key.Up ? -1 : 1); e.Handled = true; }
        else if (e.Key == Key.Escape && _selected != null) { Select(null); e.Handled = true; }
        else if (e.Key == Key.F2 && _selected != null) { BeginInline(_selected); e.Handled = true; }
    }

    // ── Preview and PDF ──────────────────────────────────────────────────────

    private void Queue(bool now = false)
    {
        _debounce.Stop();
        if (now) _ = RenderPreview();
        else _debounce.Start();
    }

    private async Task RenderPreview()
    {
        _debounce.Stop();
        int id = ++_renderId;
        var design = _design.Clone();
        if (_hosts.Count == 0) Say("No scan results yet: the report is empty. Run a scan, or choose Saved scan to load one.");
        try
        {
            var sw = Stopwatch.StartNew();
            var pdf = await Task.Run(() => ScanReport.Render(_hosts, _scanTitle, design, tagged: true));
            if (id != _renderId) return;
            long tPdf = sw.ElapsedMilliseconds;
            var (sizes, parts) = await Task.Run(() => PdfLinks.Read(pdf));
            var pages = await PdfPages(pdf, RasterWidth, 60);
            if (id != _renderId) return;
            long tRaster = sw.ElapsedMilliseconds;
            Timing = $"pdf {tPdf} ms, pictures {tRaster - tPdf} ms";
            double offset = _scroll.VerticalOffset;
            _pageSizes = sizes; _parts = parts;
            ShowPages(pages);
            _ = _scroll.Dispatcher.BeginInvoke(() => _scroll.ScrollToVerticalOffset(offset), DispatcherPriority.Loaded);
            if (_selected != null && _selected != "page" && !_parts.Any(p => p.Id == _selected)) { _selected = null; BuildProps(); }
            DrawOverlays();
            if (_status.Text.Length == 0 || _status.Tag as string == "pages")
            {
                Say($"{sizes.Count} page{(sizes.Count == 1 ? "" : "s")}{(pages.Count < sizes.Count ? $" (first {pages.Count} shown)" : "")} · saved as you go");
                _status.Tag = "pages";
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { LastError = ex.ToString(); if (id == _renderId) Say($"Couldn't draw the preview: {ex.Message}"); }
    }

    /// <summary>The last preview error, for tests.</summary>
    internal string LastError { get; private set; } = "";

    private void ShowPages(List<BitmapSource> images)
    {
        _pages.Children.Clear();
        _overlays.Clear();
        for (int i = 0; i < images.Count; i++)
        {
            var size = i < _pageSizes.Count ? _pageSizes[i] : new PdfLinks.Page(612, 792);
            var grid = new Grid { Width = size.Width, Height = size.Height };
            grid.Children.Add(new Image { Source = images[i], Stretch = Stretch.Fill });
            var canvas = new Canvas { Background = Brushes.Transparent, ClipToBounds = false };
            WireCanvas(canvas, i);
            grid.Children.Add(canvas);
            // A plain edge, not a drop shadow: shadows on twenty big pages make every redraw slow.
            var frame = new Border { Child = grid, Background = Brushes.White, BorderThickness = new Thickness(0.75) };
            frame.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
            _pages.Children.Add(new Viewbox { Child = frame, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 0, 22), HorizontalAlignment = HorizontalAlignment.Center });
            _overlays.Add(canvas);
        }
        ApplyZoom();
    }

    /// <summary>Fit width scales each page to the view; otherwise a fixed size, 100% being the paper's real size.</summary>
    private void ApplyZoom()
    {
        double scale = Zooms[Math.Max(0, _zoom.SelectedIndex)].Scale;
        _scroll.HorizontalScrollBarVisibility = scale == 0 ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        foreach (var v in _pages.Children.OfType<Viewbox>())
        {
            if (scale == 0) { v.Width = double.NaN; v.MaxWidth = double.PositiveInfinity; }
            else { v.Width = ScreenPageWidth * scale; v.MaxWidth = double.PositiveInfinity; }
        }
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

    /// <summary>
    /// Export Now: the export window with only the report formats. The PDF uses this design; Word and HTML are the
    /// app's own (the columns picked). One kind asks for a file; more ask for a folder and a name, each adding its extension.
    /// </summary>
    private void ExportNow()
    {
        EndInline(commit: true);
        if (ExportFormatDialog.Ask(this, _hosts.Count, reportsOnly: true) is not { Formats.Count: > 0 } choice) return;
        var formats = choice.Formats;
        var settings = AppSettings.Current;
        var folder = Directory.Exists(settings.LastFolder) ? settings.LastFolder : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var name = SafeName($"{_scanTitle} report");
        string dir, stem;
        if (formats.Count == 1)
        {
            var (_, fname, fext) = Exporter.Formats.First(f => f.Format == formats[0]);
            var dlg = new SaveFileDialog { Title = "Export the report", FileName = name, Filter = $"{fname} (*.{fext})|*.{fext}", DefaultExt = fext, InitialDirectory = folder };
            if (dlg.ShowDialog(this) != true) return;
            dir = Path.GetDirectoryName(dlg.FileName) ?? ""; stem = Path.GetFileNameWithoutExtension(dlg.FileName);
        }
        else
        {
            var dlg = new SaveFileDialog
            {
                Title = $"Export the report as {formats.Count} kinds of file: pick a folder and a name (each adds its own extension)",
                FileName = name, Filter = "Every chosen kind of file|*.*", AddExtension = false, OverwritePrompt = false, InitialDirectory = folder,
            };
            if (dlg.ShowDialog(this) != true) return;
            dir = Path.GetDirectoryName(dlg.FileName) ?? ""; stem = Path.GetFileName(dlg.FileName);
            var typed = Path.GetExtension(stem).TrimStart('.');
            if (typed.Length > 0 && Exporter.Formats.Any(f => formats.Contains(f.Format) && f.Ext.Equals(typed, StringComparison.OrdinalIgnoreCase)))
                stem = Path.GetFileNameWithoutExtension(stem);
            var existing = formats.Select(f => Path.Combine(dir, $"{stem}.{Exporter.Formats.First(x => x.Format == f).Ext}")).Where(File.Exists).Select(Path.GetFileName).ToList();
            if (existing.Count > 0 && MessageBox.Show(this, $"These files are already there and will be replaced:\n\n{string.Join("\n", existing)}\n\nReplace them?",
                    Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        }
        var written = new List<string>();
        try
        {
            foreach (var f in formats)
            {
                var path = Path.Combine(dir, $"{stem}.{Exporter.Formats.First(x => x.Format == f).Ext}");
                if (f == ExportFormat.Pdf) ScanReport.Write(path, _hosts, _scanTitle, _design);
                else Exporter.Export(path, _hosts, f, _scanTitle, ColumnPicker.Current);
                written.Add(path);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Say($"Couldn't save the report: {ex.Message}"); return; }
        settings.LastFolder = dir; settings.Save();
        // Done: the designer closes, as Create PDF did, and the report opens (the PDF when there is one).
        Close();
        var open = written.FirstOrDefault(p => p.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) ?? written[0];
        try { Process.Start(new ProcessStartInfo(open) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(Owner, $"Saved:\n{string.Join("\n", written)}\n\nWindows couldn't open it ({ex.Message}).", App.AppName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    /// <summary>Writes the PDF; when it's saved, the designer closes (its job is done) and the PDF opens.
    /// On an error it stays open so nothing is lost.</summary>
    internal bool SaveAndClose(string path, bool openAfter)
    {
        try { ScanReport.Write(path, _hosts, _scanTitle, _design); }
        catch (Exception ex) { Say($"Couldn't save the PDF: {ex.Message}"); return false; }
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

    // ── Where the devices come from: the live scan, or a saved scan loaded into the app ──

    private StackPanel SourceBar()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8), MinHeight = 34 };
        row.Children.Add(new TextBlock { Text = "Report from", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 10, 0) });
        RadioButton Choice(string text, string tip)
        {
            var r = new RadioButton { Content = text, ToolTip = tip, Margin = new Thickness(0), Padding = new Thickness(10, 5, 10, 5) };
            r.SetResourceReference(StyleProperty, "NavItem");
            r.GroupName = "report-source";
            return r;
        }
        _fromLive = Choice("Live scan", "Build the report from the scan results in the app");
        _fromSaved = Choice("Saved scan", "Build the report from a saved .mnscan file (it opens in the app too)");
        _fromLive.IsChecked = true;
        _fromLive.Checked += (_, _) => UseLive();
        _fromSaved.Checked += (_, _) => { if (_savedRow != null) _savedRow.Visibility = Visibility.Visible; };
        row.Children.Add(_fromLive);
        row.Children.Add(_fromSaved);

        _savedRow = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed, Margin = new Thickness(8, 0, 0, 0) };
        _savedRow.Children.Add(IconButton("\uE898", "Choose a saved scan (.mnscan)", _ => PickScan(), "Browse…"));
        _pickedName = new TextBlock { Text = "No file chosen", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 0), MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis };
        _pickedName.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _savedRow.Children.Add(_pickedName);
        _loadButton = DialogUi.Primary("Load scan", isDefault: false);
        _loadButton.IsEnabled = false;
        _loadButton.Margin = new Thickness(0, 0, 6, 0);
        _loadButton.Click += (_, _) => LoadPicked();
        _savedRow.Children.Add(_loadButton);
        var cancel = DialogUi.Secondary("Cancel");
        cancel.Click += (_, _) => { _picked = null; ShowPicked(); _fromLive.IsChecked = true; };
        _savedRow.Children.Add(cancel);
        row.Children.Add(_savedRow);
        return row;
    }

    private void UseLive()
    {
        if (_savedRow != null) _savedRow.Visibility = Visibility.Collapsed;
        _picked = null; ShowPicked();
        // Once a saved scan is loaded it is the app's live scan, so the report keeps showing it.
        if (_loadedIntoApp) return;
        if (!ReferenceEquals(_hosts, _opened.Hosts)) { (_hosts, _scanTitle) = _opened; Queue(now: true); }
    }

    private void PickScan()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Choose a saved scan for the report", Filter = "Multi-Net scan (*.mnscan)|*.mnscan|All files|*.*",
            InitialDirectory = Directory.Exists(_source!.Folder) ? _source.Folder : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != true) return;
        _picked = dlg.FileName;
        ShowPicked();
    }

    private void ShowPicked()
    {
        if (_pickedName == null || _loadButton == null) return;
        _pickedName.Text = _picked == null ? "No file chosen" : Path.GetFileName(_picked);
        _pickedName.ToolTip = _picked;
        _loadButton.IsEnabled = _picked != null;
    }

    private void LoadPicked()
    {
        if (_picked is not { } path || _source == null) return;
        var name = Path.GetFileName(path);
        if (MessageBox.Show(this,
                $"Loading \"{name}\" opens it in the app, not only in the report.\n\n{_source.Replaces()}\n\nLoad it?",
                "Load a saved scan", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            (_hosts, _scanTitle) = _source.Load(path);
            _loadedIntoApp = true;
            _picked = null; ShowPicked();
            _pickedName!.Text = "Loaded: " + name;
            Queue(now: true);
            Say($"Loaded {name}: {_hosts.Count(h => h.IsAlive)} live devices. It's open in the app too.");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            MessageBox.Show(this, $"Couldn't load that scan:\n\n{ex.Message}", "Load a saved scan", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ── Small parts ──────────────────────────────────────────────────────────

    private void Say(string text) { _status.Text = text; _status.Tag = null; }

    /// <summary>A glyph per kind of piece (and per chart style).</summary>
    internal static string PieceGlyph(BlockKind kind, ChartKind chart) => kind switch
    {
        BlockKind.Heading => "\uE8D2",
        BlockKind.Text => "\uE8E4",
        BlockKind.Numbers => "\uE8EF",
        BlockKind.Chart => chart switch { ChartKind.Donut => "\uEB05", ChartKind.Bars => "\uE9D2", ChartKind.Meters => "\uE9E9", ChartKind.Gauge => "\uEC4A", _ => "\uE80A" },
        BlockKind.AddressMap => "\uF0E2",
        BlockKind.Connections => "\uE968",
        BlockKind.WorthALook => "\uE7BA",
        BlockKind.Devices => "\uE8FD",
        BlockKind.About => "\uE946",
        BlockKind.Engine => "\uE9F5",
        BlockKind.Review => "\uE8BD",
        BlockKind.PortSpread => "\uE9D9",
        BlockKind.TopDevices => "\uE8CB",
        _ => "\uE7C3",
    };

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

    private static TextBlock Section(string title) =>
        new() { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 6) };

    private Button IconButton(string glyph, string tip, Action<Button> click, string? label = null)
    {
        var g = new TextBlock { Text = glyph, VerticalAlignment = VerticalAlignment.Center };
        g.SetResourceReference(StyleProperty, "Icon");
        object content = label == null ? g : new StackPanel { Orientation = Orientation.Horizontal, Children = { g, new TextBlock { Text = label, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center } } };
        var b = new Button { Content = content, ToolTip = tip, Margin = new Thickness(4, 0, 0, 0), Padding = new Thickness(10, 6, 10, 6) };
        b.SetResourceReference(StyleProperty, "SubtleButton");
        b.Click += (_, _) => click(b);
        return b;
    }

    private static Button Small(string text, Action click)
    {
        var b = new Button { Content = text, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(10, 4, 10, 4) };
        b.Click += (_, _) => click();
        return b;
    }

    private StackPanel Field(string label, string value, Action<string> changed, bool multiline = false, bool focus = false, string placeholder = "")
    {
        var box = new TextBox
        {
            Text = value, Margin = new Thickness(0, 0, 0, 10), AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinHeight = multiline ? 110 : 0, MaxHeight = multiline ? 260 : double.PositiveInfinity,
            VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
        };
        if (placeholder.Length > 0) box.ToolTip = $"Empty: {placeholder}";
        box.TextChanged += (_, _) => changed(box.Text);
        if (focus) box.Loaded += (_, _) => { box.Focus(); box.CaretIndex = box.Text.Length; };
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
        var c = new ComboBox { Margin = new Thickness(0, 0, 0, 8), MinWidth = 120, HorizontalAlignment = HorizontalAlignment.Left };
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
