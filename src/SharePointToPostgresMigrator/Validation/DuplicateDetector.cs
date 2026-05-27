using SharePointToPostgresMigrator.Parsing;

namespace SharePointToPostgresMigrator.Validation;

public static class DuplicateDetector
{
    public static IReadOnlyList<DuplicateGroup> Detect(IEnumerable<RawRow> rows, IReadOnlyList<string> naturalKey)
    {
        if (naturalKey.Count == 0) return Array.Empty<DuplicateGroup>();
        var groups = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var key = string.Join("|", naturalKey.Select(k => row.Values.TryGetValue(k, out var v) ? v ?? "" : ""));
            if (string.IsNullOrWhiteSpace(key.Replace("|", ""))) continue;
            if (!groups.TryGetValue(key, out var list))
            {
                list = new List<int>();
                groups[key] = list;
            }
            list.Add(row.LineNumber);
        }
        return groups
            .Where(g => g.Value.Count > 1)
            .Select(g => new DuplicateGroup(g.Key, g.Value))
            .ToList();
    }
}

public sealed record DuplicateGroup(string Key, IReadOnlyList<int> LineNumbers);
