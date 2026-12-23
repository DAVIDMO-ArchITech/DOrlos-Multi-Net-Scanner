using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;

namespace MultiNetScanner.Services;

/// <summary>
/// Command-line mode, for scripts and scheduled tasks:
///   MultiNetScanner.exe --scan "192.168.1.0/24, 10.0.0.0/24" --out devices.csv
/// Run it with "start /wait" (cmd) or "Start-Process -Wait" (PowerShell) so the prompt waits for it.
/// </summary>
public static partial class Cli
{
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(int pid);

    public static bool IsCliRequest(string[] args) =>
        args.Any(a => a is "--scan" or "--help" or "-h" or "/?" or "--lookup" or "--update-mac-db");

    public const string Help = """
        D.Orlo's Multi-Net Scanner, command-line mode

          MultiNetScanner.exe --scan <targets> [options]
          MultiNetScanner.exe --lookup <MAC address or prefix>
          MultiNetScanner.exe --update-mac-db

        Targets: any mix of 192.168.1.0/24, 10.0.0.1-10.0.0.50, 10.0.0.1-50, 172.16.*.*, host names,
                 separated by commas. Use "auto" for every network this PC is connected to.

        Options:
          --out <file>          Write results to a file (format from the extension, or --format; .mnscan opens in the app)
          --format <f>          xlsx | docx | pdf | csv | tsv | html | xml | json | txt | raw | ips | ipports
          --profile <p>         fast | standard | deep              (default: standard)
          --agents <n>          Parallel scan agents                (default: by CPU)
          --cores <n>           Limit the scan to n CPU cores
          --ports <list>        Ports to check, e.g. 22,80,443,8000-8100
          --all                 Include addresses that didn't answer
          --assume-alive        Fully scan every address even if it doesn't answer
          --quiet               Only print the summary

        Run with "start /wait" (cmd) or "Start-Process -Wait" (PowerShell) so the prompt waits.
        """;

    public static int Run(string[] args)
    {
        AttachConsole(-1);
        var stdout = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
        Console.SetOut(stdout);
        Console.SetError(stdout);
        Console.WriteLine();
        // Off the UI thread: awaiting on the (blocked) WPF dispatcher would deadlock.
        try { return Task.Run(() => RunAsync(args)).GetAwaiter().GetResult(); }
        catch (Exception ex) { Console.WriteLine($"Error: {ex.Message}"); return 2; }
    }

