using System.Text.Json;

namespace SharePointToPostgresMigrator.Reporting;

public sealed class MigrationReport
{
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public string? Profile { get; set; }
    public string? Input { get; set; }
    public int RowsRead { get; set; }
    public List<TargetReport> Targets { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public List<DuplicateReport> Duplicates { get; set; } = new();

    public void WriteTo(string path)
    {
        CompletedAt = DateTime.UtcNow;
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(path, JsonSerializer.Serialize(this, options));
    }
}

public sealed class TargetReport
{
    public string Table { get; set; } = "";
    public int RowsIn { get; set; }
    public int RowsOut { get; set; }
    public int RowsRejected { get; set; }
    public int RowsSkipped { get; set; }
    public string? OutputFile { get; set; }
}

public sealed class DuplicateReport
{
    public string Key { get; set; } = "";
    public List<int> LineNumbers { get; set; } = new();
}
