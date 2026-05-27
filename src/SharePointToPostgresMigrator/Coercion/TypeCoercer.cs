using System.Globalization;
using SharePointToPostgresMigrator.Profile;
using SharePointToPostgresMigrator.SharePoint;

namespace SharePointToPostgresMigrator.Coercion;

public sealed record CoercionResult(bool Success, object? Value, string? Error)
{
    public static CoercionResult Ok(object? value) => new(true, value, null);
    public static CoercionResult Fail(string error) => new(false, null, error);
}

public sealed class TypeCoercer
{
    private readonly CultureInfo _culture;
    public TypeCoercer(CultureInfo culture) => _culture = culture;

    public CoercionResult Coerce(string? raw, ColumnMapping column)
    {
        if (raw is null || (column.NullIfEmpty && string.IsNullOrEmpty(raw)))
            return CoercionResult.Ok(null);

        return column.Type.ToLowerInvariant() switch
        {
            "text" => CoercionResult.Ok(raw),
            "int" => int.TryParse(raw, NumberStyles.Integer, _culture, out var i)
                ? CoercionResult.Ok(i)
                : CoercionResult.Fail($"Cannot parse '{raw}' as int"),
            "long" => long.TryParse(raw, NumberStyles.Integer, _culture, out var l)
                ? CoercionResult.Ok(l)
                : CoercionResult.Fail($"Cannot parse '{raw}' as long"),
            "decimal" => SlovakLocale.TryParseDecimal(raw, _culture, out var d)
                ? CoercionResult.Ok(d)
                : CoercionResult.Fail($"Cannot parse '{raw}' as decimal"),
            "bool" => CoerceBool(raw),
            "date" => SlovakLocale.TryParseDateTime(raw, _culture, out var dt)
                ? CoercionResult.Ok(DateOnly.FromDateTime(dt))
                : CoercionResult.Fail($"Cannot parse '{raw}' as date"),
            "timestamp" or "timestamptz" => SlovakLocale.TryParseDateTime(raw, _culture, out var ts)
                ? CoercionResult.Ok(ts)
                : CoercionResult.Fail($"Cannot parse '{raw}' as timestamp"),
            "enum" => CoerceEnum(raw, column),
            "lookup" => CoerceLookup(raw, column),
            _ => CoercionResult.Fail($"Unknown column type '{column.Type}'")
        };
    }

    private static CoercionResult CoerceLookup(string raw, ColumnMapping column) =>
        column.LookupValueType?.ToLowerInvariant() switch
        {
            "long" => long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l)
                ? CoercionResult.Ok(l)
                : CoercionResult.Fail($"Cannot parse lookup value '{raw}' as long"),
            "int" => int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)
                ? CoercionResult.Ok(i)
                : CoercionResult.Fail($"Cannot parse lookup value '{raw}' as int"),
            _ => CoercionResult.Ok(raw)
        };

    private static CoercionResult CoerceBool(string raw)
    {
        var parsed = SharePointValueParser.ParseBoolean(raw);
        return parsed is null
            ? CoercionResult.Fail($"Cannot parse '{raw}' as bool")
            : CoercionResult.Ok(parsed.Value);
    }

    private static CoercionResult CoerceEnum(string raw, ColumnMapping column)
    {
        var values = column.EnumValues!;
        var match = values.FirstOrDefault(v => string.Equals(v, raw, StringComparison.OrdinalIgnoreCase));
        return match is null
            ? CoercionResult.Fail($"Value '{raw}' is not in enum [{string.Join(", ", values)}]")
            : CoercionResult.Ok(match);
    }
}
