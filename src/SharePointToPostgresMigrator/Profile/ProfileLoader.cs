using System.Text.Json;

namespace SharePointToPostgresMigrator.Profile;

public static class ProfileLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static MigrationProfile Load(string path)
    {
        var json = File.ReadAllText(path);
        var profile = JsonSerializer.Deserialize<MigrationProfile>(json, Options)
                      ?? throw new InvalidOperationException($"Profile at {path} deserialized to null");
        Validate(profile, path);
        return profile;
    }

    private static void Validate(MigrationProfile profile, string path)
    {
        if (profile.Targets.Count == 0)
            throw new InvalidOperationException($"Profile {path} has no targets");
        foreach (var t in profile.Targets)
        {
            if (string.IsNullOrWhiteSpace(t.Table))
                throw new InvalidOperationException($"Profile {path} has a target with no table name");
            if (t.Columns.Count == 0 && t.ExpandFrom is null)
                throw new InvalidOperationException($"Target {t.Table} has no columns");
            foreach (var c in t.Columns)
            {
                if (string.IsNullOrWhiteSpace(c.Target))
                    throw new InvalidOperationException($"Target {t.Table} has a column with no target name");
                if (c.Type == "lookup" && (string.IsNullOrWhiteSpace(c.LookupTable) || string.IsNullOrWhiteSpace(c.LookupColumn)))
                    throw new InvalidOperationException($"Lookup column {c.Target} in {t.Table} must specify lookupTable and lookupColumn");
                if (c.Type == "enum" && (c.EnumValues is null || c.EnumValues.Count == 0))
                    throw new InvalidOperationException($"Enum column {c.Target} in {t.Table} must specify enumValues");
            }
        }
    }
}
