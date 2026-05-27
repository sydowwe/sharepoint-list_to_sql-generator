namespace SharePointToPostgresMigrator.Profile;

public sealed class ColumnMapping
{
    public string? Source { get; set; }
    public string Target { get; set; } = "";
    public string Type { get; set; } = "text";
    public bool Required { get; set; }
    public bool NullIfEmpty { get; set; }
    public bool Constant { get; set; }
    public string? ConstantValue { get; set; }
    public int? MaxLength { get; set; }
    public string? Regex { get; set; }
    public List<string>? Transforms { get; set; }
    public List<string>? EnumValues { get; set; }
    public string? LookupTable { get; set; }
    public string? LookupColumn { get; set; }
    public string? LookupSchema { get; set; }
    public string? LookupValueType { get; set; }
    public string? Sharepoint { get; set; }
}
