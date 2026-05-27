namespace SharePointToPostgresMigrator.Profile;

public sealed class TargetTable
{
    public string Table { get; set; } = "";
    public string Schema { get; set; } = "public";
    public string? ParentRef { get; set; }
    public string? FkColumn { get; set; }
    public List<string>? SkipIfAllNull { get; set; }
    public ExpansionSpec? ExpandFrom { get; set; }
    public List<ColumnMapping> Columns { get; set; } = new();
    public List<string>? ConflictKey { get; set; }
    public string? OnConflict { get; set; }
}

public sealed class ExpansionSpec
{
    public string Source { get; set; } = "";
    public string Split { get; set; } = ";";
}
