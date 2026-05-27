using System.Text.Json;
using SharePointToPostgresMigrator.Reporting;

namespace SharePointToPostgresMigrator;

public sealed class BatchRunner
{
    public sealed record Options(
        string ConfigPath,
        string? OutOverride,
        bool ContinueOnError,
        bool DryRun,
        bool Verbose);

    public int Run(Options opts)
    {
        var config = BatchConfig.Load(opts.ConfigPath);
        var configDir = Path.GetDirectoryName(Path.GetFullPath(opts.ConfigPath)) ?? ".";
        var outRoot = opts.OutOverride ?? config.Out;
        Directory.CreateDirectory(outRoot);

        var batchReports = new List<(string Profile, MigrationReport Report)>();
        var allFailed = false;
        int seq = 0;

        foreach (var profileEntry in config.Profiles)
        {
            seq++;
            var profilePath = Path.IsPathRooted(profileEntry)
                ? profileEntry
                : Path.Combine(configDir, profileEntry);

            var profileName = Path.GetFileNameWithoutExtension(profilePath);
            var profileOutDir = Path.Combine(outRoot, $"{seq:D3}_{profileName}");
            Directory.CreateDirectory(profileOutDir);

            Console.WriteLine($"\n[{seq}/{config.Profiles.Count}] Running profile: {profilePath}");

            var runner = new MigrationRunner();
            var exit = runner.Run(new MigrationRunner.Options(profilePath, null, profileOutDir, null, opts.DryRun, opts.Verbose));

            if (exit != 0)
            {
                Console.Error.WriteLine($"Profile '{profilePath}' failed with exit code {exit}.");
                allFailed = true;
                if (!opts.ContinueOnError && !config.ContinueOnError)
                {
                    Console.Error.WriteLine("Aborting batch (use --continue-on-error to override).");
                    return exit;
                }
            }

            var reportPath = Path.Combine(profileOutDir, "migration_report.json");
            if (File.Exists(reportPath))
            {
                try
                {
                    var report = JsonSerializer.Deserialize<MigrationReport>(
                        File.ReadAllText(reportPath),
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (report is not null)
                        batchReports.Add((profilePath, report));
                }
                catch { }
            }
        }

        WriteBatchSummary(batchReports, outRoot);
        MergeRejectedRows(batchReports, outRoot, config.Profiles, configDir);

        return allFailed ? 1 : 0;
    }

    private static void WriteBatchSummary(List<(string Profile, MigrationReport Report)> reports, string outRoot)
    {
        var summary = new
        {
            GeneratedAt = DateTime.UtcNow,
            Profiles = reports.Select(r => new
            {
                r.Profile,
                r.Report.RowsRead,
                RowsOut = r.Report.Targets.Sum(t => t.RowsOut),
                RowsRejected = r.Report.Targets.Sum(t => t.RowsRejected),
                Targets = r.Report.Targets.Select(t => new { t.Table, t.RowsIn, t.RowsOut, t.RowsRejected, t.RowsSkipped })
            })
        };

        File.WriteAllText(
            Path.Combine(outRoot, "batch_report.json"),
            JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"\nBatch report → {Path.Combine(outRoot, "batch_report.json")}");
    }

    private static void MergeRejectedRows(
        List<(string Profile, MigrationReport Report)> reports,
        string outRoot,
        List<string> profileEntries,
        string configDir)
    {
        var mergedPath = Path.Combine(outRoot, "all_rejected_rows.csv");
        bool headerWritten = false;
        using var writer = new StreamWriter(mergedPath, append: false, System.Text.Encoding.UTF8);

        int seq = 0;
        foreach (var entry in profileEntries)
        {
            seq++;
            var profilePath = Path.IsPathRooted(entry) ? entry : Path.Combine(configDir, entry);
            var profileName = Path.GetFileNameWithoutExtension(profilePath);
            var rejectedPath = Path.Combine(outRoot, $"{seq:D3}_{profileName}", "rejected_rows.csv");
            if (!File.Exists(rejectedPath)) continue;

            var lines = File.ReadAllLines(rejectedPath);
            if (lines.Length == 0) continue;

            if (!headerWritten)
            {
                writer.WriteLine("profile," + lines[0]);
                headerWritten = true;
            }
            foreach (var line in lines.Skip(1))
                writer.WriteLine($"\"{profileName}\"," + line);
        }

        if (headerWritten)
            Console.WriteLine($"Merged rejected rows → {mergedPath}");
    }
}
