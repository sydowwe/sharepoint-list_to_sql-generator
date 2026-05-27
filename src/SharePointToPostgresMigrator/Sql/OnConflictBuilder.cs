using SharePointToPostgresMigrator.Profile;

namespace SharePointToPostgresMigrator.Sql;

public static class OnConflictBuilder
{
    public static string? Build(TargetTable target, ProfileDefaults defaults, IReadOnlyList<string> insertedColumns)
    {
        var mode = target.OnConflict ?? defaults.OnConflict;
        var keys = target.ConflictKey ?? defaults.ConflictKey;
        if (string.Equals(mode, "fail", StringComparison.OrdinalIgnoreCase) || keys.Count == 0) return null;
        var insertedSet = new HashSet<string>(insertedColumns, StringComparer.OrdinalIgnoreCase);
        if (!keys.All(insertedSet.Contains)) return null;

        var keyList = string.Join(", ", keys.Select(SqlIdentifier.Quote));
        return mode.ToLowerInvariant() switch
        {
            "donothing" => $"ON CONFLICT ({keyList}) DO NOTHING",
            "doupdate" => BuildDoUpdate(keyList, keys, insertedColumns),
            _ => null
        };
    }

    private static string BuildDoUpdate(string keyList, IReadOnlyList<string> keys, IReadOnlyList<string> insertedColumns)
    {
        var keySet = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
        var setClauses = insertedColumns
            .Where(c => !keySet.Contains(c))
            .Select(c => $"{SqlIdentifier.Quote(c)} = EXCLUDED.{SqlIdentifier.Quote(c)}");
        return $"ON CONFLICT ({keyList}) DO UPDATE SET {string.Join(", ", setClauses)}";
    }
}
