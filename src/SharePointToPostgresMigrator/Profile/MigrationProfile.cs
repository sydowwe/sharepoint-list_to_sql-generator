using System.Text.Json.Serialization;

namespace SharePointToPostgresMigrator.Profile;

public sealed class MigrationProfile
{
    public SourceConfig Source { get; set; } = new();
    public ProfileDefaults Defaults { get; set; } = new();
    public List<string> NaturalKey { get; set; } = new();
    public List<TargetTable> Targets { get; set; } = new();
}

public sealed class SourceConfig
{
    public string File { get; set; } = "";
    public string Format { get; set; } = "csv";
    public string Delimiter { get; set; } = ",";
    public string Encoding { get; set; } = "utf-8";
    public string Culture { get; set; } = "sk-SK";
    public bool SkipSystemColumns { get; set; } = true;
}

public sealed class ProfileDefaults
{
    public List<string> StringTransforms { get; set; } = new() { "trim", "collapseWhitespace", "normalizeUnicode", "stripControlChars" };
    public bool EmptyStringAsNull { get; set; } = true;
    public string OnConflict { get; set; } = "doNothing";
    public List<string> ConflictKey { get; set; } = new() { "legacy_sp_id" };
    public int BatchSize { get; set; } = 500;
}
