namespace SharePointToPostgresMigrator.Parsing;

public static class SourceParserFactory
{
    public static ISourceParser ForFormat(string format) => format.ToLowerInvariant() switch
    {
        "csv" => new CsvSourceParser(),
        "xlsx" => new XlsxSourceParser(),
        "json" => new JsonSourceParser(),
        _ => throw new NotSupportedException($"Unknown source format '{format}'")
    };

    public static ISourceParser ForFile(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".csv" => new CsvSourceParser(),
        ".xlsx" => new XlsxSourceParser(),
        ".json" => new JsonSourceParser(),
        var ext => throw new NotSupportedException($"Unknown file extension '{ext}'")
    };
}
