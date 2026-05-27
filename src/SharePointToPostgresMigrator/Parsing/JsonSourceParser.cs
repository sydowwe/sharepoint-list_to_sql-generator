using System.Text.Json;
using SharePointToPostgresMigrator.Profile;

namespace SharePointToPostgresMigrator.Parsing;

public sealed class JsonSourceParser : ISourceParser
{
    public IReadOnlyList<string> ReadHeaders(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        var first = root.ValueKind switch
        {
            JsonValueKind.Array => root.EnumerateArray().FirstOrDefault(),
            JsonValueKind.Object when root.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Array
                => v.EnumerateArray().FirstOrDefault(),
            _ => default
        };
        if (first.ValueKind != JsonValueKind.Object) return Array.Empty<string>();
        return first.EnumerateObject().Select(p => p.Name).ToList();
    }

    public IEnumerable<RawRow> Read(string path, SourceConfig config)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        var items = root.ValueKind switch
        {
            JsonValueKind.Array => root.EnumerateArray(),
            JsonValueKind.Object when root.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Array
                => v.EnumerateArray(),
            _ => default
        };
        if (items.Equals(default(JsonElement.ArrayEnumerator))) yield break;
        int i = 0;
        foreach (var item in items)
        {
            i++;
            if (item.ValueKind != JsonValueKind.Object) continue;
            var row = new RawRow { LineNumber = i };
            foreach (var prop in item.EnumerateObject())
            {
                row.Values[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.Null => null,
                    JsonValueKind.String => prop.Value.GetString(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => prop.Value.ToString()
                };
            }
            yield return row;
        }
    }
}
