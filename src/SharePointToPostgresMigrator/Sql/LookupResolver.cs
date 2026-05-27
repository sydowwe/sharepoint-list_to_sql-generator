using SharePointToPostgresMigrator.Profile;

namespace SharePointToPostgresMigrator.Sql;

public static class LookupResolver
{
    public static string EmitSubquery(ColumnMapping column, object? rawValue)
    {
        if (rawValue is null) return "NULL";
        var schema = column.LookupSchema ?? "public";
        var table = SqlIdentifier.QualifiedTable(schema, column.LookupTable!);
        var col = SqlIdentifier.Quote(column.LookupColumn!);
        return $"(SELECT id FROM {table} WHERE {col} = {SqlLiteral.Format(rawValue)} LIMIT 1)";
    }
}
