using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Threading;
using MultiNetScanner.Services;

namespace MultiNetScanner.ViewModels;

/// <summary>A device-type filter chip with its live count.</summary>
public sealed partial class TypeChip : ObservableObject
{
    public DeviceType Type { get; init; }
    public string Name => Type == DeviceType.Unknown ? "Unidentified" : DeviceTypes.Name(Type);
    public string Glyph => DeviceTypes.Glyph(Type);
    [ObservableProperty] private int _count;
    [ObservableProperty] private bool _isChecked;
}

/// <summary>
/// One Custom Filters rule: a column, some text, and whether to show only the devices whose column holds it or to hide them.
/// Every rule must match for a device to be shown.
/// </summary>
public sealed partial class ColumnFilter : ObservableObject
{
    [ObservableProperty] private string _column = "Name";
    [ObservableProperty] private string _text = "";
    /// <summary>False: show only devices whose column contains the text. True: don't show them.</summary>
    [ObservableProperty] private bool _exclude;

    public bool Passes(HostResult h)
    {
        if (string.IsNullOrWhiteSpace(Text)) return true;
        var value = ScanViewModel.FilterColumns.FirstOrDefault(c => c.Header == Column).Value?.Invoke(h) ?? "";
        return Matches(value, Text) != Exclude;
    }

    /// <summary>
    /// Partial, forgiving match: every word typed must appear somewhere in the value, in any order, case ignored.
    /// Punctuation is ignored too, so "camparking" finds cam-parking and "000c9f" finds 00:00:0C:9F.
    /// </summary>
    public static bool Matches(string value, string typed)
    {
        var squashed = Squash(value);
        foreach (var word in typed.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (value.Contains(word, StringComparison.OrdinalIgnoreCase)) continue;
            var w = Squash(word);
            if (w.Length == 0 || !squashed.Contains(w, StringComparison.Ordinal)) return false;
        }
        return true;
    }

    private static string Squash(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (var ch in s) if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }
}

/// <summary>One scan plan (a tab): its own networks, profile and options (a <see cref="ScanPlan"/>), and its own results.</summary>
public sealed partial class ScanViewModel : ObservableObject
{
    public AppSettings Settings => AppSettings.Current;
    public ScanWorkspace Workspace { get; }
    public ScanPlan Plan { get; }

    /// <summary>Rows in the grid: live devices (plus silent addresses when "show all" is on).</summary>
    public ObservableCollection<HostResult> Hosts { get; } = new();
    public ICollectionView View { get; }
    public ObservableCollection<TypeChip> TypeChips { get; } = new();

    /// <summary>The columns Custom Filters can look in, named as in the device list.</summary>
    public static readonly (string Header, Func<HostResult, string?> Value)[] FilterColumns =
    [
        ("Device type", h => h.DeviceTypeName), ("App Intelligence Detection", h => string.Join(" ", h.Badges.Select(b => b.Text))), ("IP address", h => h.Ip),
        ("Maker", h => h.Vendor), ("Name", h => h.Name), ("MAC address", h => h.Mac), ("Switchport", h => h.LocationText), ("VLAN", h => h.VlanText),
        ("Model", h => h.Model), ("OS", h => h.OsGuess), ("Open ports", h => h.OpenPortsText), ("Services", h => h.ServicesText), ("Web", h => h.WebText),
        ("Shares", h => h.SharesText), ("Workgroup", h => h.Workgroup), ("User", h => h.LoggedOnUser), ("Subnet", h => h.Subnet),
        ("Found by", h => h.FoundByText), ("Comment", h => h.Comment),
    ];

    /// <summary>Custom Filters: every rule must match. Rules with no text are ignored until something is typed.</summary>
    public ObservableCollection<ColumnFilter> Filters { get; } = new();
    /// <summary>How many categories are ticked, for the Device Categories button ("" when none).</summary>
    [ObservableProperty] private string _categoriesCount = "";
    /// <summary>How many filters are in use, for the Custom Filters button ("" when none).</summary>
    [ObservableProperty] private string _filtersCount = "";