    private static string? Arg(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static async Task<int> RunAsync(string[] args)
    {
        if (args.Any(a => a is "--help" or "-h" or "/?")) { Console.WriteLine(Help); return 0; }

        if (Arg(args, "--lookup") is { } mac)
        {
            var info = OuiDatabase.Shared.LookupPrefix(mac);
            if (info == null) { Console.WriteLine("Not found in the MAC database."); return 1; }
            Console.WriteLine($"{info.Vendor}\n  Short name:  {info.ShortName}\n  Country:     {info.Country}\n  Block:       {info.BlockName}\n  Device type: {DeviceTypes.Name(info.Type)}");
            return 0;
        }

        if (args.Contains("--update-mac-db"))
        {
            var r = await OuiBuilder.UpdateUserDatabaseAsync(new Progress<string>(Console.WriteLine), CancellationToken.None);
            Console.WriteLine($"Updated: {r.Entries:N0} MAC blocks. {r.Summary}");
            return 0;
        }

        var targetText = Arg(args, "--scan") ?? throw new ArgumentException("--scan needs targets");
        if (targetText.Trim().Equals("auto", StringComparison.OrdinalIgnoreCase))
            targetText = string.Join(",", LocalNetworks.Get().Where(n => !n.IsVirtual).Select(LocalNetworks.SuggestedTarget).Distinct());

        var profile = (Arg(args, "--profile") ?? "standard").ToLowerInvariant() switch { "fast" => "Fast", "deep" => "Deep", _ => "Standard" };
        var o = ScanOptions.Profile(profile);
        if (Arg(args, "--agents") is { } ag && int.TryParse(ag, out int agents)) o.Agents = agents;
        if (Arg(args, "--ports") is { } ports) o.Ports = ports;
        if (args.Contains("--assume-alive")) o.TreatAllAsAlive = true;
        if (Arg(args, "--cores") is { } cs && int.TryParse(cs, out int cores)) CpuLimit.Apply(cores);
        bool quiet = args.Contains("--quiet"), all = args.Contains("--all");

        var targets = await TargetParser.ParseAsync(targetText, o.SkipNetworkAndBroadcast);
        foreach (var e in targets.Errors) Console.WriteLine($"  ! {e}");
        if (targets.Count == 0) { Console.WriteLine("Nothing to scan."); return 1; }
        Console.WriteLine($"Scanning {targets.Count:N0} addresses in {targets.Specs.Count} target(s) with {o.Agents} agents ({profile})…");

        var results = new ConcurrentBag<HostResult>();
        var scanner = new Scanner();
        scanner.HostCompleted += h =>
        {
            results.Add(h);
            if (h.IsAlive && !quiet) Console.WriteLine($"  {h.Ip,-15} {h.Mac ?? "",-17} {Short(h.Name, 28),-28} {h.DeviceTypeName,-22} {Short(h.Vendor, 30)}");
        };
        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
        o.SnmpV3 = AppSettings.Current.SnmpV3.Credentials();
        var sum = await scanner.RunAsync(targets, o, cts.Token);
        Console.WriteLine($"Done: {sum.Alive} live device(s) of {sum.Scanned:N0} addresses in {sum.Elapsed.TotalSeconds:0.0} s{(sum.Cancelled ? " (stopped)" : "")}.");

        if (Arg(args, "--out") is { } scanPath && scanPath.EndsWith(".mnscan", StringComparison.OrdinalIgnoreCase))
        {
            var hosts = results.Where(h => all || h.IsAlive).OrderBy(h => h.IpValue).ToList();
            new ScanFile { Targets = targetText, Hosts = hosts }.Save(Path.GetFullPath(scanPath));
            Console.WriteLine($"Saved {hosts.Count} devices to {Path.GetFullPath(scanPath)} (open it in the app)");
        }
        else if (Arg(args, "--out") is { } outPath)
        {
            var fmt = (Arg(args, "--format") ?? Path.GetExtension(outPath).TrimStart('.')).ToLowerInvariant() switch
            {
                "xlsx" or "xls" or "excel" => ExportFormat.Excel, "tsv" => ExportFormat.Tsv, "html" or "htm" => ExportFormat.Html, "xml" => ExportFormat.Xml, "json" => ExportFormat.Json,
                "pdf" => ExportFormat.Pdf, "docx" or "doc" or "word" => ExportFormat.Word, "raw" => ExportFormat.RawText, "txt" or "text" => ExportFormat.Text, "ips" => ExportFormat.IpList, "ipports" => ExportFormat.IpPortList, _ => ExportFormat.Csv,
            };
            if (fmt == ExportFormat.Excel && !outPath.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) outPath = Path.ChangeExtension(outPath, ".xlsx");
            if (fmt == ExportFormat.Word && !outPath.EndsWith(".docx", StringComparison.OrdinalIgnoreCase)) outPath = Path.ChangeExtension(outPath, ".docx");
            var list = results.Where(h => all || h.IsAlive).OrderBy(h => h.IpValue).ToList();
            Exporter.Export(Path.GetFullPath(outPath), list, fmt, $"Network scan: {targetText}");
            Console.WriteLine($"Saved {list.Count} rows to {Path.GetFullPath(outPath)}");
        }
        return 0;
    }

    private static string Short(string? s, int n) => s == null ? "" : s.Length > n ? s[..(n - 1)] + "…" : s;
}

/// <summary>Restricts this process to the first N CPU cores (the "CPU cores" setting).</summary>
public static class CpuLimit
{
    public static void Apply(int cores)
    {
        try
        {
            int total = Environment.ProcessorCount;
            var proc = System.Diagnostics.Process.GetCurrentProcess();
            if (cores <= 0 || cores >= total) { proc.ProcessorAffinity = (nint)((1L << Math.Min(total, 63)) - 1); return; }
            proc.ProcessorAffinity = (nint)((1L << cores) - 1);
        }
        catch { /* not allowed on this machine: scan on all cores */ }
    }
}
