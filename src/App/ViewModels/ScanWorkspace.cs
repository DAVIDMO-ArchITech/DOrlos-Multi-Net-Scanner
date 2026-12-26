using System.Collections.ObjectModel;
using MultiNetScanner.Services;

namespace MultiNetScanner.ViewModels;

/// <summary>
/// The scan plans: one tab per plan, saved in the Settings PlanBook. Each plan is a whole scan with its own networks, profile, options and
/// results. The first plan's "Start every scan plan tab with this one" box makes its Scan button (and Stop) work every plan at once.
/// </summary>
public sealed partial class ScanWorkspace : ObservableObject
{
    public AppSettings Settings => AppSettings.Current;
    public ObservableCollection<ScanViewModel> Tabs { get; } = new();

    [ObservableProperty] private ScanViewModel _current;
    [ObservableProperty] private bool _startAll;

    /// <summary>Device history, shared by every tab so their NEW and missing flags agree and the file is written by one owner.</summary>
    public KnownDevices Known { get; private set; } = SettingsStore.LoadKnown();
    public void ReloadKnown() => Known = SettingsStore.LoadKnown();

    public bool HasManyTabs => Tabs.Count > 1;

    public ScanWorkspace()
    {
        _startAll = Settings.StartAllTabs;
        foreach (var p in Settings.Plans) Tabs.Add(new ScanViewModel(this, p, fillTargets: Tabs.Count == 0));
        _current = Tabs[0];
        _current.IsSelected = true;
        // Old plans named "Scan plan N" by the app follow their adapter too; names the user typed stay.
        foreach (var t in Tabs)
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(t.Name, @"^(Scan plan \d+)?$")) t.Plan.AutoName = true;
            if (t.Plan.AutoName) t.NameFromAdapter(Tabs.Where(x => x != t).Select(x => x.Name).ToList());
        }
        Tabs.CollectionChanged += (_, _) => Renumber();
        Renumber();
    }

    partial void OnStartAllChanged(bool value)
    {
        Settings.StartAllTabs = value;
        Settings.Save();
        foreach (var t in Tabs) t.TabsChanged();
    }

    partial void OnCurrentChanged(ScanViewModel? oldValue, ScanViewModel newValue)
    {
        if (oldValue != null) oldValue.IsSelected = false;
        newValue.IsSelected = true;
    }

    private void Renumber()
    {
        for (int i = 0; i < Tabs.Count; i++) Tabs[i].Number = i + 1;
        Settings.Plans = Tabs.Select(t => t.Plan).ToList();
        Settings.Save();
        OnPropertyChanged(nameof(HasManyTabs));
        foreach (var t in Tabs) t.TabsChanged();
    }

    /// <summary>
    /// Adds a tab for one adapter (picked in the Interface Selector), with the first tab's profile and options and no
    /// networks yet: add them by hand or with My networks. Without an adapter it scans by route, like the first tab.
    /// </summary>
    public ScanViewModel AddTab(string adapter = "")
    {
        var plan = Tabs[0].Plan.Clone();
        plan.Id = Guid.NewGuid().ToString("N")[..8];
        plan.Adapter = adapter;
        plan.Targets = "";
        plan.AutoName = adapter.Length > 0;
        int n = Tabs.Count + 1;
        while (Tabs.Any(t => t.Name.Equals($"Scan plan {n}", StringComparison.OrdinalIgnoreCase))) n++;
        plan.Name = $"Scan plan {n}";
        var tab = new ScanViewModel(this, plan, fillTargets: false);
        tab.NameFromAdapter(Tabs.Select(t => t.Name).ToList());
        Tabs.Add(tab);
        Current = tab;
        return tab;
    }

    /// <summary>Closes a tab (never the first one, and never while it's scanning).</summary>
    public bool CloseTab(ScanViewModel tab)
    {
        if (tab.IsFirst || tab.IsScanning || !Tabs.Contains(tab)) return false;
        int i = Tabs.IndexOf(tab);
        if (Current == tab) Current = Tabs[Math.Max(0, i - 1)];
        tab.CancelRepeat();
        Tabs.Remove(tab);
        return true;
    }

    /// <summary>Starts every tab that isn't already scanning. Each tab's results go to its own list.</summary>
    public Task StartAllAsync() => Task.WhenAll(Tabs.Where(t => !t.IsScanning).ToList().Select(t => t.StartThisAsync()));

    public void StopAll() { foreach (var t in Tabs) t.StopThis(); }

    public bool AnyScanning => Tabs.Any(t => t.IsScanning);

    /// <summary>Replaced every tab (a Settings PlanBook was opened): the window drops the old tabs' pages.</summary>
    public event Action? TabsReplaced;

    /// <summary>Saves the master settings, every scan plan included, to a Settings PlanBook file.</summary>
    public void SaveBook(string path)
    {
        Settings.Plans = Tabs.Select(t => t.Plan).ToList();
        SettingsPlanBook.From(Settings).Save(path);
    }

    /// <summary>Opens a Settings PlanBook: its settings replace the current ones, and its plans replace the tabs (and their results).</summary>
    public void OpenBook(string path)
    {
        if (AnyScanning) throw new InvalidOperationException("Stop the running scans first.");
        var book = SettingsPlanBook.Load(path);
        book.ApplyTo(Settings);
        var tabs = book.Plans.Select(p => new ScanViewModel(this, p, fillTargets: false)).ToList();
        Tabs.Clear();
        foreach (var t in tabs) Tabs.Add(t);
        Current = Tabs[0];
        StartAll = book.StartAll;
        TabsReplaced?.Invoke();
    }
}
