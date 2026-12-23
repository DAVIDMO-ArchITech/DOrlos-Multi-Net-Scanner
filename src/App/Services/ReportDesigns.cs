using System.Text.Json;
using MultiNetScanner.Core;

namespace MultiNetScanner.Services;

/// <summary>
/// The report designs: the built-in ones plus the user's, and which one PDF exports use. Saved with the settings
/// (registry or the settings file beside the app); one design can also be shared as a .mnreport file.
/// </summary>
public sealed class ReportDesigns
{
    public string Selected { get; set; } = "Standard report";
    public List<ReportDesign> Mine { get; set; } = new();
    /// <summary>2 from version 2.0, when the Standard report became the default; older settings are moved onto it once.</summary>
    public int Version { get; set; }

    public const string Extension = "mnreport";

    private static ReportDesigns? _current;
    public static ReportDesigns Current => _current ??= Load();

    /// <summary>Built-in designs first, then the user's.</summary>
    public IEnumerable<ReportDesign> All => ReportDesign.BuiltIns().Concat(Mine);

    public ReportDesign Active => All.FirstOrDefault(d => d.Name == Selected) ?? ReportDesign.Standard();

    private static ReportDesigns Load()
    {
        ReportDesigns? r = null;
        try { if (SettingsStore.Read(SettingsStore.ReportDesigns) is { } json) r = JsonSerializer.Deserialize<ReportDesigns>(json); }
        catch (JsonException) { }
        r ??= new ReportDesigns { Version = 2 };
        if (r.Version < 2)
        {
            // 2.0's short Standard report is the new starting point; the user's own designs stay in the list.
            r.Selected = ReportDesign.Standard().Name;
            r.Version = 2;
            r.Save();
        }
        ScanReport.Active = r.Active;
        return r;
    }

    public void Save()
    {
        ScanReport.Active = Active;
        SettingsStore.Write(SettingsStore.ReportDesigns, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>A name not used yet: "Name", "Name 2", "Name 3"…</summary>
    public string FreeName(string name)
    {
        var used = All.Select(d => d.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!used.Contains(name)) return name;
        for (int i = 2; ; i++) if (!used.Contains($"{name} {i}")) return $"{name} {i}";
    }

    public ReportDesign Add(ReportDesign d)
    {
        d.BuiltIn = false;
        d.Name = FreeName(d.Name);
        Mine.Add(d);
        Selected = d.Name;
        Save();
        return d;
    }
}
