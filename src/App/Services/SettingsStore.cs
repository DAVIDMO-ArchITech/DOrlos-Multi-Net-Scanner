using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace MultiNetScanner.Services;

/// <summary>
/// Where the app keeps what it remembers. Two choices:
/// <list type="bullet">
/// <item><b>Registry</b> (default): settings and report designs in HKEY_CURRENT_USER; nothing is written beside the app.</item>
/// <item><b>One file beside the app</b>: settings and report designs together in DOrlos_NetScan_Settings.json, so
/// the app folder is portable. Its existence is what selects this mode.</item>
/// </list>
/// Device history (off by default) is always its own file: in AppData with the registry, beside the app otherwise.
/// The downloaded MAC database sits in the same folder as DOrlos_MAC_Database_&lt;version&gt;.db.
/// Files are found by the start of their name; when there are several, the newest is used.
/// Passwords never move between the two: switching keeps user names, not passwords or SNMP communities.
/// </summary>
public static class SettingsStore
{
    public enum Mode { Registry, AppFolder }

    public const string Settings = "settings", ReportDesigns = "report-designs";
    private static readonly string[] Parts = [Settings, ReportDesigns];

    /// <summary>HKEY_CURRENT_USER, so saving never needs admin rights.</summary>
    public const string RegistryPath = @"Software\D.Orlo\Multi-Net Scanner";
    public const string SettingsName = "DOrlos_NetScan_Settings", HistoryName = "DOrlos_NetScan_Device_History", MacDbName = "DOrlos_MAC_Database";

    /// <summary>The settings file beside the app: the newest DOrlos_NetScan_Settings*.json, or the name a new one gets.</summary>
    public static string SettingsFile => Newest(AppContext.BaseDirectory, SettingsName, ".json") ?? Path.Combine(AppContext.BaseDirectory, SettingsName + ".json");
    private static string LegacyFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DOrlosMultiNetScanner");

    /// <summary>File mode while the settings file exists, or while it is remembered but missing (so a deleted
    /// file is noticed at startup instead of silently switching to the registry).</summary>
    public static Mode Current => Newest(AppContext.BaseDirectory, SettingsName, ".json") != null
        || IsRemembered(AppContext.BaseDirectory, SettingsName) ? Mode.AppFolder : Mode.Registry;

    /// <summary>The folder for device history and the MAC database: beside the app in file mode, AppData otherwise.</summary>
    public static string DataFolder => Current == Mode.AppFolder ? AppContext.BaseDirectory : LegacyFolder;

