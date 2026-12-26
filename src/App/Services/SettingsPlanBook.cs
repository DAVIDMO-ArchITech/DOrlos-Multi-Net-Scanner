using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MultiNetScanner.Services;

/// <summary>
/// The Settings PlanBook: the app's master settings as one file (.planbook) to back up, share or move to another PC.
/// It holds every scan plan (networks, profile and options per tab) and the app-wide preferences. It never holds
/// device comments, device history or window positions: those describe your network or this PC, not settings.
/// It never holds SNMP communities or passwords either, because it is made to be shared: each PC keeps its own.
/// </summary>
public sealed class SettingsPlanBook
{
    public const string Extension = ".planbook";
    public const string DefaultFileName = "Multi-Net-Scanner - Settings PlanBook";

    public string App { get; set; } = "D.Orlo's Multi-Net Scanner";
    public string Kind { get; set; } = "Settings PlanBook";
    public int Version { get; set; } = 1;
    public DateTime Saved { get; set; } = DateTime.Now;

    // Scan plans
    public List<ScanPlan> Plans { get; set; } = new();
    /// <summary>The first scan plan's "Start every scan plan tab with this one" box.</summary>
    public bool StartAll { get; set; }

    // App-wide preferences
    public string Theme { get; set; } = "System";
    public List<Favorite> Favorites { get; set; } = new();
    public List<Opener> Openers { get; set; } = new();
    public List<string> HiddenColumns { get; set; } = new();
    public bool ShowDead { get; set; }
    public bool TrackNewDevices { get; set; } = true;
    public bool ShowDetails { get; set; } = true;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static SettingsPlanBook From(AppSettings s) => new()
    {
        Plans = s.Plans.Select(p => p.ForSharing()).ToList(), StartAll = s.StartAllTabs, Theme = s.Theme, Favorites = s.Favorites, Openers = s.Openers,
        HiddenColumns = s.HiddenColumns, ShowDead = s.ShowDead, TrackNewDevices = s.TrackNewDevices, ShowDetails = s.ShowDetails,
    };

    /// <summary>Puts this book's settings into the app's settings (comments, history and window state are kept).</summary>
    public void ApplyTo(AppSettings s)
    {
        // Books carry no communities: a plan without one uses the communities this PC already had.
        var mine = s.Plans.FirstOrDefault()?.Options.SnmpCommunity is { Length: > 0 } c ? c : "public";
        foreach (var p in Plans.Where(p => string.IsNullOrWhiteSpace(p.Options.SnmpCommunity))) p.Options.SnmpCommunity = mine;
        s.Plans = Plans; s.StartAllTabs = StartAll; s.Theme = Theme; s.Favorites = Favorites;
        if (Openers.Count > 0) s.Openers = Openers;
        s.HiddenColumns = HiddenColumns; s.ShowDead = ShowDead; s.TrackNewDevices = TrackNewDevices; s.ShowDetails = ShowDetails;
    }

    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, Json));

    public static SettingsPlanBook Load(string path)
    {
        var book = JsonSerializer.Deserialize<SettingsPlanBook>(File.ReadAllText(path), Json)
                   ?? throw new InvalidDataException("Not a Settings PlanBook.");
        if (book.Kind != "Settings PlanBook") throw new InvalidDataException("That file isn't a Settings PlanBook.");
        if (book.Version > 1) throw new InvalidDataException($"This Settings PlanBook was saved by a newer version (PlanBook version {book.Version}). Update the app to open it.");
        book.Plans = (book.Plans ?? []).Where(p => p != null).ToList();
        if (book.Plans.Count == 0) throw new InvalidDataException("That Settings PlanBook has no scan plans.");
        foreach (var p in book.Plans) { p.Options ??= new ScanOptions(); if (string.IsNullOrWhiteSpace(p.Name)) p.Name = "Scan plan"; p.Targets ??= ""; p.Adapter ??= ""; }
        book.Favorites ??= []; book.Openers ??= []; book.HiddenColumns ??= [];
        return book;
    }
}
