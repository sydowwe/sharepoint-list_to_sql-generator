using System.Text.Json;
using SharePointToPostgresMigrator.Parsing;
using SharePointToPostgresMigrator.SharePoint;

namespace SharePointToPostgresMigrator.Profile;

public static class ProfileScaffolder
{
    public static string Scaffold(string inputPath)
    {
        var parser = SourceParserFactory.ForFile(inputPath);
        var headers = parser.ReadHeaders(inputPath);
        var filtered = headers
            .Where(h => !SystemColumnFilter.IsSystemColumn(h))
            .ToList();

        var profile = new MigrationProfile
        {
            Source = new SourceConfig { File = Path.GetFileName(inputPath), Format = InferFormat(inputPath) },
            Targets = new List<TargetTable>
            {
                new()
                {
                    Table = ToSnake(Path.GetFileNameWithoutExtension(inputPath)),
                    Columns = filtered.Select(h => new ColumnMapping
                    {
                        Source = h,
                        Target = ToSnake(h),
                        Type = "text"
                    }).ToList()
                }
            }
        };

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };
        return JsonSerializer.Serialize(profile, options);
    }

    private static string InferFormat(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".csv" => "csv",
        ".xlsx" => "xlsx",
        ".json" => "json",
        _ => "csv"
    };

    private static string ToSnake(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (char.IsWhiteSpace(c) || c == '-' || c == '.') { sb.Append('_'); continue; }
            if (!char.IsLetterOrDigit(c) && c != '_') continue;
            if (char.IsUpper(c) && i > 0 && (char.IsLower(s[i - 1]) || (i + 1 < s.Length && char.IsLower(s[i + 1]))))
                sb.Append('_');
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString().Trim('_');
    }
}
