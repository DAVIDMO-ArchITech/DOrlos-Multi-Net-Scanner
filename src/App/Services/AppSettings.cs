using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MultiNetScanner.Services;

public sealed class Favorite
{
    public string Name { get; set; } = "";
    public string Targets { get; set; } = "";
}

/// <summary>Everything the app remembers between runs (%APPDATA%\DOrlosMultiNetScanner\settings.json).</summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = "System";
    /// <summary>Every scan plan (tab), in order, with its networks, profile and options. Saved with the rest in the Settings PlanBook.</summary>
    public List<ScanPlan> Plans { get; set; } = new();
    /// <summary>The first scan plan's "Start every scan plan tab with this one" box.</summary>
    public bool StartAllTabs { get; set; }
    /// <summary>Before scan plans (1.0): one target list, profile and option set. Moved into the first plan on load.</summary>
    public string Targets { get; set; } = "";
    public string Profile { get; set; } = "Standard";
    public ScanOptions Options { get; set; } = new();
    public List<Favorite> Favorites { get; set; } = new();
    public List<Opener> Openers { get; set; } = Opener.Defaults();
    /// <summary>User comments, keyed by MAC address (or IP when the MAC is unknown).</summary>
    public Dictionary<string, string> Comments { get; set; } = new();
    public List<string> HiddenColumns { get; set; } = new() { "TTL", "Workgroup", "Subnet", "Found by", "Model", "OS", "Filtered" };
    public bool ShowDead { get; set; }
    public bool TrackNewDevices { get; set; } = true;
    public bool ShowDetails { get; set; } = true;
    public double WindowWidth { get; set; } = 1440;
    public double WindowHeight { get; set; } = 880;
    public bool Maximized { get; set; }
    public string LastFolder { get; set; } = "";

    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DOrlosMultiNetScanner");
    private static string FilePath => Path.Combine(Folder, "settings.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private static AppSettings? _current;
    public static AppSettings Current => _current ??= Load();

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json);
                if (s != null)
                {
                    if (s.Openers.Count == 0) s.Openers = Opener.Defaults();
                    s.MigratePlans();
                    return s;
                }
            }
        }
        catch { /* a damaged settings file just means defaults */ }
        var fresh = new AppSettings();
        fresh.MigratePlans();
        return fresh;
    }

    /// <summary>Makes sure there is at least one tab; settings from 1.0 become "Scan plan 1".</summary>
    private void MigratePlans()
    {
        if (Plans.Count > 0) return;
        Plans.Add(new ScanPlan { Name = "Scan plan 1", Targets = Targets, Profile = Profile, Options = Options });
        Targets = "";
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch { }
    }

    public static string CommentKey(HostResult h) => h.Mac ?? h.Ip;
}