    /// <summary>
    /// The newest file in <paramref name="folder"/> whose name starts with <paramref name="prefix"/>: the highest
    /// version number after the prefix (DOrlos_MAC_Database_2026.12.22), then the latest change.
    /// </summary>
    public static string? Newest(string folder, string prefix, string extension)
    {
        try
        {
            if (!Directory.Exists(folder)) return null;
            return new DirectoryInfo(folder).EnumerateFiles(prefix + "*" + extension)
                .Where(f => f.Extension.Equals(extension, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => VersionOf(f.Name, prefix, extension))
                .ThenByDescending(f => f.LastWriteTimeUtc)
                .FirstOrDefault()?.FullName;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return null; }
    }

    private static Version VersionOf(string name, string prefix, string extension)
    {
        var tail = name[prefix.Length..^extension.Length].Trim(' ', '_', '-', 'v', 'V');
        var digits = new string(tail.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray()).Trim('.');
        if (!digits.Contains('.')) digits += ".0";
        return Version.TryParse(digits, out var v) ? v : new Version(0, 0);
    }

    /// <summary>Where settings are kept now, for the Settings page.</summary>
    public static string Location => Current == Mode.AppFolder ? SettingsFile : @"HKEY_CURRENT_USER\" + RegistryPath;

    /// <summary>The device history file for the current mode.</summary>
    public static string DeviceHistoryFile => Newest(DataFolder, HistoryName, ".json") ?? Path.Combine(DataFolder, HistoryName + ".json");

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    // ── Settings and report designs ───────────────────────────────────────────

    public static string? Read(string part)
    {
        var value = Read(Current, part);
        if (value != null) return value;
        // First run with this version: bring over what 1.0 kept in AppData.
        var legacy = Path.Combine(LegacyFolder, part + ".json");
        try { return File.Exists(legacy) ? File.ReadAllText(legacy) : null; }
        catch (IOException) { return null; }
    }

    public static bool Write(string part, string json) => Write(Current, part, json);

    private static string? Read(Mode mode, string part)
    {
        try
        {
            if (mode == Mode.AppFolder)
                return File.Exists(SettingsFile) && JsonNode.Parse(File.ReadAllText(SettingsFile)) is JsonObject all && all[part] is JsonNode node
                    ? node.ToJsonString() : null;
            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
            return key?.GetValue(part) as string;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or JsonException) { return null; }
    }

    private static bool Write(Mode mode, string part, string json)
    {
        try
        {
            if (mode == Mode.AppFolder)
            {
                var file = SettingsFile;
                var all = (File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file)) as JsonObject : null) ?? new JsonObject();
                all[part] = JsonNode.Parse(json);
                all["app"] = "D.Orlo's Multi-Net Scanner";
                File.WriteAllText(file + ".tmp", all.ToJsonString(Indented));
                File.Move(file + ".tmp", file, overwrite: true);
                Remember(AppContext.BaseDirectory, SettingsName, FileKind.Settings);
            }
            else
            {
                using var key = Registry.CurrentUser.CreateSubKey(RegistryPath);
                key.SetValue(part, json, RegistryValueKind.String);
            }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or JsonException) { return false; }
    }

    /// <summary>
    /// Moves settings, report designs and device history to the other place. User names come along; passwords and
    /// SNMP communities don't (enter them again after switching). Returns null when done, or why it couldn't.
    /// </summary>
    public static string? SwitchTo(Mode mode, Func<string, string> withoutSecrets)
    {
        if (mode == Current) return null;
        var history = DeviceHistoryFile;
        var macDb = CompanionMacDb;
        var values = Parts.Select(p => (p, Read(p))).Where(x => x.Item2 != null).ToList();
        foreach (var (part, json) in values)
            if (!Write(mode, part, part == Settings ? withoutSecrets(json!) : json!))
                return mode == Mode.AppFolder
                    ? $"Can't write {SettingsFile}. Put the app in a folder you can write to (not Program Files), or keep using the registry."
                    : "Can't write to the registry.";
        if (mode == Mode.AppFolder && !File.Exists(SettingsFile)) Write(mode, Settings, "{}");
        try
        {
            if (mode == Mode.Registry)
            {
                while (Newest(AppContext.BaseDirectory, SettingsName, ".json") is { } f) File.Delete(f);
                Forget(AppContext.BaseDirectory, SettingsName);
            }
            else
            {
                using var key = Registry.CurrentUser.OpenSubKey(RegistryPath, writable: true);
                foreach (var part in Parts) key?.DeleteValue(part, throwOnMissingValue: false);
            }
            MoveFile(history, DataFolder, HistoryName, FileKind.DeviceHistory);
            if (macDb != null) MoveFile(macDb, DataFolder, MacDbName, FileKind.MacDatabase);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return $"Moved, but couldn't remove the old copy: {e.Message}"; }
        return null;
    }

    private static void MoveFile(string from, string folder, string prefix, FileKind kind)
    {
        var to = Path.Combine(folder, Path.GetFileName(from));
        if (!File.Exists(from) || File.Exists(to)) return;
        Directory.CreateDirectory(folder);
        File.Move(from, to);
        Forget(Path.GetDirectoryName(from)!, prefix);
        Remember(folder, prefix, kind);
    }

    /// <summary>The downloaded MAC database in use (the newest DOrlos_MAC_Database*.db), or null for the built-in one.</summary>
    public static string? CompanionMacDb => Newest(DataFolder, MacDbName, ".db");

    /// <summary>Where a fresh download goes: today's date is its version.</summary>
    public static string NewMacDbPath() => Path.Combine(DataFolder, $"{MacDbName}_{DateTime.Now:yyyy.MM.dd}.db");

    /// <summary>"Use the built-in copy": removes every downloaded copy here.</summary>
    public static void DeleteMacDbs()
    {
        while (Newest(DataFolder, MacDbName, ".db") is { } f) File.Delete(f);
        Forget(DataFolder, MacDbName);
    }

    /// <summary>Gives files from before the DOrlos_ names their new names (oui.db, device-history.json).</summary>
    public static void RenameOldFiles()
    {
        void Rename(string old, string folder, string prefix, string name, FileKind kind)
        {
            try
            {
                if (!File.Exists(old) || Newest(folder, prefix, Path.GetExtension(name)) != null) return;
                File.Move(old, Path.Combine(folder, name));
                Remember(folder, prefix, kind);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        Rename(Path.Combine(LegacyFolder, "oui.db"), DataFolder, MacDbName,
               $"{MacDbName}_{(File.Exists(Path.Combine(LegacyFolder, "oui.db")) ? File.GetLastWriteTime(Path.Combine(LegacyFolder, "oui.db")) : DateTime.Now):yyyy.MM.dd}.db", FileKind.MacDatabase);
        Rename(Path.Combine(LegacyFolder, "device-history.json"), DataFolder, HistoryName, HistoryName + ".json", FileKind.DeviceHistory);
    }

    // ── Device history: one file ──────────────────────────────────────────────

    public static Core.KnownDevices LoadKnown()
    {
        try
        {
            if (File.Exists(DeviceHistoryFile)) return Core.KnownDevices.FromJson(File.ReadAllText(DeviceHistoryFile));
            if (File.Exists(Core.KnownDevices.LegacyPath)) return Core.KnownDevices.FromJson(File.ReadAllText(Core.KnownDevices.LegacyPath));
        }
        catch (IOException) { }
        return new();
    }

    public static void Save(Core.KnownDevices known)
    {
        try
        {
            var file = DeviceHistoryFile;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file + ".tmp", known.ToJson());
            File.Move(file + ".tmp", file, overwrite: true);
            Remember(DataFolder, HistoryName, FileKind.DeviceHistory);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    // ── Files the app made, so a deleted one is noticed ───────────────────────

    public enum FileKind { Settings, DeviceHistory, MacDatabase }

    /// <summary>A list of the files the app created (path and kind), kept under the app's registry key. It holds no
    /// settings: it only lets the app tell "never made" apart from "made, then deleted or moved".</summary>
    private const string FilesKey = RegistryPath + @"\Files";

    /// <summary>Notes that the app made a file (by folder and name start), so its loss is noticed later.</summary>
    public static void Remember(string folder, string prefix, FileKind kind)
    {
        try { using var key = Registry.CurrentUser.CreateSubKey(FilesKey); key.SetValue(Path.Combine(folder, prefix), kind.ToString()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
    }

    public static void Forget(string folder, string prefix)
    {
        try { using var key = Registry.CurrentUser.OpenSubKey(FilesKey, writable: true); key?.DeleteValue(Path.Combine(folder, prefix), throwOnMissingValue: false); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
    }

    private static bool IsRemembered(string folder, string prefix)
    {
        try { using var key = Registry.CurrentUser.OpenSubKey(FilesKey); return key?.GetValue(Path.Combine(folder, prefix)) != null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return false; }
    }

    public static string Extension(FileKind kind) => kind == FileKind.MacDatabase ? ".db" : ".json";

    /// <summary>
    /// Files the app made that are gone now, as (folder, name start, kind). Only this copy's own folders count
    /// (beside this exe, or AppData), so a copy of the app elsewhere doesn't ask about the first one's files.
    /// </summary>
    public static List<(string Folder, string Prefix, FileKind Kind)> MissingFiles()
    {
        var found = new List<(string, string, FileKind)>();
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(FilesKey);
            if (key == null) return found;
            string Dir(string p) => Path.GetFullPath(p).TrimEnd('\\');
            var mine = new[] { Dir(AppContext.BaseDirectory), Dir(LegacyFolder) };
            foreach (var name in key.GetValueNames())
            {
                if (!Enum.TryParse<FileKind>(key.GetValue(name) as string, out var kind)) continue;
                var folder = Path.GetDirectoryName(name)!;
                var prefix = Path.GetFileName(name);
                if (mine.Contains(Dir(folder), StringComparer.OrdinalIgnoreCase) && Newest(folder, prefix, Extension(kind)) == null)
                    found.Add((folder, prefix, kind));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { }
        return found;
    }

    /// <summary>Puts a file the user found back where the app looks for it. Returns null when done, or why not.</summary>
    public static string? Restore(string chosen, string folder, string prefix, FileKind kind)
    {
        try
        {
            switch (kind)
            {
                case FileKind.Settings:
                    if (JsonNode.Parse(File.ReadAllText(chosen)) is not JsonObject) return "That isn't a settings file.";
                    break;
                case FileKind.DeviceHistory:
                    if (JsonNode.Parse(File.ReadAllText(chosen)) is not JsonObject) return "That isn't a device history file.";
                    break;
                case FileKind.MacDatabase:
                    var head = new byte[16];
                    using (var f = File.OpenRead(chosen)) f.ReadExactly(head);
                    if (System.Text.Encoding.ASCII.GetString(head, 0, 15) != "SQLite format 3") return "That isn't a database file.";
                    break;
            }
            // Keep its own name when it already has ours (DOrlos_MAC_Database_1.2.db); otherwise give it ours.
            var name = Path.GetFileName(chosen).StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(chosen)
                     : kind == FileKind.MacDatabase ? $"{prefix}_{File.GetLastWriteTime(chosen):yyyy.MM.dd}.db" : prefix + Extension(kind);
            var path = Path.Combine(folder, name);
            if (!string.Equals(Path.GetFullPath(chosen), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(folder);
                File.Copy(chosen, path, overwrite: true);
            }
            Remember(folder, prefix, kind);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or EndOfStreamException) { return $"Couldn't use that file: {e.Message}"; }
    }

    /// <summary>Goes on without the missing file: blank settings, a fresh device history, or the built-in MAC database.</summary>
    public static void StartBlank(string folder, string prefix, FileKind kind)
    {
        Forget(folder, prefix);
        if (kind == FileKind.Settings) Write(Mode.AppFolder, Settings, "{}");
    }
}
