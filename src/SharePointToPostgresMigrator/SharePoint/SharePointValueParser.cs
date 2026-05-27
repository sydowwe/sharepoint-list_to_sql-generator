namespace SharePointToPostgresMigrator.SharePoint;

public static class SharePointValueParser
{
    public static string? ExtractPersonDisplayName(string? value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var idx = value.IndexOf(";#", StringComparison.Ordinal);
        if (idx < 0) return value;
        var before = value.Substring(0, idx);
        var after = value.Substring(idx + 2);
        return long.TryParse(before, out _) ? after : before;
    }

    public static string? ExtractPersonId(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        var idx = value.IndexOf(";#", StringComparison.Ordinal);
        if (idx < 0) return long.TryParse(value, out _) ? value : null;
        var before = value.Substring(0, idx);
        var after = value.Substring(idx + 2);
        return long.TryParse(before, out _) ? before : (long.TryParse(after, out _) ? after : null);
    }

    public static IReadOnlyList<string> SplitMultiValue(string? value, string separator = ";")
    {
        if (string.IsNullOrEmpty(value)) return Array.Empty<string>();
        return value
            .Split(separator, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim())
            .Where(p => p.Length > 0 && p != "#")
            .ToList();
    }

    public static bool? ParseBoolean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim().ToLowerInvariant();
        return v switch
        {
            "yes" or "true" or "1" or "y" or "áno" or "ano" => true,
            "no" or "false" or "0" or "n" or "nie" => false,
            _ => null
        };
    }
}
