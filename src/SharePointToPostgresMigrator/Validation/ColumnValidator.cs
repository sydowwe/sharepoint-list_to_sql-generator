using System.Text.RegularExpressions;
using SharePointToPostgresMigrator.Profile;

namespace SharePointToPostgresMigrator.Validation;

public static class ColumnValidator
{
    public static string? Validate(string? value, ColumnMapping column, Dictionary<string, Regex> regexCache)
    {
        if (column.Required && string.IsNullOrEmpty(value))
            return $"Required column '{column.Target}' is empty";

        if (value is null) return null;

        if (column.MaxLength is { } max && value.Length > max)
            return $"Value length {value.Length} exceeds maxLength {max} for column '{column.Target}'";

        if (!string.IsNullOrEmpty(column.Regex))
        {
            if (!regexCache.TryGetValue(column.Regex, out var re))
            {
                re = new Regex(column.Regex, RegexOptions.Compiled);
                regexCache[column.Regex] = re;
            }
            if (!re.IsMatch(value))
                return $"Value '{value}' does not match regex for column '{column.Target}'";
        }

        return null;
    }
}