    public ColumnFilter AddFilter(string column = "Name")
    {
        var f = new ColumnFilter { Column = column };
        f.PropertyChanged += (_, _) => RefreshFilter();
        Filters.Add(f);
        return f;
    }

    public void RemoveFilter(ColumnFilter f) { if (Filters.Remove(f)) RefreshFilter(); }

    public void ClearColumnFilters() { Filters.Clear(); RefreshFilter(); }
    public List<LocalNetwork> Networks { get; private set; } = LocalNetworks.Get();

    private readonly Dictionary<uint, HostResult> _byIp = new();
    private readonly List<HostResult> _dead = new();
    private readonly ConcurrentQueue<HostResult> _incoming = new();
    private readonly DispatcherTimer _drain;
    private Scanner? _scanner;
    private CancellationTokenSource? _cts;
    private KnownDevices _known => Workspace.Known;
    private bool _knownWasEmpty;
    private bool _suppressChipFilter;

    [ObservableProperty] private string _targets;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsIdle), nameof(CanRescan), nameof(ShowScanWaiting), nameof(ShowEmpty))] private bool _isScanning;
    [ObservableProperty] private bool _isPaused;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _progressText = "";
    [ObservableProperty] private string _status = "Ready. Pick your networks (or type any ranges) and press Scan.";
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private string _show = "Live";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasSelection), nameof(CanRescan))] private HostResult? _selected;
    [ObservableProperty] private string _profile;
    [ObservableProperty] private int _agents;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowScanWaiting), nameof(ShowEmpty))] private int _aliveCount;
    [ObservableProperty] private int _newCount;
    [ObservableProperty] private long _scannedCount;
    [ObservableProperty] private long _totalCount;
    [ObservableProperty] private int _visibleCount;
    [ObservableProperty] private string _glanceText = "";
    [ObservableProperty] private string _targetsInfo = "";
    [ObservableProperty] private bool _showDead;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsFirst), nameof(ShowStartAll), nameof(ScanLabel), nameof(CanClose))] private int _number;
    [ObservableProperty] private string _name;
    [ObservableProperty] private bool _isSelected;

    public bool IsFirst => Number == 1;
    public bool CanClose => !IsFirst;
    /// <summary>The "Start every scan plan tab with this one" box shows on the first plan once there's more than one plan.</summary>
    public bool ShowStartAll => IsFirst && Workspace.HasManyTabs;
    public string ScanLabel => ShowStartAll && Workspace.StartAll ? "Scan all plans" : "Scan";

    /// <summary>Tabs were added, removed or "Start all" changed.</summary>
    public void TabsChanged()
    {
        OnPropertyChanged(nameof(ShowStartAll));
        OnPropertyChanged(nameof(ScanLabel));
    }

    public bool IsIdle => !IsScanning;

    /// <summary>A scan is running but has found nothing yet: the dancing robot shows.</summary>
    public bool ShowScanWaiting => IsScanning && AliveCount == 0;

    /// <summary>No scan running and nothing found: the "No devices yet" hint shows.</summary>
    public bool ShowEmpty => !IsScanning && AliveCount == 0;
    public bool HasSelection => Selected != null;
    public bool CanRescan => !IsScanning && Selected != null;
    public bool HasResults => _byIp.Count > 0 || _dead.Count > 0;
    public static string[] Profiles { get; } = ["Fast", "Standard", "Deep", "Custom"];

    public event Action? ScanFinished;

    public ScanViewModel(ScanWorkspace workspace, ScanPlan plan, bool fillTargets)
    {
        Workspace = workspace;
        Plan = plan;
        _name = plan.Name;
        _targets = plan.Targets;
        _profile = plan.Profile;
        _agents = plan.Options.Agents;
        _repeatScan = plan.RepeatScan;
        _repeatMinutes = Math.Clamp(plan.RepeatMinutes, ScanPlan.MinRepeatMinutes, ScanPlan.MaxRepeatMinutes);
        _showDead = Settings.ShowDead;
        if (fillTargets && string.IsNullOrWhiteSpace(_targets))
            _targets = string.Join(Environment.NewLine, Networks.Where(n => !n.IsVirtual && n.Gateway != 0).Select(LocalNetworks.SuggestedTarget).Distinct());

        View = CollectionViewSource.GetDefaultView(Hosts);
        View.Filter = Filter;
        View.SortDescriptions.Add(new SortDescription(nameof(HostResult.SortKey), ListSortDirection.Ascending));
        if (View is ICollectionViewLiveShaping live) { live.IsLiveFiltering = false; live.IsLiveSorting = false; }

        _drain = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(150) };
        _drain.Tick += (_, _) => Drain();
        _repeatTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _repeatTimer.Tick += (_, _) => RepeatTick();
        _ = UpdateTargetsInfoAsync();
    }

    // ── Timed scan ────────────────────────────────────────────────────────────

    /// <summary>"Scan again every N minutes": a full scan each time, so new devices get their NEW badge and the doorbell rings.</summary>
    [ObservableProperty] private bool _repeatScan;
    [ObservableProperty] private int _repeatMinutes;
    /// <summary>When the next timed scan starts ("Next scan in 14 min"), or what starts the count.</summary>
    [ObservableProperty] private string _repeatText = "";
    private readonly DispatcherTimer _repeatTimer;
    private DateTime _nextScanAt;

    partial void OnRepeatScanChanged(bool value)
    {
        Plan.RepeatScan = value;
        Settings.Save();
        if (!value) CancelRepeat();
        else if (IsIdle && HasResults) ScheduleRepeat();
        else RepeatText = IsScanning ? "Counts from the end of this scan" : "Counts from the end of the next scan";
    }

    partial void OnRepeatMinutesChanged(int value)
    {
        var m = Math.Clamp(value, ScanPlan.MinRepeatMinutes, ScanPlan.MaxRepeatMinutes);
        if (m != value) { RepeatMinutes = m; return; }
        Plan.RepeatMinutes = m;
        Settings.Save();
        if (_repeatTimer.IsEnabled) ScheduleRepeat();
    }

    private void ScheduleRepeat()
    {
        _nextScanAt = DateTime.Now.AddMinutes(RepeatMinutes);
        _repeatTimer.Start();
        RepeatTick();
    }

    /// <summary>Stops the countdown (the box unticked, the tab closed, or a scan started by hand).</summary>
    public void CancelRepeat()
    {
        _repeatTimer.Stop();
        RepeatText = "";
    }

    private void RepeatTick()
    {
        var left = _nextScanAt - DateTime.Now;
        if (left > TimeSpan.Zero)
        {
            RepeatText = left.TotalSeconds < 60 ? $"Next scan in {Math.Ceiling(left.TotalSeconds):0} s" : $"Next scan in {Math.Ceiling(left.TotalMinutes):0} min";
            return;
        }
        if (IsScanning) { _nextScanAt = DateTime.Now.AddSeconds(30); return; } // a rescan is still running: try again shortly
        CancelRepeat();
        _ = StartAsync();
    }

    // ── Settings round-trip ───────────────────────────────────────────────────

    partial void OnTargetsChanged(string value)
    {
        Plan.Targets = value;
        Settings.Save();
        _ = UpdateTargetsInfoAsync();
    }

    partial void OnProfileChanged(string value)
    {
        Plan.Profile = value;
        if (value is "Fast" or "Standard" or "Deep")
        {
            var keepCores = Plan.Options.CpuCores;
            Plan.Options = ScanOptions.Profile(value);
            Plan.Options.CpuCores = keepCores;
            Agents = Plan.Options.Agents;
        }
    }

    partial void OnAgentsChanged(int value) => Plan.Options.Agents = Math.Clamp(value, 1, 4096);
    partial void OnNameChanged(string value)
    {
        Plan.Name = value;
        if (!_autoNaming) Plan.AutoName = false; // typed by the user: keep it
        Settings.Save();
    }

    private bool _autoNaming;

    /// <summary>The tab's adapter: the one picked for it, or (automatic) the one carrying the default route.</summary>
    public LocalNetwork? Adapter => Plan.Adapter.Length > 0
        ? Networks.FirstOrDefault(n => n.AdapterName.Equals(Plan.Adapter, StringComparison.OrdinalIgnoreCase))
        : LocalNetworks.DefaultRoute(Networks);

    /// <summary>Wired, Wi-Fi or virtual icon for the tab.</summary>
    public string AdapterGlyph => Adapter is { } a ? LocalNetworks.Glyph(LocalNetworks.Kind(a)) : Plan.Adapter.Length > 0 ? "\uE7BA" : "\uE968";

    public string AdapterTip => Adapter is { } a
        ? $"{(Plan.Adapter.Length > 0 ? "Scans from" : "Scans from the default route:")} {a.AdapterName} ({a.Description})\nThis PC: {IpUtil.ToText(a.Address)} · {a.Cidr}"
        : Plan.Adapter.Length > 0 ? $"{Plan.Adapter} isn't connected right now." : "Windows picks the adapter by route.";

    /// <summary>Names the tab after its adapter, unless the user has renamed it.</summary>
    public void NameFromAdapter(IReadOnlyList<string> taken)
    {
        if (!Plan.AutoName || Adapter is not { } a) { OnPropertyChanged(nameof(AdapterGlyph)); OnPropertyChanged(nameof(AdapterTip)); return; }
        var name = LocalNetworks.ShortName(a, Networks.GroupBy(n => n.AdapterName).Select(g => g.First()).ToList());
        var unique = name;
        for (int i = 2; taken.Contains(unique, StringComparer.OrdinalIgnoreCase); i++) unique = $"{name} ({i})";
        _autoNaming = true;
        try { Name = unique; } finally { _autoNaming = false; }
        OnPropertyChanged(nameof(AdapterGlyph));
        OnPropertyChanged(nameof(AdapterTip));
    }
    partial void OnSearchChanged(string value) => RefreshFilter();
    partial void OnShowChanged(string value) => RefreshFilter();

    partial void OnShowDeadChanged(bool value)
    {
        Settings.ShowDead = value;
        if (value) foreach (var d in _dead) Hosts.Add(d);
        else foreach (var d in Hosts.Where(h => !h.IsAlive).ToList()) Hosts.Remove(d);
        RefreshFilter();
    }

    private CancellationTokenSource? _infoCts;
    private async Task UpdateTargetsInfoAsync()
    {
        _infoCts?.Cancel();
        var cts = _infoCts = new CancellationTokenSource();
        try
        {
            await Task.Delay(250, cts.Token);
            // Host names are not looked up while typing, only address ranges are counted.
            var tokens = TargetParser.Tokens(Targets).ToList();
            long count = 0; int names = 0; var errors = new List<string>();
            foreach (var t in tokens)
            {
                try { var s = TargetParser.ParseOne(t); if (s != null) count += s.Count; else names++; }
                catch (FormatException ex) { errors.Add($"“{t}”: {ex.Message}"); }
            }
            int ranges = tokens.Count - names - errors.Count;
            TargetsInfo = errors.Count > 0 ? errors[0]
                : tokens.Count == 0 ? "Type networks or ranges, one per line, or pick from My networks."
                : $"{count:N0} addresses in {ranges} range{(ranges == 1 ? "" : "s")}" + (names > 0 ? $" + {names} host name{(names == 1 ? "" : "s")}" : "");
        }
        catch (OperationCanceledException) { }
    }

    public void RefreshNetworks()
    {
        Networks = LocalNetworks.Get();
        OnPropertyChanged(nameof(AdapterGlyph));
        OnPropertyChanged(nameof(AdapterTip));
    }

    public void AddTarget(string text)
    {
        var lines = Targets.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        if (!lines.Contains(text)) lines.Add(text);
        Targets = string.Join(Environment.NewLine, lines);
    }

    // ── Scanning ──────────────────────────────────────────────────────────────

    /// <summary>The Scan button: this plan, or every plan when it's the first plan and "Start every scan plan tab with this one" is ticked.</summary>
    [RelayCommand]
    public Task StartAsync() => IsFirst && Workspace.StartAll && Workspace.Tabs.Count > 1 ? Workspace.StartAllAsync() : StartThisAsync();

    /// <summary>Scans this tab only.</summary>
    public async Task StartThisAsync()
    {
        if (IsScanning) return;
        var targets = await TargetParser.ParseAsync(Targets, Plan.Options.SkipNetworkAndBroadcast);
        if (targets.Count == 0)
        {
            Status = targets.Errors.Count > 0 ? "Can't scan: " + string.Join("; ", targets.Errors) : "Add something to scan first.";
            return;
        }
        Clear();
        await RunAsync(targets, Plan.Options.Clone(), isRescan: false);
    }

    /// <summary>Scans the selected rows again, keeping everything else.</summary>
    public async Task RescanAsync(IReadOnlyList<HostResult> hosts)
    {
        if (IsScanning || hosts.Count == 0) return;
        var ranges = hosts.Select(h => new IpRange(h.IpValue, h.IpValue)).ToList();
        var targets = new ParsedTargets([new TargetSpec("rescan", hosts.Count == 1 ? hosts[0].Subnet : "rescan", ranges)], []);
        var o = Plan.Options.Clone();
        o.TreatAllAsAlive = false;
        await RunAsync(targets, o, isRescan: true, keepSubnets: hosts.ToDictionary(h => h.IpValue, h => h.Subnet));
    }

    private Dictionary<uint, string>? _keepSubnets;

    /// <summary>The scanner's last after-scan message (switch ports), kept for the final status line.</summary>
    private string? _scanNote;

    private async Task RunAsync(ParsedTargets targets, ScanOptions o, bool isRescan, Dictionary<uint, string>? keepSubnets = null)
    {
        o.SnmpV3 = AppSettings.Current.SnmpV3.Credentials();
        if (!isRescan) { _repeatTimer.Stop(); if (RepeatScan) RepeatText = "Counts from the end of this scan"; }
        _keepSubnets = keepSubnets;
        Settings.Save();
        CpuLimit.Apply(o.CpuCores);
        _knownWasEmpty = _known.IsEmpty;
        _scanner = new Scanner();
        _scanner.HostCompleted += h => { h.Plan = Name; h.Adapter = Plan.Adapter; _incoming.Enqueue(h); };
        _scanner.HostsUpdated += _ => System.Windows.Application.Current.Dispatcher.BeginInvoke(RefreshFilter);
        _scanNote = null;
        _scanner.Status += s => System.Windows.Application.Current.Dispatcher.BeginInvoke(() => { ProgressText = s; _scanNote = s; });
        _scanner.Progress += p => System.Windows.Application.Current.Dispatcher.BeginInvoke(() => OnProgress(p));
        _cts = new CancellationTokenSource();
        IsScanning = true; IsPaused = false;
        TotalCount = targets.Count; ScannedCount = 0; Progress = 0;
        Status = isRescan ? $"Rescanning {targets.Count} device(s)…" : $"Scanning {targets.Count:N0} addresses with {o.Agents} agents…";
        _drain.Start();
        ScanSummary? sum = null;
        // Scan plans running at the same time share one set of ping, ARP and socket limits.
        var limits = SharedScanLimits.Acquire(o, targets.Count);
        var source = ScanSource.Resolve(Plan.Adapter, LocalNetworks.Get()) ?? ScanSource.Automatic;
        try { sum = await Task.Run(() => _scanner.RunAsync(targets, o, _cts.Token, source, limits)); }
        catch (Exception ex) { Status = "Scan stopped: " + ex.Message; }
        finally
        {
            SharedScanLimits.Release();
            _drain.Stop();
            Drain();
            IsScanning = false; IsPaused = false;
            _keepSubnets = null;
        }
        if (sum == null) return;

        if (Settings.TrackNewDevices) SettingsStore.Save(_known);
        if (!isRescan)
            MissingDevices = Settings.TrackNewDevices && !_knownWasEmpty
                ? _known.Missing(targets.Merged, _byIp.Values.Where(h => h.IsAlive && h.KnownId != null).Select(h => h.KnownId!).ToHashSet()) : [];
        var missing = isRescan ? 0 : MissingDevices.Count;
        var speed = sum.Elapsed.TotalSeconds > 0 ? sum.Scanned / sum.Elapsed.TotalSeconds : 0;
        Status = (sum.Cancelled ? "Stopped. " : "Done. ") +
                 $"{AliveCount} live device{(AliveCount == 1 ? "" : "s")} on {sum.Scanned:N0} addresses in {Fmt(sum.Elapsed)} ({speed:N0}/s)" +
                 (NewCount > 0 ? $" · {NewCount} new" : "") + (_scanNote is { } note && !note.EndsWith('…') ? " · " + note : "") + (missing > 0 ? $" · {missing} known device{(missing == 1 ? "" : "s")} didn't answer (Tools ▸ Device history)" : "");
        ProgressText = "";
        if (!isRescan && Settings.TrackNewDevices && Settings.DoorbellNewDevices) Doorbell.Ring(NewCount);
        if (!isRescan && RepeatScan) { if (sum.Cancelled) RepeatText = "Stopped: press Scan to start recurring scans again"; else ScheduleRepeat(); }
        ScanFinished?.Invoke();
    }

    private void OnProgress(ScanProgress p)
    {
        if (!IsScanning) return;
        ScannedCount = p.Done; TotalCount = p.Total; Progress = p.Fraction;
        var eta = p.Remaining is { } r && p.Done < p.Total ? $" · about {Fmt(r)} left" : "";
        ProgressText = $"{p.Done:N0} / {p.Total:N0} · {p.HostsPerSecond:N0}/s · {p.ActiveAgents} agents busy{eta}";
    }

    private static string Fmt(TimeSpan t) => t.TotalSeconds < 60 ? $"{t.TotalSeconds:0.0} s" : t.TotalMinutes < 60 ? $"{(int)t.TotalMinutes} min {t.Seconds} s" : $"{(int)t.TotalHours} h {t.Minutes} min";

    /// <summary>Stop: this plan, or every plan when this is the first plan and "Start every scan plan tab with this one" is ticked.</summary>
    [RelayCommand]
    public void Stop()
    {
        if (IsFirst && Workspace.StartAll) Workspace.StopAll();
        else StopThis();
    }

    public void StopThis() => _cts?.Cancel();

    [RelayCommand]
    public void PauseResume()
    {
        if (_scanner == null || !IsScanning) return;
        if (_scanner.IsPaused) { _scanner.Resume(); IsPaused = false; Status = "Scanning…"; }
        else { _scanner.Pause(); IsPaused = true; Status = "Paused. Agents finish the address they're on, then wait."; }
    }

    public void Clear()
    {
        Hosts.Clear(); _byIp.Clear(); _dead.Clear();
        AliveCount = 0; NewCount = 0; ScannedCount = 0; VisibleCount = 0; GlanceText = "";
        _suppressChipFilter = true;
        TypeChips.Clear();
        _suppressChipFilter = false;
        Selected = null;
        OnPropertyChanged(nameof(HasResults));
    }

    /// <summary>Moves finished hosts from the scan threads into the grid, in batches.</summary>
    private void Drain()
    {
        bool any = false;
        while (_incoming.TryDequeue(out var h))
        {
            any = true;
            if (_keepSubnets != null && _keepSubnets.TryGetValue(h.IpValue, out var sub)) h.Subnet = sub;
            if (Settings.Comments.TryGetValue(AppSettings.CommentKey(h), out var c)) h.Comment = c;
            h.PropertyChanged += OnHostChanged;
            if (h.IsAlive && Settings.TrackNewDevices)
                h.IsNew = _known.Observe(h) && !_knownWasEmpty;

            if (_byIp.TryGetValue(h.IpValue, out var old))
            {
                // Rescan: replace the row in place.
                int i = Hosts.IndexOf(old);
                if (h.IsAlive || ShowDead) { if (i >= 0) Hosts[i] = h; else Hosts.Add(h); }
                else if (i >= 0) Hosts.RemoveAt(i);
                if (Selected == old) Selected = h;
                old.PropertyChanged -= OnHostChanged;
                _byIp.Remove(h.IpValue);
            }
            int di = _dead.FindIndex(d => d.IpValue == h.IpValue);
            if (di >= 0)
            {
                // The address was dead before: its old row goes, whether it answers now or is still dead.
                var gone = _dead[di];
                gone.PropertyChanged -= OnHostChanged;
                if (ShowDead) Hosts.Remove(gone);
                if (Selected == gone) Selected = h;
                _dead.RemoveAt(di);
            }

            if (h.IsAlive)
            {
                _byIp[h.IpValue] = h;
                if (!Hosts.Contains(h)) Hosts.Add(h);
            }
            else
            {
                _dead.Add(h);
                if (ShowDead && !Hosts.Contains(h)) Hosts.Add(h);
            }
        }
        if (!any) return;
        AliveCount = _byIp.Count;
        NewCount = _byIp.Values.Count(x => x.IsNew);
        UpdateChips();
        VisibleCount = View.Cast<object>().Count();
        UpdateGlance();
        OnPropertyChanged(nameof(HasResults));
    }

    private void OnHostChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is HostResult h && e.PropertyName == nameof(HostResult.Comment))
        {
            var key = AppSettings.CommentKey(h);
            if (string.IsNullOrWhiteSpace(h.Comment)) Settings.Comments.Remove(key);
            else Settings.Comments[key] = h.Comment;
            Settings.Save();
        }
    }

    private void UpdateChips()
    {
        var counts = _byIp.Values.GroupBy(h => h.DeviceType).ToDictionary(g => g.Key, g => g.Count());
        foreach (var (type, n) in counts)
        {
            var chip = TypeChips.FirstOrDefault(c => c.Type == type);
            if (chip == null)
            {
                chip = new TypeChip { Type = type };
                chip.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(TypeChip.IsChecked) && !_suppressChipFilter) RefreshFilter(); };
                // keep chips ordered by count
                int at = 0;
                while (at < TypeChips.Count && TypeChips[at].Count >= n) at++;
                TypeChips.Insert(at, chip);
            }
            chip.Count = n;
        }
        foreach (var chip in TypeChips.Where(c => !counts.ContainsKey(c.Type)).ToList()) TypeChips.Remove(chip);
    }

    // ── Filtering ─────────────────────────────────────────────────────────────

    public void RefreshFilter()
    {
        View.Refresh();
        VisibleCount = View.Cast<object>().Count();
        int cats = TypeChips.Count(c => c.IsChecked), rules = Filters.Count(x => !string.IsNullOrWhiteSpace(x.Text));
        CategoriesCount = cats > 0 ? cats.ToString() : "";
        FiltersCount = rules > 0 ? rules.ToString() : "";
        UpdateGlance();
    }

    /// <summary>The one-line summary above the results: what was found and what needs a look.</summary>
    private void UpdateGlance()
    {
        var live = _byIp.Values;
        if (live.Count == 0) { GlanceText = ""; return; }
        int known = live.Count(h => h.DeviceType != DeviceType.Unknown), models = live.Count(h => h.Model.Length > 0),
            snmp = live.Count(h => h.SnmpAccess != null), ports = live.Count(h => h.Location != null),
            warn = live.Count(h => h.Badges.Any(b => b.Warn));
        var parts = new List<string> { $"{live.Count} live", $"{known} identified", $"{models} with a model" };
        if (NewCount > 0) parts.Add($"{NewCount} new");
        if (snmp > 0) parts.Add($"{snmp} answer SNMP");
        if (ports > 0) parts.Add($"{ports} on a known switch port");
        if (warn > 0) parts.Add($"⚠ {warn} need a look");
        GlanceText = string.Join("  ·  ", parts);
    }

    private bool Filter(object o)
    {
        if (o is not HostResult h) return false;
        switch (Show)
        {
            case "Live" when !h.IsAlive: return false;
            case "New" when !h.IsNew: return false;
            case "Ports" when h.OpenPorts.Count == 0: return false;
            case "Web" when h.Web.Count == 0: return false;
            case "Shares" when h.Shares.Count == 0: return false;
        }
        var chips = TypeChips.Where(c => c.IsChecked).Select(c => c.Type).ToHashSet();
        if (chips.Count > 0 && !chips.Contains(h.DeviceType)) return false;
        foreach (var f in Filters) if (!f.Passes(h)) return false;
        if (string.IsNullOrWhiteSpace(Search)) return true;
        var hay = string.Join(" ", h.Ip, h.Name, h.Mac, h.Mac?.Replace(":", "-"), h.Vendor, h.DeviceTypeName, h.OpenPortsText, h.ServicesText, h.Comment,
                              h.DnsName, h.NetBiosName, h.MdnsName, h.Model, h.WebText, h.OsGuess, h.Workgroup, h.LoggedOnUser, h.SharesText, h.Subnet, h.BannersText);
        return Search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(t => hay.Contains(t, StringComparison.OrdinalIgnoreCase));
    }

    // ── Files ─────────────────────────────────────────────────────────────────

    public List<HostResult> RowsForExport(bool visibleOnly) =>
        (visibleOnly ? View.Cast<HostResult>() : _byIp.Values.Concat(ShowDead ? _dead : []).OrderBy(h => h.IpValue)).ToList();

    public void SaveScan(string path) =>
        new ScanFile { Targets = Targets, Plans = [Plan], Hosts = _byIp.Values.Concat(_dead).OrderBy(h => h.IpValue).ToList() }.Save(path);

    /// <param name="restoreTargets">Put the file's networks in this tab's box (false for the demo, so your own list stays).</param>
    public void OpenScan(string path, bool restoreTargets = true)
    {
        var file = ScanFile.Load(path);
        if (restoreTargets && !string.IsNullOrWhiteSpace(file.Targets)) Targets = file.Targets.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
        Clear();
        foreach (var h in file.Hosts) _incoming.Enqueue(h);
        var keepNew = Settings.TrackNewDevices;
        Settings.TrackNewDevices = false; // opening an old scan shouldn't change device history
        try { Drain(); } finally { Settings.TrackNewDevices = keepNew; }
        Status = $"Opened a scan saved {file.Saved:g}: {AliveCount} live devices.";
    }

    /// <summary>
    /// Merges a report from Angry IP Scanner, Advanced IP Scanner or any CSV with an IP column into the results:
    /// devices already found gain whatever the report adds, the rest are added, and every device is re-identified.
    /// </summary>
    public void ImportReport(string path)
    {
        var report = ReportImport.Load(path);
        int merged = 0, added = 0, conflicts = 0;
        foreach (var h in report.Hosts)
        {
            HostResult target;
            var old = _byIp.GetValueOrDefault(h.IpValue) ?? _dead.Find(d => d.IpValue == h.IpValue);
            if (old != null)
            {
                old.PropertyChanged -= OnHostChanged;
                ReportImport.MergeInto(old, h);
                target = old; merged++;
                if (old.Conflict != null) conflicts++;
            }
            else
            {
                h.Subnet = System.IO.Path.GetFileName(path);
                target = h; added++;
            }
            Scanner.Identify(target);
            _incoming.Enqueue(target);
        }
        var keepNew = Settings.TrackNewDevices;
        Settings.TrackNewDevices = false; // an old report shouldn't change device history
        try { Drain(); } finally { Settings.TrackNewDevices = keepNew; }
        RefreshFilter();
        Status = $"Imported {report.Hosts.Count} device(s) from the {report.Source}: {merged} merged with these results, {added} added" +
                 (conflicts > 0 ? $" · {conflicts} with a different MAC (see the details panel)" : "") + ".";
    }

    /// <summary>Other live devices answering with the same MAC address (routers with several interfaces, proxies, or a conflict).</summary>
    public List<HostResult> SameMac(HostResult h) =>
        h.MacValue is null ? [] : _byIp.Values.Where(x => x != h && x.MacValue == h.MacValue).OrderBy(x => x.IpValue).ToList();

    public KnownDevices Known => _known;
    public List<KnownDevices.Device> MissingDevices { get; private set; } = [];
    public void ReloadKnown() => Workspace.ReloadKnown();
}
