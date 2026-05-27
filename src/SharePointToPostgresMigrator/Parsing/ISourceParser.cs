using SharePointToPostgresMigrator.Profile;

namespace SharePointToPostgresMigrator.Parsing;

public interface ISourceParser
{
    IReadOnlyList<string> ReadHeaders(string path);
    IEnumerable<RawRow> Read(string path, SourceConfig config);
}

public sealed class RawRow
{
    public int LineNumber { get; init; }
    public Dictionary<string, string?> Values { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}
