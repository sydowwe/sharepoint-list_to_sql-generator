namespace SharePointToPostgresMigrator.Sql;

public static class SqlIdentifier
{
    public static string Quote(string identifier)
    {
        if (string.IsNullOrEmpty(identifier))
            throw new ArgumentException("Identifier cannot be empty", nameof(identifier));
        return "\"" + identifier.Replace("\"", "\"\"") + "\"";
    }

    public static string QualifiedTable(string schema, string table)
        => Quote(schema) + "." + Quote(table);
}
