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
                    return s;
                }
            }
        }
        catch { /* a damaged settings file just means defaults */ }
        return new AppSettings();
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
