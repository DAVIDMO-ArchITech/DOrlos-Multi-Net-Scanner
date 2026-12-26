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
    /// <summary>The SNMPv3 user (passwords encrypted for this Windows user). Used by every scan plan.</summary>
    public SnmpV3Settings SnmpV3 { get; set; } = new();
    public List<Opener> Openers { get; set; } = Opener.Defaults();
    /// <summary>User comments, keyed by MAC address (or IP when the MAC is unknown).</summary>
    public Dictionary<string, string> Comments { get; set; } = new();
    public List<string> HiddenColumns { get; set; } = new() { "TTL", "Workgroup", "Subnet", "Found by", "Model", "OS", "Filtered" };
    /// <summary>The columns picked for Excel, CSV and other column exports; null until the user picks (the defaults are used).</summary>
    public List<string>? ExportColumns { get; set; }
    /// <summary>The format picked last time in Export, so it's ready next time.</summary>
    public string? LastExportFormat { get; set; }
    /// <summary>The formats ticked in Export Options last time (from 2.0.31, when the window became three columns).</summary>
    public string? LastExportChoice { get; set; }
    /// <summary>How an Excel export spreads the devices: "One" sheet, a sheet per "Subnet" or per scan "Plan".</summary>
    public string ExcelSheets { get; set; } = "One";
    public bool ShowDead { get; set; }
    public bool TrackNewDevices { get; set; }
    /// <summary>Flash the taskbar and chime once when a scan finds new devices while the app is in the background.</summary>
    public bool DoorbellNewDevices { get; set; } = true;
    public bool ShowDetails { get; set; } = true;
    public double WindowWidth { get; set; } = 1440;
    public double WindowHeight { get; set; } = 880;
    public bool Maximized { get; set; }
    public string LastFolder { get; set; } = "";

    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DOrlosMultiNetScanner");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private static AppSettings? _current;
    public static AppSettings Current => _current ??= Load();

    private static AppSettings Load()
    {
        try
        {
            if (SettingsStore.Read(SettingsStore.Settings) is { } text)
            {
                var s = JsonSerializer.Deserialize<AppSettings>(text, Json);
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
        try { SettingsStore.Write(SettingsStore.Settings, JsonSerializer.Serialize(this, Json)); }
        catch (NotSupportedException) { }
    }

    /// <summary>
    /// The same settings with passwords left out, for moving between the registry and the settings file:
    /// SNMPv3 user names stay, their passwords don't; SNMP communities go back to "public".
    /// </summary>
    public static string WithoutSecrets(string json)
    {
        var s = JsonSerializer.Deserialize<AppSettings>(json, Json);
        if (s == null) return json;
        s.SnmpV3.AuthSecret = ""; s.SnmpV3.PrivSecret = "";
        foreach (var o in s.Plans.Select(p => p.Options).Append(s.Options)) o.SnmpCommunity = "public";
        return JsonSerializer.Serialize(s, Json);
    }

    /// <summary>Reads the settings again from wherever they're kept now (after switching between registry and file).</summary>
    public static void Reload() => _current = Load();

    public static string CommentKey(HostResult h) => h.Mac ?? h.Ip;
}
